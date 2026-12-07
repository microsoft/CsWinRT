// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

#define WINDOWS_RUNTIME_IMPLEMENTATION_ONLY_FILE

using System;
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
            return ICustomPropertyProviderImpl.GetBuiltInInterfaceEntries(out count);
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
