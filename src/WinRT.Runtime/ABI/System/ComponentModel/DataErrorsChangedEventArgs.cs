// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using WindowsRuntime;
using WindowsRuntime.InteropServices;
using WindowsRuntime.InteropServices.Marshalling;

#pragma warning disable IL2026

[assembly: TypeMap<WindowsRuntimeComWrappersTypeMapGroup>(
    value: "Microsoft.UI.Xaml.Data.DataErrorsChangedEventArgs",
    target: typeof(ABI.System.ComponentModel.DataErrorsChangedEventArgs),
    trimTarget: typeof(DataErrorsChangedEventArgs))]

[assembly: TypeMap<WindowsRuntimeIidTypeMapGroup>(
    value: "[#System]System.ComponentModel.DataErrorsChangedEventArgs",
    target: typeof(ABI.System.ComponentModel.DataErrorsChangedEventArgsIidProvider),
    trimTarget: typeof(DataErrorsChangedEventArgs))]

[assembly: TypeMapAssociation<WindowsRuntimeComWrappersTypeMapGroup>(
    typeof(DataErrorsChangedEventArgs),
    typeof(ABI.System.ComponentModel.DataErrorsChangedEventArgs))]

namespace ABI.System.ComponentModel;

/// <summary>
/// IID metadata for <see cref="global::System.ComponentModel.DataErrorsChangedEventArgs"/>.
/// </summary>
[Guid("D026DD64-5F26-5F15-A86A-0DEC8A431796")]
file static class DataErrorsChangedEventArgsIidProvider;

/// <summary>
/// ABI type for <see cref="global::System.ComponentModel.DataErrorsChangedEventArgs"/>.
/// </summary>
/// <see href="https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.data.dataerrorschangedeventargs"/>
[WindowsRuntimeType]
[WindowsRuntimeClassName("Microsoft.UI.Xaml.Data.DataErrorsChangedEventArgs")]
[WindowsRuntimeMappedType(typeof(global::System.ComponentModel.DataErrorsChangedEventArgs))]
[DataErrorsChangedEventArgsComWrappersMarshaller]
file static class DataErrorsChangedEventArgs;

/// <summary>
/// Marshaller for <see cref="global::System.ComponentModel.DataErrorsChangedEventArgs"/>.
/// </summary>
[WindowsRuntimeImplementationOnlyMember]
public static unsafe class DataErrorsChangedEventArgsMarshaller
{
    /// <inheritdoc cref="WindowsRuntimeObjectMarshaller.ConvertToUnmanaged"/>
    public static WindowsRuntimeObjectReferenceValue ConvertToUnmanaged(global::System.ComponentModel.DataErrorsChangedEventArgs? value)
    {
        return value is null ? default : new(DataErrorsChangedEventArgsRuntimeClassFactory.CreateInstance(value.PropertyName));
    }

    /// <inheritdoc cref="WindowsRuntimeObjectMarshaller.ConvertToManaged"/>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static global::System.ComponentModel.DataErrorsChangedEventArgs? ConvertToManaged(void* value)
    {
        if (value is null)
        {
            return null;
        }

        // Extract the property name from the native object
        HSTRING propertyName;

        IDataErrorsChangedEventArgsVftbl.get_PropertyNameUnsafe(value, &propertyName).Assert();

        // Convert to a managed 'string' and create the managed object for the args as well
        try
        {
            return new global::System.ComponentModel.DataErrorsChangedEventArgs(HStringMarshaller.ConvertToManaged(propertyName));
        }
        finally
        {
            HStringMarshaller.Free(propertyName);
        }
    }
}

/// <summary>
/// A custom <see cref="WindowsRuntimeComWrappersMarshallerAttribute"/> implementation for <see cref="global::System.ComponentModel.DataErrorsChangedEventArgs"/>.
/// </summary>
file sealed unsafe class DataErrorsChangedEventArgsComWrappersMarshallerAttribute : WindowsRuntimeCustomPropertyProviderComWrappersMarshallerAttribute
{
    /// <inheritdoc/>
    internal override WindowsRuntimeCustomProperty? GetCustomProperty(ReadOnlySpan<char> name)
    {
        return DataErrorsChangedEventArgsCustomProperties.Get(name);
    }

    /// <inheritdoc/>
    public override void* GetOrCreateComInterfaceForObject(object value)
    {
        return DataErrorsChangedEventArgsRuntimeClassFactory.CreateInstance(((global::System.ComponentModel.DataErrorsChangedEventArgs)value).PropertyName);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public override object CreateObject(void* value, out CreatedWrapperFlags wrapperFlags)
    {
        wrapperFlags = CreatedWrapperFlags.NonWrapping;

        IUnknownVftbl.QueryInterfaceUnsafe(value, in WellKnownWindowsInterfaceIIDs.IID_DataErrorsChangedEventArgs, out void* result).Assert();

        try
        {
            return DataErrorsChangedEventArgsMarshaller.ConvertToManaged(result)!;
        }
        finally
        {
            WindowsRuntimeUnknownMarshaller.Free(result);
        }
    }
}

/// <summary>
/// The runtime class factory for <see cref="global::System.ComponentModel.DataErrorsChangedEventArgs"/>.
/// </summary>
file static unsafe class DataErrorsChangedEventArgsRuntimeClassFactory
{
    /// <summary>
    /// The singleton instance for the activation factory.
    /// </summary>
    private static readonly WindowsRuntimeObjectReference NativeObject = WindowsRuntimeObjectReference.GetActivationFactory(
        runtimeClassName: "Microsoft.UI.Xaml.Data.DataErrorsChangedEventArgs",
        iid: in WellKnownWindowsInterfaceIIDs.IID_DataErrorsChangedEventArgsRuntimeClassFactory);

    /// <summary>
    /// Creates a new native instance for <see cref="global::System.ComponentModel.DataErrorsChangedEventArgs"/>.
    /// </summary>
    /// <param name="propertyName">The property name to use.</param>
    /// <returns>The new native instance for <see cref="global::System.ComponentModel.DataErrorsChangedEventArgs"/>.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void* CreateInstance(string? propertyName)
    {
        WindowsRuntimeActivationHelper.ActivateInstanceUnsafe(
            activationFactoryObjectReference: NativeObject,
            param0: propertyName,
            baseInterface: null,
            innerInterface: out void* innerInterface,
            defaultInterface: out void* defaultInterface);

        // The value of 'innerInterface' should always be 'null', but let's release it just in case
        WindowsRuntimeUnknownMarshaller.Free(innerInterface);

        return defaultInterface;
    }
}
