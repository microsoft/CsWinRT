// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using WindowsRuntime.InteropServices.Marshalling;
using static System.Runtime.InteropServices.ComWrappers;

namespace WindowsRuntime.InteropServices;

/// <inheritdoc/>
public static unsafe partial class ICustomPropertyProviderImpl
{
    /// <summary>
    /// Gets the shared COM interface table for built-in mapped objects with CLR property support.
    /// </summary>
    /// <param name="count">The number of entries in the table.</param>
    /// <returns>A pointer to immutable, fixed-address entries that remain valid for the lifetime of the process.</returns>
    internal static ComInterfaceEntry* GetBuiltInInterfaceEntries(out int count)
    {
        count = sizeof(CustomPropertyProviderInterfaceEntries) / sizeof(ComInterfaceEntry);

        return (ComInterfaceEntry*)Unsafe.AsPointer(in CustomPropertyProviderInterfaceEntriesImpl.Entries);
    }

    /// <summary>
    /// Gets the property provider vtable for built-in mapped objects.
    /// </summary>
    internal static nint BuiltInVtable => (nint)Unsafe.AsPointer(in BuiltInVtableImpl.Vftbl);

    /// <summary>
    /// Returns a caller-owned <c>ICustomProperty</c> reference for a matching CLR property name, or null if none matches.
    /// </summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT GetBuiltInCustomProperty(void* thisPtr, HSTRING name, void** property)
    {
        *property = null;

        try
        {
            object instance = ComInterfaceDispatch.GetInstance<object>((ComInterfaceDispatch*)thisPtr);
            WindowsRuntimeCustomProperty? descriptor = WindowsRuntimeCustomPropertyProviderComWrappersMarshallerAttribute
                .GetProvider(instance).GetCustomProperty(HStringMarshaller.ConvertToManagedUnsafe(name));

            if (descriptor is not null)
            {
                *property = (void*)WindowsRuntimeComWrappers.GetOrCreateComInterfaceForObjectExact(
                    descriptor, in WellKnownWindowsInterfaceIIDs.IID_ICustomProperty);
            }

            return WellKnownErrorCodes.S_OK;
        }
        catch (Exception e)
        {
            return RestrictedErrorInfoExceptionMarshaller.ConvertToUnmanaged(e);
        }
    }

    /// <summary>
    /// Returns null because the built-in CLR property catalogs contain no indexed properties.
    /// </summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static HRESULT GetBuiltInIndexedProperty(void* thisPtr, HSTRING name, ABI.System.Type type, void** property)
    {
        *property = null;

        return WellKnownErrorCodes.S_OK;
    }

    /// <summary>
    /// Holds the property-lookup vtable separately so type-only fallback providers do not retain the built-in property catalogs.
    /// </summary>
    private static class BuiltInVtableImpl
    {
        /// <summary>
        /// The immutable built-in property provider vtable.
        /// </summary>
        [FixedAddressValueType]
        public static readonly ICustomPropertyProviderVftbl Vftbl;

        /// <summary>
        /// Initializes <see cref="Vftbl"/>.
        /// </summary>
        static BuiltInVtableImpl()
        {
            *(IInspectableVftbl*)Unsafe.AsPointer(ref Vftbl) = *(IInspectableVftbl*)IInspectableImpl.Vtable;
            Vftbl.GetCustomProperty = &GetBuiltInCustomProperty;
            Vftbl.GetIndexedProperty = &GetBuiltInIndexedProperty;
            Vftbl.GetStringRepresentation = &ICustomPropertyProviderImpl.GetStringRepresentation;
            Vftbl.get_Type = &ICustomPropertyProviderImpl.GetType;
        }
    }
}

/// <summary>
/// The interface entries shared by built-in mapped object tracker CCWs.
/// </summary>
file struct CustomPropertyProviderInterfaceEntries
{
    public ComInterfaceEntry ICustomPropertyProvider;
    public ComInterfaceEntry IStringable;
    public ComInterfaceEntry IWeakReferenceSource;
    public ComInterfaceEntry IMarshal;
    public ComInterfaceEntry IAgileObject;
    public ComInterfaceEntry IInspectable;
    public ComInterfaceEntry IUnknown;
}

/// <summary>
/// Initializes the shared built-in mapped object interface entries.
/// </summary>
file static class CustomPropertyProviderInterfaceEntriesImpl
{
    /// <summary>
    /// The preinitializable interface entries, with <c>IUnknown</c> last.
    /// </summary>
    [FixedAddressValueType]
    public static readonly CustomPropertyProviderInterfaceEntries Entries;

    /// <summary>
    /// Initializes <see cref="Entries"/>.
    /// </summary>
    static CustomPropertyProviderInterfaceEntriesImpl()
    {
        Entries.ICustomPropertyProvider.IID = WellKnownWindowsInterfaceIIDs.IID_ICustomPropertyProvider;
        Entries.ICustomPropertyProvider.Vtable = ICustomPropertyProviderImpl.BuiltInVtable;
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
