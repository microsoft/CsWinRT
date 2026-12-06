// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Storage.Streams;
using WindowsRuntime;
using WindowsRuntime.InteropServices;
using WindowsRuntime.InteropServices.Marshalling;
using static System.Runtime.InteropServices.ComWrappers;

#pragma warning disable IL2026, IDE1006, CA1416

[assembly: TypeMap<WindowsRuntimeMetadataTypeMapGroup>(
    value: "Windows.Storage.Streams.InputStreamOptions",
    target: typeof(InputStreamOptions),
    trimTarget: typeof(InputStreamOptions))]

[assembly: TypeMap<WindowsRuntimeComWrappersTypeMapGroup>(
    value: "Windows.Foundation.IReference`1<Windows.Storage.Streams.InputStreamOptions>",
    target: typeof(InputStreamOptions),
    trimTarget: typeof(InputStreamOptions))]

[assembly: TypeMap<WindowsRuntimeIidTypeMapGroup>(
    value: "[#System]System.Nullable`1[[WinRT.Runtime]Windows.Storage.Streams.InputStreamOptions]",
    target: typeof(ABI.Windows.Storage.Streams.InputStreamOptionsIidProvider),
    trimTarget: typeof(InputStreamOptions))]

namespace ABI.Windows.Storage.Streams;

/// <summary>
/// IID metadata for the nullable projection of <see cref="global::Windows.Storage.Streams.InputStreamOptions"/>.
/// </summary>
[Guid("AEA3CA95-06D3-5B19-A94D-907D1E6BCF18")]
file static class InputStreamOptionsIidProvider;

/// <summary>
/// Marshaller for <see cref="InputStreamOptions"/>.
/// </summary>
[WindowsRuntimeImplementationOnlyMember]
public static unsafe class InputStreamOptionsMarshaller
{
    /// <inheritdoc cref="WindowsRuntimeValueTypeMarshaller.BoxToUnmanaged{T}(T?, CreateComInterfaceFlags, in Guid)"/>
    public static WindowsRuntimeObjectReferenceValue BoxToUnmanaged(InputStreamOptions? value)
    {
        return WindowsRuntimeValueTypeMarshaller.BoxToUnmanaged(value, CreateComInterfaceFlags.None, in WellKnownWindowsInterfaceIIDs.IID_IReferenceOfInputStreamOptions);
    }

    /// <inheritdoc cref="WindowsRuntimeValueTypeMarshaller.UnboxToManaged(void*)"/>
    public static InputStreamOptions? UnboxToManaged(void* value)
    {
        return WindowsRuntimeValueTypeMarshaller.UnboxToManaged<InputStreamOptions>(value);
    }
}

/// <summary>
/// The set of <see cref="ComInterfaceEntry"/> values for <see cref="InputStreamOptions"/>.
/// </summary>
file struct InputStreamOptionsInterfaceEntries
{
    public ComInterfaceEntry IReferenceOfInputStreamOptions;
    public ComInterfaceEntry IPropertyValue;
    public ComInterfaceEntry IStringable;
    public ComInterfaceEntry IWeakReferenceSource;
    public ComInterfaceEntry IMarshal;
    public ComInterfaceEntry IAgileObject;
    public ComInterfaceEntry IInspectable;
    public ComInterfaceEntry IUnknown;
}

