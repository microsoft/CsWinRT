// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Foundation;
using WindowsRuntime;
using WindowsRuntime.InteropServices;
using WindowsRuntime.InteropServices.Marshalling;
using static System.Runtime.InteropServices.ComWrappers;

#pragma warning disable IL2026, IDE1006

[assembly: TypeMap<WindowsRuntimeComWrappersTypeMapGroup>(
    value: "Windows.Foundation.IReference`1<Windows.Foundation.EventRegistrationToken>",
    target: typeof(EventRegistrationToken),
    trimTarget: typeof(EventRegistrationToken))]

[assembly: TypeMap<WindowsRuntimeIidTypeMapGroup>(
    value: "[#System]System.Nullable`1[[WinRT.Runtime]WindowsRuntime.InteropServices.EventRegistrationToken]",
    target: typeof(ABI.WindowsRuntime.InteropServices.EventRegistrationTokenIidProvider),
    trimTarget: typeof(EventRegistrationToken))]

namespace ABI.WindowsRuntime.InteropServices;

/// <summary>
/// IID metadata for the nullable projection of <see cref="global::WindowsRuntime.InteropServices.EventRegistrationToken"/>.
/// </summary>
[Guid("A9B18291-CE2A-5DAE-8A23-B7F7388416DB")]
file static class EventRegistrationTokenIidProvider;

/// <summary>
/// Marshaller for <see cref="EventRegistrationToken"/>.
/// </summary>
[WindowsRuntimeImplementationOnlyMember]
public static unsafe class EventRegistrationTokenMarshaller
{
    /// <inheritdoc cref="WindowsRuntimeValueTypeMarshaller.BoxToUnmanaged{T}(T?, CreateComInterfaceFlags, in Guid)"/>
    public static WindowsRuntimeObjectReferenceValue BoxToUnmanaged(EventRegistrationToken? value)
    {
        return WindowsRuntimeValueTypeMarshaller.BoxToUnmanaged(value, CreateComInterfaceFlags.None, in WellKnownWindowsInterfaceIIDs.IID_IReferenceOfEventRegistrationToken);
    }

    /// <inheritdoc cref="WindowsRuntimeValueTypeMarshaller.UnboxToManaged(void*)"/>
    public static EventRegistrationToken? UnboxToManaged(void* value)
    {
        return WindowsRuntimeValueTypeMarshaller.UnboxToManaged<EventRegistrationToken>(value);
    }
}

/// <summary>
/// The set of <see cref="ComInterfaceEntry"/> values for <see cref="EventRegistrationToken"/>.
/// </summary>
file struct EventRegistrationTokenInterfaceEntries
{
    public ComInterfaceEntry IReferenceOfEventRegistrationToken;
    public ComInterfaceEntry IPropertyValue;
    public ComInterfaceEntry IStringable;
    public ComInterfaceEntry IWeakReferenceSource;
    public ComInterfaceEntry IMarshal;
    public ComInterfaceEntry IAgileObject;
    public ComInterfaceEntry IInspectable;
    public ComInterfaceEntry IUnknown;
}

