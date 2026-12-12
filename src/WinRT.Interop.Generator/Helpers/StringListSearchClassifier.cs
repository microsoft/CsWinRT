// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using AsmResolver;
using AsmResolver.DotNet.Signatures;
using WindowsRuntime.InteropGenerator.Discovery;
using WindowsRuntime.InteropGenerator.References;

namespace WindowsRuntime.InteropGenerator.Helpers;

/// <summary>
/// Identifies receivers whose interface methods use the standard <see cref="System.Collections.Generic.List{T}"/> implementations required by the optimized <c>IndexOf</c> implementations.
/// </summary>
/// <param name="references">The invocation's framework references.</param>
/// <param name="dispatchIndex">The metadata interface resolver.</param>
internal sealed class StringListSearchClassifier(InteropReferences references, MethodDispatchIndex dispatchIndex)
{
    /// <summary>The <see cref="System.Collections.Generic.IList{T}"/> interface constructed with <see cref="string"/>.</summary>
    private readonly GenericInstanceTypeSignature _listInterface = references.IList1.MakeGenericReferenceType([references.String]);

    /// <summary>The <see cref="System.Collections.Generic.IReadOnlyList{T}"/> interface constructed with <see cref="string"/>.</summary>
    private readonly GenericInstanceTypeSignature _readOnlyListInterface = references.IReadOnlyList1.MakeGenericReferenceType([references.String]);

    /// <summary>The <see cref="System.Collections.Generic.IReadOnlyCollection{T}"/> interface constructed with <see cref="string"/>.</summary>
    private readonly GenericInstanceTypeSignature _readOnlyCollectionInterface = references.IReadOnlyCollection1.MakeGenericReferenceType([references.String]);

    /// <summary>The <see cref="System.Collections.Generic.List{T}"/> implementation constructed with <see cref="string"/>.</summary>
    private readonly GenericInstanceTypeSignature _list = references.List1.MakeGenericReferenceType([references.String]);

    /// <summary>
    /// Determines whether the receiver uses the standard <c>List&lt;string&gt;.IndexOf</c> implementation and is eligible for the optimized <c>IVector&lt;string&gt;.IndexOf</c> implementation.
    /// </summary>
    /// <param name="receiver">The concrete receiver type.</param>
    /// <returns>Whether <c>IList&lt;string&gt;.IndexOf</c> maps to <c>List&lt;string&gt;.IndexOf</c>.</returns>
    public bool CanUseOptimizedListSearch(TypeSignature receiver)
    {
        return UsesStandardListImplementation(receiver, _listInterface, "IndexOf"u8);
    }

    /// <summary>
    /// Determines whether the receiver uses the standard <c>List&lt;string&gt;</c> count and indexer implementations and is eligible for the optimized <c>IVectorView&lt;string&gt;.IndexOf</c> implementation.
    /// </summary>
    /// <param name="receiver">The concrete receiver type.</param>
    /// <returns>Whether <c>IReadOnlyCollection&lt;string&gt;.Count</c> and the <c>IReadOnlyList&lt;string&gt;</c> indexer both map to their <c>List&lt;string&gt;</c> implementations.</returns>
    public bool CanUseOptimizedReadOnlyListSearch(TypeSignature receiver)
    {
        return UsesStandardListImplementation(receiver, _readOnlyListInterface, "get_Item"u8) &&
               UsesStandardListImplementation(receiver, _readOnlyCollectionInterface, "get_Count"u8);
    }

    /// <summary>Checks that a final interface slot is implemented by the standard constructed list.</summary>
    /// <param name="receiver">The concrete receiver type.</param>
    /// <param name="interfaceType">The interface declaring the slot.</param>
    /// <param name="methodName">The slot's method name.</param>
    /// <returns>Whether the slot maps to the standard list implementation.</returns>
    private bool UsesStandardListImplementation(TypeSignature receiver, GenericInstanceTypeSignature interfaceType, Utf8String methodName)
    {
        return dispatchIndex.GetFinalInterfaceImplementation(receiver, interfaceType, methodName) is { } implementation &&
               implementation.Method.Name == methodName &&
               references.SignatureComparer.Equals(implementation.Owner, _list);
    }
}
