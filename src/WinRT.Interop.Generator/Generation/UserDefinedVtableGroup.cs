// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using WindowsRuntime.InteropGenerator.Helpers;
using WindowsRuntime.InteropGenerator.Models;

namespace WindowsRuntime.InteropGenerator.Generation;

/// <summary>
/// A group of user-defined types that share a canonical interface set, <c>IVector&lt;string&gt;</c> and <c>IVectorView&lt;string&gt;</c> vtable implementations, and generated marshaller.
/// </summary>
/// <param name="representative">The first type in canonical type order, which names the shared generated types.</param>
/// <param name="vtableTypes">The representative's canonical interface set.</param>
/// <param name="comparer">The comparer shared by this invocation's type and interface ordering.</param>
/// <param name="searchKind">The shared <c>IVector&lt;string&gt;</c> vtable implementation.</param>
/// <param name="readOnlySearchKind">The shared <c>IVectorView&lt;string&gt;</c> vtable implementation.</param>
internal sealed class UserDefinedVtableGroup(
    TypeSignature representative,
    TypeSignatureEquatableSet vtableTypes,
    TypeDescriptorComparer comparer,
    StringListSearchKind searchKind,
    StringListSearchKind readOnlySearchKind)
{
    /// <summary>
    /// Gets the shared <c>IVector&lt;string&gt;</c> vtable implementation.
    /// </summary>
    public StringListSearchKind SearchKind { get; } = searchKind;

    /// <summary>
    /// Gets the shared <c>IVectorView&lt;string&gt;</c> vtable implementation.
    /// </summary>
    public StringListSearchKind ReadOnlySearchKind { get; } = readOnlySearchKind;

    /// <summary>
    /// Gets the first type in canonical type order with this interface set.
    /// </summary>
    public TypeSignature Representative { get; } = representative;

    /// <summary>
    /// Gets the representative's canonical interface set, which can be reference-distinct from other members' equal sets.
    /// </summary>
    public TypeSignatureEquatableSet VtableTypes { get; } = vtableTypes;

    /// <summary>
    /// Gets the interface order prepared once for this group.
    /// </summary>
    public OrderedVtableTypes OrderedTypes { get; } = new(vtableTypes, comparer);

    /// <summary>
    /// Gets or sets the shared marshaller attribute type, populated during group emission before emitting proxies.
    /// </summary>
    public TypeDefinition? MarshallerAttributeType { get; set; }
}
