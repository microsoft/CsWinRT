// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Contoso;
using Windows.ApplicationModel.DataTransfer;
using WindowsRuntime.InteropServices;
using WindowsRuntime.InteropServices.Marshalling;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows10.0")]
[assembly: TypeMapAssemblyTarget<WindowsRuntimeComWrappersTypeMapGroup>("WinRT.Projection")]

internal static class Program
{
    private static void Main()
    {
        ExerciseWrappers();
        for (int i = 0; i < 10 && NativeObject.LiveObjects != 0; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        Check(NativeObject.LiveObjects == 0, "All native references must be released.");
        Console.WriteLine("Unique RCW fallback passed.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ExerciseWrappers()
    {
        using (NativeObject native = new("Windows.ApplicationModel.DataTransfer.DataPackage"))
        {
            WrapperSource source = native.Source;
            DataPackage packet = source.DataPackage;
            DataPackageView view = source.DataPackageView;
            Check(view.Value == 42, "An incompatible cached class must get a usable typed wrapper.");
            Check(ReferenceEquals(packet, source.DataPackage), "Fallback must preserve the original typed wrapper.");
            CheckInvalidCast(() => source.BaseView);
            GC.KeepAlive(view);
            GC.KeepAlive(packet);
        }
        using (NativeObject native = new("Contoso.Unknown"))
        {
            WrapperSource source = native.Source;
            object opaque = source.Opaque;
            Check(opaque is not DataPackage && opaque is not DataPackageView, "The first wrapper must be opaque.");
            Check(source.DataPackage.Value == 42, "Opaque-to-DataPackage marshalling must create a typed wrapper.");
            Check(source.DataPackageView.Value == 42, "Opaque-to-DataPackageView marshalling must create a typed wrapper.");
            Check(ReferenceEquals(opaque, source.Opaque), "The opaque cache entry must remain intact.");
            GC.KeepAlive(opaque);
        }
        using (NativeObject native = new("Windows.ApplicationModel.DataTransfer.DataPackageView"))
        {
            WrapperSource source = native.Source;
            DataPackageView view = source.DataPackageView;
            Check(ReferenceEquals(view, source.DataPackageView), "Compatible cached wrappers must retain identity.");
            Check(source.DataPackage.Value == 42, "DataPackage must also support a cached DataPackageView.");
            Check(ReferenceEquals(view, source.Opaque), "The original DataPackageView must remain cached.");
            GC.KeepAlive(view);
        }
    }

    private static void CheckInvalidCast(Func<object> action)
    {
        try
        {
            _ = action();
        }
        catch (InvalidCastException)
        {
            return;
        }
        throw new InvalidOperationException("An unselected class must retain the original incompatible-wrapper cast.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}

[WindowsRuntimeManagedOnlyType]
internal sealed unsafe class NativeObject : IDisposable
{
    private static readonly void** ValueVtable = CreateVtable(source: false);
    private static readonly void** SourceVtable = CreateVtable(source: true);
    private static int liveObjects;
    private readonly Instance* value;
    private readonly Instance* source;

    public NativeObject(string runtimeClassName)
    {
        value = Create(ValueVtable);
        value->Name = HStringMarshaller.ConvertToUnmanaged(runtimeClassName.AsSpan());
        source = Create(SourceVtable);
        source->Value = value;
        Interlocked.Increment(ref value->References);
    }

    public static int LiveObjects => Volatile.Read(ref liveObjects);
    public WrapperSource Source => ABI.Contoso.WrapperSourceMarshaller.ConvertToManaged(source);

    public void Dispose()
    {
        ReleaseCore(source);
        ReleaseCore(value);
    }

    private struct Instance
    {
        public void** Vtable;
        public int References;
        public void* Name;
        public Instance* Value;
    }

    private static Instance* Create(void** vtable)
    {
        Instance* instance = (Instance*)NativeMemory.AllocZeroed((nuint)sizeof(Instance));
        instance->Vtable = vtable;
        instance->References = 1;
        Interlocked.Increment(ref liveObjects);
        return instance;
    }

    private static void** CreateVtable(bool source)
    {
        int slots = source ? 10 : 7;
        void** table = (void**)RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(NativeObject), slots * sizeof(void*));
        table[0] = (delegate* unmanaged[MemberFunction]<Instance*, Guid*, void**, int>)&QueryInterface;
        table[1] = (delegate* unmanaged[MemberFunction]<Instance*, uint>)&AddRef;
        table[2] = (delegate* unmanaged[MemberFunction]<Instance*, uint>)&Release;
        table[3] = (delegate* unmanaged[MemberFunction]<Instance*, uint*, Guid**, int>)&GetIids;
        table[4] = (delegate* unmanaged[MemberFunction]<Instance*, void**, int>)&GetName;
        table[5] = (delegate* unmanaged[MemberFunction]<Instance*, int*, int>)&GetTrust;
        for (int i = 6; i < slots; i++)
        {
            table[i] = source
                ? (delegate* unmanaged[MemberFunction]<Instance*, void**, int>)&GetValue
                : (void*)(delegate* unmanaged[MemberFunction]<Instance*, int*, int>)&GetNumber;
        }
        return table;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static int QueryInterface(Instance* instance, Guid* iid, void** result)
    {
        bool isProjectedInterface = instance->Value == null
            ? *iid == new Guid("2741da10-1a17-4260-8d15-000000000001") ||
              *iid == new Guid("2741da10-1a17-4260-8d15-000000000002") ||
              *iid == new Guid("2741da10-1a17-4260-8d15-000000000003")
            : *iid == new Guid("2741da10-1a17-4260-8d15-000000000004");
        if (*iid == new Guid("00000000-0000-0000-c000-000000000046") ||
            *iid == new Guid("af86e2e0-b12d-4c6a-9c5a-d7aa65101e90") ||
            *iid == new Guid("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90") ||
            isProjectedInterface)
        {
            *result = instance;
            Interlocked.Increment(ref instance->References);
            return 0;
        }
        *result = null;
        return unchecked((int)0x80004002);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static uint AddRef(Instance* instance) => (uint)Interlocked.Increment(ref instance->References);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static uint Release(Instance* instance) => ReleaseCore(instance);

    private static uint ReleaseCore(Instance* instance)
    {
        int count = Interlocked.Decrement(ref instance->References);
        if (count == 0)
        {
            if (instance->Value != null)
            {
                ReleaseCore(instance->Value);
            }
            HStringMarshaller.Free(instance->Name);
            NativeMemory.Free(instance);
            Interlocked.Decrement(ref liveObjects);
        }
        return (uint)count;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static int GetIids(Instance* instance, uint* count, Guid** result)
    {
        *count = 0;
        *result = null;
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static int GetName(Instance* instance, void** result)
    {
        *result = HStringMarshaller.ConvertToUnmanaged(HStringMarshaller.ConvertToManaged(instance->Name).AsSpan());
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static int GetTrust(Instance* instance, int* result)
    {
        *result = 0;
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static int GetValue(Instance* instance, void** result)
    {
        Interlocked.Increment(ref instance->Value->References);
        *result = instance->Value;
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static int GetNumber(Instance* instance, int* result)
    {
        *result = 42;
        return 0;
    }
}
