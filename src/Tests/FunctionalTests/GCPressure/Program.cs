// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using TestComponent;
using TestComponentCSharp;
using Windows.Data.Json;
using Windows.Globalization;
using Windows.Storage.Streams;
using WindowsRuntime.InteropServices;
using Class = TestComponentCSharp.Class;

namespace GCPressure;

// Validates that each RCW adds the base GC memory pressure exactly once and that it's always removed, or that
// it's never added if the 'CSWINRT_ENABLE_BASE_GC_PRESSURE' feature switch is disabled ('GCPressureDisabled').
internal static unsafe class Program
{
#if TEST_GC_PRESSURE_DISABLED
    private const long BaseGCPressure = 0;
#else
    private const long BaseGCPressure = 1000;
#endif

    private static readonly Guid IID_IJsonValue = new("A3219ECB-F0B3-4DCD-BEEE-19D48CD3ED1E");

    private static readonly MemoryPressureMonitor Monitor = MemoryPressureMonitor.Create();

    private static int Main()
    {
        // Static members only need an activation factory, which is not an RCW
        CheckPressure("Static method", static () => Language.IsWellFormed("en-US"), 0);

        // RCWs created from managed code
        CheckPressure("Activated object", static () => new JsonObject(), BaseGCPressure);
        CheckPressure("Activated object with parameters", static () => new Language("en-US"), BaseGCPressure);
        CheckPressure("Activated composable object", static () => new Composable(), BaseGCPressure);
        CheckPressure("Activated composable object with parameters", static () => new Composable(42), BaseGCPressure);
        CheckPressure("Derived object", static () => new DerivedComposable(), BaseGCPressure);
        CheckPressure("Context-aware object", CreateContextAwareObject, BaseGCPressure);

        // RCWs created for objects coming from native code
        CheckPressure("Sealed return type", static () => JsonValue.CreateNumberValue(42), BaseGCPressure);
        CheckPressure("Object return type", static () => Class.BadRuntimeClassName, BaseGCPressure);
        CheckPressure("Delegate", static () => (ProvideUri)Class.BoxedDelegate, BaseGCPressure);
        CheckPressure("Interface return type", CreateInputStream, BaseGCPressure * 2);

        // Using additional interfaces must not add more memory pressure
        CheckPressure("Additional interfaces", UseAdditionalInterfaces, BaseGCPressure);
        CheckPressure("Additional interfaces on a derived object", UseAdditionalInterfacesOnDerivedObject, BaseGCPressure);
        CheckPressure("Additional object references", CreateAdditionalObjectReferences, BaseGCPressure);

        // The '[GCPressure]' attribute on this type ('High') is always respected, regardless of the feature switch
        CheckPressure("[GCPressure] type", static () => new Class(), BaseGCPressure + 1200000);

        CheckDispose();
        CheckConcurrentCreation();
        CheckWeakReference();

        return 100;
    }

    // Checks that the callback adds the expected memory pressure, and that all of it is removed once the result is collected
    private static void CheckPressure(string name, Func<object> callback, long expected)
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        static (long Added, long Removed) Run(Func<object> callback)
        {
            object result = callback();
            (long Added, long Removed) pressure = Monitor.Read();

            GC.KeepAlive(result);

            return pressure;
        }

        Collect();
        Monitor.Reset();

        Check(name, Run(callback), (expected, 0));

        Collect();

