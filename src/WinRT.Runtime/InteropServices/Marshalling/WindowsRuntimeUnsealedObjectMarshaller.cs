// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Runtime.CompilerServices;

namespace WindowsRuntime.InteropServices.Marshalling;

/// <summary>
/// A marshaller for unsealed Windows Runtime objects.
/// </summary>
[WindowsRuntimeImplementationOnlyMember]
public static unsafe class WindowsRuntimeUnsealedObjectMarshaller
{
    /// <summary>
    /// Converts an unmanaged pointer to an unsealed Windows Runtime object to a managed object.
    /// </summary>
    /// <typeparam name="TCallback">The <see cref="IWindowsRuntimeUnsealedObjectComWrappersCallback"/> type to use for marshalling.</typeparam>
    /// <param name="value">The input object to convert to managed.</param>
    /// <returns>The resulting managed managed object.</returns>
    public static object? ConvertToManaged<TCallback>(void* value)
        where TCallback : IWindowsRuntimeUnsealedObjectComWrappersCallback, allows ref struct
    {
        if (value is null)
        {
            return null;
        }

        // Unwrap CCWs we recognize (same as with opaque objects), except for implementations of Windows
        // Runtime classes, which callers expect to receive as the projected type they implement.
        if (WindowsRuntimeMarshal.TryGetManagedObject(value, out object? managedObject) &&
            !WindowsRuntimeImplementationMarshal.IsImplementationObject(managedObject))
        {
            return managedObject;
        }

        // Marshal the value with the supplied callback for unsealed types (or interfaces)
        return WindowsRuntimeComWrappers.Default.GetOrCreateObjectForComInstanceUnsafe(
            externalComObject: (nint)value,
            objectComWrappersCallback: null,
            unsealedObjectComWrappersCallback: WindowsRuntimeUnsealedObjectComWrappersCallback.GetInstance<TCallback>());
    }

    /// <summary>
    /// Converts a native unsealed runtime class to its projected type, creating a separate wrapper if the cached object has an incompatible type.
    /// </summary>
    /// <typeparam name="T">The projected runtime class type.</typeparam>
    /// <typeparam name="TCallback">The callback that creates a wrapper of type <typeparamref name="T"/>.</typeparam>
    /// <param name="value">The native default interface pointer to convert to managed.</param>
    /// <returns>A compatible cached object or a new typed wrapper, or <see langword="null"/> for a null pointer.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T? ConvertToManaged<T, TCallback>(void* value)
        where T : WindowsRuntimeObject
        where TCallback : IWindowsRuntimeUnsealedObjectComWrappersCallback, allows ref struct
    {
        object? result = ConvertToManaged<TCallback>(value);

        return result is null or T
            ? (T?)result
            : (T?)WindowsRuntimeComWrappers.Default.GetOrCreateObjectForComInstanceUnsafe(
                externalComObject: (nint)value,
                objectComWrappersCallback: null,
                unsealedObjectComWrappersCallback: WindowsRuntimeUnsealedObjectComWrappersCallback.GetInstance<TCallback>(),
                uniqueInstance: true);
    }
}
