// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using WindowsRuntime;
using WindowsRuntime.InteropServices;
using WindowsRuntime.InteropServices.Marshalling;
using static System.Runtime.InteropServices.ComWrappers;

namespace ABI.WindowsRuntime.InteropServices;

/// <summary>
/// Exposes cached CLR property descriptors through the shared WinUI and UWP XAML <c>ICustomProperty</c> vtable.
/// </summary>
[WindowsRuntimeImplementationOnlyMember]
public sealed unsafe class WindowsRuntimeCustomPropertyComWrappersMarshallerAttribute : WindowsRuntimeComWrappersMarshallerAttribute
{
    /// <inheritdoc/>
    public override void* GetOrCreateComInterfaceForObject(object value)
    {
        return WindowsRuntimeComWrappersMarshal.GetOrCreateComInterfaceForObject(value, CreateComInterfaceFlags.TrackerSupport);
    }

    /// <inheritdoc/>
    public override ComInterfaceEntry* ComputeVtables(out int count)
    {
        count = sizeof(CustomPropertyInterfaceEntries) / sizeof(ComInterfaceEntry);

        return (ComInterfaceEntry*)Unsafe.AsPointer(in CustomPropertyInterfaceEntriesImpl.Entries);
    }
}

/// <summary>
/// The interface entries for a cached property descriptor.
/// </summary>
file struct CustomPropertyInterfaceEntries
{
    public ComInterfaceEntry ICustomProperty;
    public ComInterfaceEntry IStringable;
    public ComInterfaceEntry IWeakReferenceSource;
    public ComInterfaceEntry IMarshal;
    public ComInterfaceEntry IAgileObject;
    public ComInterfaceEntry IInspectable;
    public ComInterfaceEntry IUnknown;
}

/// <summary>
/// Initializes the shared property descriptor interface entries.
/// </summary>
file static class CustomPropertyInterfaceEntriesImpl
{
    /// <summary>
    /// The immutable descriptor interface entries.
    /// </summary>
    [FixedAddressValueType]
    public static readonly CustomPropertyInterfaceEntries Entries;

    /// <summary>
    /// Initializes <see cref="Entries"/>.
    /// </summary>
    static CustomPropertyInterfaceEntriesImpl()
    {
        Entries.ICustomProperty.IID = WellKnownWindowsInterfaceIIDs.IID_ICustomProperty;
        Entries.ICustomProperty.Vtable = CustomPropertyImpl.Vtable;
        Entries.IStringable.IID = WellKnownWindowsInterfaceIIDs.IID_IStringable;
        Entries.IStringable.Vtable = IStringableImpl.Vtable;
        Entries.IWeakReferenceSource.IID = WellKnownWindowsInterfaceIIDs.IID_IWeakReferenceSource;
        Entries.IWeakReferenceSource.Vtable = IWeakReferenceSourceImpl.Vtable;
        Entries.IMarshal.IID = WellKnownWindowsInterfaceIIDs.IID_IMarshal;
        Entries.IMarshal.Vtable = IMarshalImpl.Vtable;
        Entries.IAgileObject.IID = WellKnownWindowsInterfaceIIDs.IID_IAgileObject;
        Entries.IAgileObject.Vtable = IAgileObjectImpl.Vtable;
        Entries.IInspectable.IID = WellKnownWindowsInterfaceIIDs.IID_IInspectable;
        Entries.IInspectable.Vtable = IInspectableImpl.Vtable;
        Entries.IUnknown.IID = WellKnownWindowsInterfaceIIDs.IID_IUnknown;
        Entries.IUnknown.Vtable = IUnknownImpl.Vtable;
    }
}