        Check($"{name} (collected)", Monitor.Read(), (expected, expected));
    }

    private static object CreateContextAwareObject()
    {
        NonAgileClass instance = new();

        if (GetObjectReference(instance).IsFreeThreaded)
        {
            throw new InvalidOperationException("The object reference should be context-aware.");
        }

        return instance;
    }

    private static object CreateInputStream()
    {
        InMemoryRandomAccessStream stream = new();

        // The returned object is a different native object, so there are two RCWs here
        return (stream, stream.GetInputStreamAt(0));
    }

    private static object UseAdditionalInterfaces()
    {
        JsonObject instance = new();

        _ = ((IDictionary<string, IJsonValue>)instance).Count;
        _ = instance.ValueType;
        _ = instance.ToString();

        return instance;
    }

    private static object UseAdditionalInterfacesOnDerivedObject()
    {
        DerivedComposable instance = new() { Value = 42 };

        _ = instance.One();

        return instance;
    }

    private static object CreateAdditionalObjectReferences()
    {
        JsonObject instance = new();
        List<object> references = [instance];

        for (int i = 0; i < 100; i++)
        {
            references.Add(GetObjectReference(instance).As(in IID_IJsonValue));
        }

        return references;
    }

    // Checks that disposing an object reference only removes the memory pressure once, after the last lease is returned
    private static void CheckDispose()
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Run()
        {
            JsonObject instance = new();
            WindowsRuntimeObjectReference objectReference = GetObjectReference(instance);
            WindowsRuntimeObjectReference additionalObjectReference = objectReference.As(in IID_IJsonValue);

            additionalObjectReference.Dispose();

            Check("Dispose (additional object reference)", Monitor.Read(), (BaseGCPressure, 0));

            objectReference.AddRefUnsafe();
            objectReference.Dispose();

            Check("Dispose (active lease)", Monitor.Read(), (BaseGCPressure, 0));

            objectReference.ReleaseUnsafe();

            Check("Dispose (lease returned)", Monitor.Read(), (BaseGCPressure, BaseGCPressure));

            objectReference.Dispose();
            GC.KeepAlive(instance);
        }

        Collect();
        Monitor.Reset();
        Run();
        Collect();

        Check("Dispose (collected)", Monitor.Read(), (BaseGCPressure, BaseGCPressure));
    }

    // Checks that all memory pressure is removed when multiple threads race to create the RCW for the same native object, given
    // that each of them can create one, but only one of them is actually used ('ComWrappers' just discards all the other ones)
    private static void CheckConcurrentCreation()
    {
        const int numberOfObjects = 200;
        const int numberOfThreads = 8;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static nint[] CreateNativeObjects()
        {
            nint[] pointers = new nint[numberOfObjects];

            for (int i = 0; i < pointers.Length; i++)
            {
                pointers[i] = (nint)WindowsRuntimeMarshal.ConvertToUnmanaged(JsonValue.CreateNumberValue(i));
            }

            return pointers;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Run(nint[] pointers)
        {
            object[][] results = new object[numberOfThreads][];
            Thread[] threads = new Thread[numberOfThreads];

            using Barrier barrier = new(numberOfThreads);

            for (int i = 0; i < numberOfThreads; i++)
            {
                int index = i;

                results[index] = new object[numberOfObjects];
                threads[index] = new Thread(() =>
                {
                    for (int j = 0; j < pointers.Length; j++)
                    {
                        barrier.SignalAndWait();

                        results[index][j] = WindowsRuntimeMarshal.ConvertToManaged((void*)pointers[j]);
                    }
                });

                threads[index].Start();
            }

            foreach (Thread thread in threads)
            {
                thread.Join();
            }

            for (int i = 1; i < numberOfThreads; i++)
            {
                for (int j = 0; j < numberOfObjects; j++)
                {
                    if (!ReferenceEquals(results[0][j], results[i][j]))
                    {
                        throw new InvalidOperationException("All threads should get the same RCW for the same native object.");
                    }
                }
            }

            GC.KeepAlive(results);
        }

        nint[] pointers = CreateNativeObjects();

        int attempts = 0;
        int collectionCount;

        // The private counters in Native AOT are not updated atomically if multiple threads are adding memory pressure
        // right after a gen2 GC, so just try again in the unlikely case where one happened while threads were running
        do
        {
            if (++attempts > 5)
            {
                throw new InvalidOperationException("Concurrent creation: there was a gen2 GC during every attempt.");
            }

            Collect();
            Monitor.Reset();

            collectionCount = GC.CollectionCount(2);

            Run(pointers);
        }
        while (Monitor.IsAffectedByConcurrentCollections && collectionCount != GC.CollectionCount(2));

        Collect();

        (long added, long removed) = Monitor.Read();

        Console.WriteLine($"Concurrent creation: added {added}, removed {removed}");

        // The number of discarded RCWs depends on timing, so only the minimum amount is known
        if (added != removed || added < BaseGCPressure * numberOfObjects || (BaseGCPressure == 0 && added != 0))
        {
            throw new InvalidOperationException($"Concurrent creation: unexpected memory pressure (added {added}, removed {removed}).");
        }

        foreach (nint pointer in pointers)
        {
            WindowsRuntimeMarshal.Free((void*)pointer);
        }
    }

    // Checks that an RCW that is created again by a weak reference also adds memory pressure
    private static void CheckWeakReference()
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        static nint Create(out WeakReference<Composable> weakReference)
        {
            Composable instance = new();

            weakReference = new WeakReference<Composable>(instance);

            return (nint)WindowsRuntimeMarshal.ConvertToUnmanaged(instance);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Run(WeakReference<Composable> weakReference)
        {
            if (!weakReference.TryGetTarget(out Composable target))
            {
                throw new InvalidOperationException("The weak reference should create a new RCW, as the native object is still alive.");
            }

            Check("Weak reference", Monitor.Read(), (BaseGCPressure, 0));

            GC.KeepAlive(target);
        }

        nint pointer = Create(out WeakReference<Composable> weakReference);

        Collect();
        Monitor.Reset();
        Run(weakReference);
        Collect();

        Check("Weak reference (collected)", Monitor.Read(), (BaseGCPressure, BaseGCPressure));

        WindowsRuntimeMarshal.Free((void*)pointer);
    }

    private static WindowsRuntimeObjectReference GetObjectReference(object instance)
    {
        return WindowsRuntimeComWrappersMarshal.TryUnwrapObjectReference(instance, out WindowsRuntimeObjectReference objectReference)
            ? objectReference
            : throw new InvalidOperationException("The object should have a native object reference.");
    }

    private static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    private static void Check(string name, (long Added, long Removed) actual, (long Added, long Removed) expected)
    {
        Console.WriteLine($"{name}: added {actual.Added}, removed {actual.Removed}");

        if (actual != expected)
        {
            throw new InvalidOperationException(
                $"{name}: unexpected memory pressure (added {actual.Added}, removed {actual.Removed}), " +
                $"expected (added {expected.Added}, removed {expected.Removed}).");
        }
    }

    private sealed class DerivedComposable : Composable;
}
