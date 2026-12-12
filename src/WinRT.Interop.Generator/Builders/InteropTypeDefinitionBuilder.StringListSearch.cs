// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Runtime.InteropServices;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using WindowsRuntime.InteropGenerator.Factories;
using WindowsRuntime.InteropGenerator.Generation;
using WindowsRuntime.InteropGenerator.Models;
using WindowsRuntime.InteropGenerator.References;

namespace WindowsRuntime.InteropGenerator.Builders;

/// <inheritdoc cref="InteropTypeDefinitionBuilder"/>
internal partial class InteropTypeDefinitionBuilder
{
    /// <summary>
    /// Creates vtable implementations with optimized string-array or list <c>IndexOf</c> methods, reusing all other callbacks from the general implementation.
    /// </summary>
    /// <param name="listType">The constructed <see cref="System.Collections.Generic.IList{T}"/> or <see cref="System.Collections.Generic.IReadOnlyList{T}"/> interface with <see cref="string"/> elements.</param>
    /// <param name="vftblType">The interface's vtable type.</param>
    /// <param name="interopDefinitions">The shared generated definitions.</param>
    /// <param name="interopReferences">The invocation's framework references.</param>
    /// <param name="emitState">The emit state for this invocation.</param>
    /// <param name="module">The output module.</param>
    /// <param name="vtableMethods">The general implementation's callbacks. The <c>IndexOf</c> entry is replaced for each optimized vtable.</param>
    /// <param name="indexOfSlot">The zero-based index of <c>IndexOf</c> in <paramref name="vtableMethods"/>, which does not include the <c>IInspectable</c> methods.</param>
    /// <param name="generateOptimizedArraySearchVtable">Whether to emit the vtable implementation with optimized string-array search.</param>
    /// <param name="generateOptimizedListSearchVtable">Whether to emit the vtable implementation with optimized <c>List&lt;string&gt;</c> search.</param>
    private static void StringListSearchImplTypes(
        GenericInstanceTypeSignature listType,
        TypeDefinition vftblType,
        InteropDefinitions interopDefinitions,
        InteropReferences interopReferences,
        InteropGeneratorEmitState emitState,
        ModuleDefinition module,
        Span<MethodDefinition> vtableMethods,
        int indexOfSlot,
        bool generateOptimizedArraySearchVtable,
        bool generateOptimizedListSearchVtable)
    {
        ReadOnlySpan<StringListSearchKind> searchKinds = [StringListSearchKind.OptimizedArray, StringListSearchKind.OptimizedList];

        foreach (StringListSearchKind searchKind in searchKinds)
        {
            if ((searchKind == StringListSearchKind.OptimizedArray && !generateOptimizedArraySearchVtable) ||
                (searchKind == StringListSearchKind.OptimizedList && !generateOptimizedListSearchVtable))
            {
                continue;
            }

            TypeSignature receiverType = searchKind == StringListSearchKind.OptimizedArray
                ? interopReferences.String.MakeSzArrayType()
                : interopReferences.List1.MakeGenericReferenceType([interopReferences.String]);
            MemberReference indexOfAdapter = searchKind == StringListSearchKind.OptimizedArray
                ? interopReferences.IListAdapterOfStringArrayIndexOf
                : interopReferences.IListAdapterOfStringListIndexOf;
            string implementationName = searchKind.GetImplementationName();

            // Replace only 'IndexOf'; the other slots keep the general implementation's callbacks
            vtableMethods[indexOfSlot] = InteropMethodDefinitionFactory.IReadOnlyList1Impl.IndexOf(
                readOnlyListType: listType,
                indexOfMethod: indexOfAdapter,
                interopReferences: interopReferences,
                emitState: emitState,
                receiverType: receiverType);

            Impl(
                interfaceType: ComInterfaceType.InterfaceIsIInspectable,
                ns: InteropUtf8NameFactory.TypeNamespace(listType, interopReferences.RuntimeContext),
                name: InteropUtf8NameFactory.TypeName(listType, interopDefinitions, implementationName),
                vftblType: vftblType,
                interopDefinitions: interopDefinitions,
                interopReferences: interopReferences,
                module: module,
                implType: out TypeDefinition optimizedImpl,
                vtableMethods: vtableMethods);

            emitState.TrackTypeDefinition(optimizedImpl, listType, implementationName);
        }
    }
}
