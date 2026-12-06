// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Runtime.CompilerServices;

namespace WindowsRuntime.InteropServices;

/// <summary>
/// Stores the name, type, and statically compiled getter shared by cached, read-only CLR property descriptors.
/// </summary>
/// <remarks>
/// The concrete subclass is emitted into <c>WinRT.Interop.dll</c>, where it can implement the projected
/// XAML <c>ICustomProperty</c> interfaces without making the runtime depend on XAML projection assemblies.
/// </remarks>
[WindowsRuntimeImplementationOnlyMember]
public abstract unsafe class WindowsRuntimeCustomProperty
{
    /// <summary>
    /// The managed function pointer used to read the property without capturing its owner.
    /// </summary>
    private readonly delegate*<object, object?> _getter;

    /// <summary>
    /// Creates a descriptor independent of any particular owner instance.
    /// </summary>
    /// <param name="name">The CLR property name.</param>
    /// <param name="type">The CLR property type.</param>
    /// <param name="getter">The statically compiled getter.</param>
    protected WindowsRuntimeCustomProperty(string name, Type type, delegate*<object, object?> getter)
    {
        Name = name;
        Type = type;
        _getter = getter;
    }

    /// <summary>
    /// Creates an instance of the descriptor subclass emitted into <c>WinRT.Interop.dll</c>.
    /// </summary>
    /// <param name="name">The CLR property name.</param>
    /// <param name="type">The CLR property type.</param>
    /// <param name="getter">The statically compiled getter.</param>
    /// <returns>A new descriptor that does not retain a property owner and can be cached across owner instances.</returns>
    internal static WindowsRuntimeCustomProperty Create(string name, Type type, delegate*<object, object?> getter)
    {
        [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
        [return: UnsafeAccessorType("ABI.WindowsRuntime.InteropServices.<#CsWinRT>WindowsRuntimeCustomProperty, WinRT.Interop")]
        static extern object Constructor(string name, Type type, delegate*<object, object?> getter);

        return Unsafe.As<WindowsRuntimeCustomProperty>(Constructor(name, type, getter));
    }

    /// <summary>
    /// Gets the CLR property name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the CLR property type.
    /// </summary>
    public Type Type { get; }

    /// <summary>
    /// Gets whether the property can be read.
    /// </summary>
    public bool CanRead => true;

    /// <summary>
    /// Gets whether the property can be written.
    /// </summary>
    public bool CanWrite => false;

    /// <summary>
    /// Invokes the statically compiled getter on the supplied property owner.
    /// </summary>
    /// <param name="target">The property owner.</param>
    /// <returns>The property value.</returns>
    public object? GetValue(object target)
    {
        return _getter(target);
    }

    /// <summary>
    /// Rejects writes to the read-only property.
    /// </summary>
    /// <param name="target">The property owner.</param>
    /// <param name="value">The value requested by the caller.</param>
    /// <exception cref="NotSupportedException">The property is read-only.</exception>
    public void SetValue(object target, object? value)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Rejects indexed reads of the non-indexed property.
    /// </summary>
    /// <param name="target">The property owner.</param>
    /// <param name="index">The index requested by the caller.</param>
    /// <returns>This method always throws.</returns>
    /// <exception cref="NotSupportedException">The property is not indexed.</exception>
    public object? GetIndexedValue(object target, object index)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Rejects indexed writes to the read-only, non-indexed property.
    /// </summary>
    /// <param name="target">The property owner.</param>
    /// <param name="value">The value requested by the caller.</param>
    /// <param name="index">The index requested by the caller.</param>
    /// <exception cref="NotSupportedException">The property is read-only and not indexed.</exception>
    public void SetIndexedValue(object target, object? value, object index)
    {
        throw new NotSupportedException();
    }
}