/// <summary>
/// The implementation of <see cref="EventRegistrationTokenInterfaceEntries"/>.
/// </summary>
file static class EventRegistrationTokenInterfaceEntriesImpl
{
    /// <summary>
    /// The <see cref="EventRegistrationTokenInterfaceEntries"/> value for <see cref="EventRegistrationToken"/>.
    /// </summary>
    [FixedAddressValueType]
    public static readonly EventRegistrationTokenInterfaceEntries Entries;

    /// <summary>
    /// Initializes <see cref="Entries"/>.
    /// </summary>
    static EventRegistrationTokenInterfaceEntriesImpl()
    {
        Entries.IReferenceOfEventRegistrationToken.IID = WellKnownWindowsInterfaceIIDs.IID_IReferenceOfEventRegistrationToken;
        Entries.IReferenceOfEventRegistrationToken.Vtable = EventRegistrationTokenReferenceImpl.Vtable;
        Entries.IPropertyValue.IID = WellKnownWindowsInterfaceIIDs.IID_IPropertyValue;
        Entries.IPropertyValue.Vtable = IPropertyValueImpl.OtherTypeVtable;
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
/// The set of <see cref="ComInterfaceEntry"/> values for <see cref="EventRegistrationToken"/> with the default custom property provider.
/// </summary>
file struct EventRegistrationTokenWithCustomPropertyProviderInterfaceEntries
{
    public ComInterfaceEntry ICustomPropertyProvider;
    public ComInterfaceEntry IReferenceOfEventRegistrationToken;
    public ComInterfaceEntry IPropertyValue;
    public ComInterfaceEntry IStringable;
    public ComInterfaceEntry IWeakReferenceSource;
    public ComInterfaceEntry IMarshal;
    public ComInterfaceEntry IAgileObject;
    public ComInterfaceEntry IInspectable;
    public ComInterfaceEntry IUnknown;
}

/// <summary>
/// The implementation of <see cref="EventRegistrationTokenWithCustomPropertyProviderInterfaceEntries"/>.
/// </summary>
file static class EventRegistrationTokenWithCustomPropertyProviderInterfaceEntriesImpl
{
    /// <summary>
    /// The <see cref="EventRegistrationTokenWithCustomPropertyProviderInterfaceEntries"/> value for <see cref="EventRegistrationToken"/>.
    /// </summary>
    [FixedAddressValueType]
    public static readonly EventRegistrationTokenWithCustomPropertyProviderInterfaceEntries Entries;

    /// <summary>
    /// Initializes <see cref="Entries"/>.
    /// </summary>
    static EventRegistrationTokenWithCustomPropertyProviderInterfaceEntriesImpl()
    {
        Entries.ICustomPropertyProvider.IID = ICustomPropertyProviderImpl.IID;
        Entries.ICustomPropertyProvider.Vtable = ICustomPropertyProviderImpl.Vtable;
        Entries.IReferenceOfEventRegistrationToken.IID = WellKnownWindowsInterfaceIIDs.IID_IReferenceOfEventRegistrationToken;
        Entries.IReferenceOfEventRegistrationToken.Vtable = EventRegistrationTokenReferenceImpl.Vtable;
        Entries.IPropertyValue.IID = WellKnownWindowsInterfaceIIDs.IID_IPropertyValue;
        Entries.IPropertyValue.Vtable = IPropertyValueImpl.OtherTypeVtable;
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
/// A custom <see cref="WindowsRuntimeComWrappersMarshallerAttribute"/> implementation for <see cref="EventRegistrationToken"/>.
/// </summary>
internal sealed unsafe class EventRegistrationTokenComWrappersMarshallerAttribute : WindowsRuntimeComWrappersMarshallerAttribute
{
    /// <inheritdoc/>
    public override void* GetOrCreateComInterfaceForObject(object value)
    {
        return WindowsRuntimeComWrappersMarshal.GetOrCreateComInterfaceForObject(value, CreateComInterfaceFlags.None);
    }

    /// <inheritdoc/>
    public override ComInterfaceEntry* ComputeVtables(out int count)
    {
        if (WindowsRuntimeFeatureSwitches.EnableDefaultCustomPropertyProviderSupport)
        {
            count = sizeof(EventRegistrationTokenWithCustomPropertyProviderInterfaceEntries) / sizeof(ComInterfaceEntry);

            return (ComInterfaceEntry*)Unsafe.AsPointer(in EventRegistrationTokenWithCustomPropertyProviderInterfaceEntriesImpl.Entries);
        }

        count = sizeof(EventRegistrationTokenInterfaceEntries) / sizeof(ComInterfaceEntry);

        return (ComInterfaceEntry*)Unsafe.AsPointer(in EventRegistrationTokenInterfaceEntriesImpl.Entries);
    }

    /// <inheritdoc/>
    public override object CreateObject(void* value, out CreatedWrapperFlags wrapperFlags)
    {
        wrapperFlags = CreatedWrapperFlags.NonWrapping;

        return WindowsRuntimeValueTypeMarshaller.UnboxToManagedUnsafe<EventRegistrationToken>(value, in WellKnownWindowsInterfaceIIDs.IID_IReferenceOfEventRegistrationToken);
    }
}

/// <summary>
/// Binding type for the <c>IReference`1</c> implementation for <see cref="EventRegistrationToken"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
file unsafe struct EventRegistrationTokenReferenceVftbl
{
    public delegate* unmanaged[MemberFunction]<void*, Guid*, void**, HRESULT> QueryInterface;
    public delegate* unmanaged[MemberFunction]<void*, uint> AddRef;
    public delegate* unmanaged[MemberFunction]<void*, uint> Release;
    public delegate* unmanaged[MemberFunction]<void*, uint*, Guid**, HRESULT> GetIids;
    public delegate* unmanaged[MemberFunction]<void*, HSTRING*, HRESULT> GetRuntimeClassName;
    public delegate* unmanaged[MemberFunction]<void*, TrustLevel*, HRESULT> GetTrustLevel;
    public delegate* unmanaged[MemberFunction]<void*, EventRegistrationToken*, HRESULT> get_Value;
}

/// <summary>
/// The <c>IReference`1</c> implementation for <see cref="EventRegistrationToken"/>.
/// </summary>
file static unsafe class EventRegistrationTokenReferenceImpl
{
    /// <summary>
    /// The <see cref="EventRegistrationTokenReferenceVftbl"/> value for the managed <c>IReference`1</c> implementation.
    /// </summary>
    [FixedAddressValueType]
    private static readonly EventRegistrationTokenReferenceVftbl Vftbl;

    /// <summary>
    /// Initializes <see cref="Vftbl"/>.
    /// </summary>
    static EventRegistrationTokenReferenceImpl()
    {
        *(IInspectableVftbl*)Unsafe.AsPointer(ref Vftbl) = *(IInspectableVftbl*)IInspectableImpl.Vtable;

        Vftbl.get_Value = &get_Value;
    }

    /// <summary>
    /// Gets a pointer to the managed <c>IReference`1</c> implementation.
    /// </summary>
    public static nint Vtable
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (nint)Unsafe.AsPointer(in Vftbl);
    }

    /// <see href="https://learn.microsoft.com/uwp/api/windows.foundation.ireference-1.value"/>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT get_Value(void* thisPtr, EventRegistrationToken* result)
    {
        if (result is null)
        {
            return WellKnownErrorCodes.E_POINTER;
        }

        try
        {
            *result = (EventRegistrationToken)ComInterfaceDispatch.GetInstance<object>((ComInterfaceDispatch*)thisPtr);

            return WellKnownErrorCodes.S_OK;
        }
        catch (Exception e)
        {
            return RestrictedErrorInfoExceptionMarshaller.ConvertToUnmanaged(e);
        }
    }
}
