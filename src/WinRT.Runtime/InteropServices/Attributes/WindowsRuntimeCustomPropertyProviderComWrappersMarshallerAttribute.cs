// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

#define WINDOWS_RUNTIME_IMPLEMENTATION_ONLY_FILE

using System;
using System.Runtime.CompilerServices;
using static System.Runtime.InteropServices.ComWrappers;

namespace WindowsRuntime.InteropServices;

/// <summary>
/// Supplies COM interface tables and cached CLR property lookup for tracker CCWs of built-in mapped reference types.
/// </summary>
/// <remarks>
/// Ordinary value marshalling remains in each type's marshaller. Both the default and built-in custom property provider
/// switches must be enabled to expose CLR properties, without disabling standard COM interfaces when either switch is off.
/// </remarks>
[WindowsRuntimeImplementationOnlyMember]
public abstract unsafe class WindowsRuntimeCustomPropertyProviderComWrappersMarshallerAttribute : WindowsRuntimeComWrappersMarshallerAttribute
{
    /// <summary>
    /// Gets the descriptor for a public CLR property.
    /// </summary>
    /// <param name="name">The property name supplied by XAML.</param>
    /// <returns>The cached descriptor, or <see langword="null"/> if no property matches.</returns>
    internal abstract WindowsRuntimeCustomProperty? GetCustomProperty(ReadOnlySpan<char> name);

    /// <inheritdoc/>
    public override ComInterfaceEntry* ComputeVtables(out int count)
    {
        if (WindowsRuntimeFeatureSwitches.EnableDefaultCustomPropertyProviderSupport &&
            WindowsRuntimeFeatureSwitches.EnableBuiltInMappedTypeCustomPropertyProviderSupport)
        {
            count = sizeof(CustomPropertyProviderInterfaceEntries) / sizeof(ComInterfaceEntry);

            return (ComInterfaceEntry*)Unsafe.AsPointer(in CustomPropertyProviderInterfaceEntriesImpl.Entries);
        }

        WindowsRuntimeVtableInfo info = WindowsRuntimeMarshallingInfo.GetInfo(typeof(object)).GetVtableInfo();

        count = info.Count;

        return info.VtableEntries;
    }

    /// <summary>
    /// Resolves the provider associated with a built-in mapped object.
    /// </summary>
    /// <param name="instance">The mapped managed object.</param>
    /// <returns>The object's marshaller and property provider.</returns>
    internal static WindowsRuntimeCustomPropertyProviderComWrappersMarshallerAttribute GetProvider(object instance)
    {
        return (WindowsRuntimeCustomPropertyProviderComWrappersMarshallerAttribute)WindowsRuntimeMarshallingInfo
            .GetInfo(instance.GetType()).GetComWrappersMarshaller();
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
