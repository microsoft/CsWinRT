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