/// <summary>
/// The implementation of <see cref="InputStreamOptionsInterfaceEntries"/>.
/// </summary>
file static class InputStreamOptionsInterfaceEntriesImpl
{
    /// <summary>
    /// The <see cref="InputStreamOptionsInterfaceEntries"/> value for <see cref="InputStreamOptions"/>.
    /// </summary>
    [FixedAddressValueType]
    public static readonly InputStreamOptionsInterfaceEntries Entries;

    /// <summary>
    /// Initializes <see cref="Entries"/>.
    /// </summary>
    static InputStreamOptionsInterfaceEntriesImpl()
    {
        Entries.IReferenceOfInputStreamOptions.IID = WellKnownWindowsInterfaceIIDs.IID_IReferenceOfInputStreamOptions;
        Entries.IReferenceOfInputStreamOptions.Vtable = IReferenceImpl.UInt32Enum;
        Entries.IPropertyValue.IID = WellKnownWindowsInterfaceIIDs.IID_IPropertyValue;
        Entries.IPropertyValue.Vtable = IPropertyValueImpl.UInt32EnumVtable;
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
/// The set of COM interface entries for <see cref="InputStreamOptions"/> with the default custom property provider.
/// </summary>
file struct InputStreamOptionsWithCustomPropertyProviderInterfaceEntries
{
    public ComInterfaceEntry ICustomPropertyProvider;
    public ComInterfaceEntry IReferenceOfInputStreamOptions;
    public ComInterfaceEntry IPropertyValue;
    public ComInterfaceEntry IStringable;
    public ComInterfaceEntry IWeakReferenceSource;
    public ComInterfaceEntry IMarshal;
    public ComInterfaceEntry IAgileObject;
    public ComInterfaceEntry IInspectable;
    public ComInterfaceEntry IUnknown;
}

/// <summary>
/// The default-provider interface entries for <see cref="InputStreamOptions"/>.
/// </summary>
file static class InputStreamOptionsWithCustomPropertyProviderInterfaceEntriesImpl
{
    /// <summary>
    /// The interface entries, including the default custom property provider.
    /// </summary>
    [FixedAddressValueType]
    public static readonly InputStreamOptionsWithCustomPropertyProviderInterfaceEntries Entries;

    /// <summary>
    /// Initializes <see cref="Entries"/>.
    /// </summary>
    static InputStreamOptionsWithCustomPropertyProviderInterfaceEntriesImpl()
    {
        Entries.ICustomPropertyProvider.IID = ICustomPropertyProviderImpl.IID;
        Entries.ICustomPropertyProvider.Vtable = ICustomPropertyProviderImpl.Vtable;
        Entries.IReferenceOfInputStreamOptions.IID = WellKnownWindowsInterfaceIIDs.IID_IReferenceOfInputStreamOptions;
        Entries.IReferenceOfInputStreamOptions.Vtable = IReferenceImpl.UInt32Enum;
        Entries.IPropertyValue.IID = WellKnownWindowsInterfaceIIDs.IID_IPropertyValue;
        Entries.IPropertyValue.Vtable = IPropertyValueImpl.UInt32EnumVtable;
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
/// A custom <see cref="WindowsRuntimeComWrappersMarshallerAttribute"/> implementation for <see cref="InputStreamOptions"/>.
/// </summary>
internal sealed unsafe class InputStreamOptionsComWrappersMarshallerAttribute : WindowsRuntimeComWrappersMarshallerAttribute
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
            count = sizeof(InputStreamOptionsWithCustomPropertyProviderInterfaceEntries) / sizeof(ComInterfaceEntry);

            return (ComInterfaceEntry*)Unsafe.AsPointer(in InputStreamOptionsWithCustomPropertyProviderInterfaceEntriesImpl.Entries);
        }

        count = sizeof(InputStreamOptionsInterfaceEntries) / sizeof(ComInterfaceEntry);

        return (ComInterfaceEntry*)Unsafe.AsPointer(in InputStreamOptionsInterfaceEntriesImpl.Entries);
    }

    /// <inheritdoc/>
    public override object CreateObject(void* value, out CreatedWrapperFlags wrapperFlags)
    {
        wrapperFlags = CreatedWrapperFlags.NonWrapping;

        return WindowsRuntimeValueTypeMarshaller.UnboxToManagedUnsafe<InputStreamOptions>(value, in WellKnownWindowsInterfaceIIDs.IID_IReferenceOfInputStreamOptions);
    }
}
