// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using WindowsRuntime.InteropServices;

namespace ContextLookupFailure;

// Validates that the native object owned by a context-aware object reference is still released on disposal after resolving
// the native pointer for the current context has failed (ie. that the failed call has returned its lease on the reference).
//
// The lookup fails with 'CO_E_NOTINITIALIZED' when called from a thread with no COM apartment. In a .NET process this needs
// some work, as the finalizer thread keeps the MTA alive, and all threads with no explicit apartment are implicitly in it.
// So this test uses an STA main thread (which owns the object references), and runs the failing calls on the finalizer thread,
// after temporarily uninitializing COM there. This affects the entire process, which is why this test has its own project.
internal static unsafe class Program
{
    private const int CO_E_NOTINITIALIZED = unchecked((int)0x800401F0);

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoInitializeEx(void* reserved, uint flags);

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern void CoUninitialize();

    [STAThread]
    private static int Main()
    {
        CheckNativeObjectIsReleased(101, static reference => _ = reference.GetThisPtr());
        CheckNativeObjectIsReleased(105, static reference => _ = reference.AsValue().DetachThisPtrUnsafe());

        // The constructor looks up any existing event state, using the native pointer as key
        CheckNativeObjectIsReleased(109, static reference => _ = new TestEventSource(reference));

        // Create the event source upfront, to only validate the lookup done when creating a new event state
        TestEventSource eventSource = null;

        CheckNativeObjectIsReleased(
            exitCode: 113,
            setup: reference => eventSource = new TestEventSource(reference),
            callback: _ => eventSource.GetNativeObjectPointer());

        return 100;
    }

    private static void CheckNativeObjectIsReleased(
        int exitCode,
        Action<WindowsRuntimeObjectReference> callback,
        Action<WindowsRuntimeObjectReference> setup = null)
    {
        void* pointer = NativeUnknown.Create();

        WindowsRuntimeObjectReference reference = WindowsRuntimeComWrappersMarshal.CreateObjectReferenceUnsafe(
            externalComObject: pointer,
            iid: in NativeUnknown.IID_IUnknown,
            wrapperFlags: out _);

        Check(!reference.IsFreeThreaded && NativeUnknown.GetReferenceCount(pointer) == 2, exitCode);

        setup?.Invoke(reference);

        Exception exception = InvokeWithoutApartment(() => callback(reference));

        Check(exception?.HResult == CO_E_NOTINITIALIZED, exitCode + 1);

        // The failed call must have no effect on the native object
        Check(NativeUnknown.GetReferenceCount(pointer) == 2, exitCode + 2);

        reference.Dispose();

        // The only remaining reference must be the one from this method. If the failed call didn't return its lease, then
        // the object reference is still waiting for it, and it never releases the native object. The opposite is also not
        // valid: returning the lease more than once would prevent the disposal from ever seeing that there are none left.
        Check(NativeUnknown.GetReferenceCount(pointer) == 1, exitCode + 3);

        NativeUnknown.Release(pointer);
    }

    private static Exception InvokeWithoutApartment(Action callback)
    {
        using ManualResetEventSlim completed = new();

        Exception exception = null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        void CreateFinalizerCallback()
        {
            _ = new FinalizerCallback(() =>
            {
                CoUninitialize();

                try
                {
                    callback();
                }
                catch (Exception e)
                {
                    exception = e;
                }
                finally
                {
                    Marshal.ThrowExceptionForHR(CoInitializeEx(null, 0));

                    completed.Set();
                }
            });
        }

        CreateFinalizerCallback();

        long startTimestamp = Stopwatch.GetTimestamp();

        // The callback is not reachable anymore, but the GC isn't guaranteed to collect it the first time
        while (!completed.Wait(millisecondsTimeout: 100))
        {
            // Fail fast rather than exiting normally, as that would wait for the finalizer thread, which might be blocked
            if (Stopwatch.GetElapsedTime(startTimestamp) > TimeSpan.FromMinutes(1))
            {
                Environment.FailFast("The finalizer callback did not complete.");
            }

            GC.Collect();
        }

        return exception;
    }

    private static void Check(bool condition, int exitCode)
    {
        if (!condition)
        {
            Console.WriteLine($"Check {exitCode} failed.");

            Environment.Exit(exitCode);
        }
    }

    /// <summary>
    /// Invokes a callback on the finalizer thread.
    /// </summary>
    private sealed class FinalizerCallback(Action callback)
    {
        ~FinalizerCallback()
        {
            callback();
        }
    }

    /// <summary>
    /// An event source that is only used to resolve the native pointer for its object reference.
    /// </summary>
    private sealed class TestEventSource(WindowsRuntimeObjectReference reference) : EventSource<EventHandler>(reference, index: 0)
    {
        public void GetNativeObjectPointer()
        {
            _ = GetNativeObjectReferenceThisPtrUnsafe();
        }

        protected override WindowsRuntimeObjectReferenceValue ConvertToUnmanaged(EventHandler handler)
        {
            throw new NotSupportedException();
        }

        protected override EventSourceState<EventHandler> CreateEventSourceState()
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>
    /// A native, reference-counted object only implementing <c>IUnknown</c>, so that references to it are context-aware.
    /// </summary>
    private static class NativeUnknown
    {
        private const int E_NOINTERFACE = unchecked((int)0x80004002);

        public static readonly Guid IID_IUnknown = new("00000000-0000-0000-C000-000000000046");

        private struct Instance
        {
            public void** Vtable;
            public int ReferenceCount;
        }

        public static void* Create()
        {
            void** vtable = (void**)NativeMemory.Alloc(3, (nuint)sizeof(void*));

            vtable[0] = (delegate* unmanaged[MemberFunction]<void*, Guid*, void**, int>)&QueryInterface;
            vtable[1] = (delegate* unmanaged[MemberFunction]<void*, uint>)&AddRef;
            vtable[2] = (delegate* unmanaged[MemberFunction]<void*, uint>)&ReleaseUnmanaged;

            Instance* instance = (Instance*)NativeMemory.Alloc((nuint)sizeof(Instance));

            instance->Vtable = vtable;
            instance->ReferenceCount = 1;

            return instance;
        }

        public static int GetReferenceCount(void* pointer)
        {
            return Volatile.Read(ref ((Instance*)pointer)->ReferenceCount);
        }

        public static void Release(void* pointer)
        {
            _ = Marshal.Release((nint)pointer);
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
        private static int QueryInterface(void* thisPtr, Guid* riid, void** ppvObject)
        {
            if (*riid != IID_IUnknown)
            {
                *ppvObject = null;

                return E_NOINTERFACE;
            }

            _ = Interlocked.Increment(ref ((Instance*)thisPtr)->ReferenceCount);

            *ppvObject = thisPtr;

            return 0;
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
        private static uint AddRef(void* thisPtr)
        {
            return (uint)Interlocked.Increment(ref ((Instance*)thisPtr)->ReferenceCount);
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
        private static uint ReleaseUnmanaged(void* thisPtr)
        {
            Instance* instance = (Instance*)thisPtr;
            uint referenceCount = (uint)Interlocked.Decrement(ref instance->ReferenceCount);

            if (referenceCount == 0)
            {
                NativeMemory.Free(instance->Vtable);
                NativeMemory.Free(instance);
            }

            return referenceCount;
        }
    }
}