/// <summary>
/// Implements the read-only property descriptor ABI.
/// </summary>
file static unsafe class CustomPropertyImpl
{
    /// <summary>
    /// The immutable property descriptor vtable.
    /// </summary>
    [FixedAddressValueType]
    private static readonly ICustomPropertyVftbl Vftbl;

    /// <summary>
    /// Initializes <see cref="Vftbl"/>.
    /// </summary>
    static CustomPropertyImpl()
    {
        *(IInspectableVftbl*)Unsafe.AsPointer(ref Vftbl) = *(IInspectableVftbl*)IInspectableImpl.Vtable;
        Vftbl.get_Type = &GetType;
        Vftbl.get_Name = &GetName;
        Vftbl.GetValue = &GetValue;
        Vftbl.SetValue = &SetValue;
        Vftbl.GetIndexedValue = &GetIndexedValue;
        Vftbl.SetIndexedValue = &SetIndexedValue;
        Vftbl.get_CanWrite = &GetCanWrite;
        Vftbl.get_CanRead = &GetCanRead;
    }

    /// <summary>
    /// Gets the property descriptor vtable.
    /// </summary>
    public static nint Vtable => (nint)Unsafe.AsPointer(in Vftbl);

    /// <summary>
    /// Marshals the CLR property type to a <c>TypeName</c> whose name HSTRING is owned by the caller.
    /// </summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT GetType(void* thisPtr, ABI.System.Type* type)
    {
        *type = default;

        try
        {
            *type = ABI.System.TypeMarshaller.ConvertToUnmanaged(
                ComInterfaceDispatch.GetInstance<global::WindowsRuntime.InteropServices.WindowsRuntimeCustomProperty>((ComInterfaceDispatch*)thisPtr).Type);

            return WellKnownErrorCodes.S_OK;
        }
        catch (Exception e)
        {
            return RestrictedErrorInfoExceptionMarshaller.ConvertToUnmanaged(e);
        }
    }

    /// <summary>
    /// Returns the CLR property name as an HSTRING owned by the caller.
    /// </summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT GetName(void* thisPtr, HSTRING* name)
    {
        *name = null;

        try
        {
            *name = HStringMarshaller.ConvertToUnmanaged(
                ComInterfaceDispatch.GetInstance<global::WindowsRuntime.InteropServices.WindowsRuntimeCustomProperty>((ComInterfaceDispatch*)thisPtr).Name);

            return WellKnownErrorCodes.S_OK;
        }
        catch (Exception e)
        {
            return RestrictedErrorInfoExceptionMarshaller.ConvertToUnmanaged(e);
        }
    }

    /// <summary>
    /// Returns an owned reference to the marshalled CLR property value.
    /// </summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT GetValue(void* thisPtr, void* target, void** value)
    {
        *value = null;

        try
        {
            object? instance = WindowsRuntimeObjectMarshaller.ConvertToManaged(target);

            ArgumentNullException.ThrowIfNull(instance);

            object? result = ComInterfaceDispatch.GetInstance<global::WindowsRuntime.InteropServices.WindowsRuntimeCustomProperty>((ComInterfaceDispatch*)thisPtr).GetValue(instance);
            WindowsRuntimeObjectReferenceValue reference = WindowsRuntimeObjectMarshaller.ConvertToUnmanaged(result);

            *value = reference.DetachThisPtrUnsafe();

            return WellKnownErrorCodes.S_OK;
        }
        catch (Exception e)
        {
            return RestrictedErrorInfoExceptionMarshaller.ConvertToUnmanaged(e);
        }
    }

    /// <summary>
    /// Reports that properties are read-only.
    /// </summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT SetValue(void* thisPtr, void* target, void* value)
    {
        return GetNotSupportedError();
    }

    /// <summary>
    /// Reports that indexed reads are unsupported.
    /// </summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT GetIndexedValue(void* thisPtr, void* target, void* index, void** value)
    {
        *value = null;

        return GetNotSupportedError();
    }

    /// <summary>
    /// Reports that indexed writes are unsupported.
    /// </summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT SetIndexedValue(void* thisPtr, void* target, void* value, void* index)
    {
        return GetNotSupportedError();
    }

    /// <summary>
    /// Reports that properties are not writable.
    /// </summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT GetCanWrite(void* thisPtr, byte* value)
    {
        *value = 0;

        return WellKnownErrorCodes.S_OK;
    }

    /// <summary>
    /// Reports that properties are readable.
    /// </summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT GetCanRead(void* thisPtr, byte* value)
    {
        *value = 1;

        return WellKnownErrorCodes.S_OK;
    }

    /// <summary>
    /// Converts a <see cref="NotSupportedException"/> to an HRESULT and sets restricted error information.
    /// </summary>
    /// <returns>The marshalled error code.</returns>
    private static HRESULT GetNotSupportedError()
    {
        try
        {
            throw new NotSupportedException();
        }
        catch (Exception e)
        {
            return RestrictedErrorInfoExceptionMarshaller.ConvertToUnmanaged(e);
        }
    }
}
