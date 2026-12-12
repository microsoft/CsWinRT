// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Linq;
using AsmResolver;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;

namespace WindowsRuntime.InteropGenerator.Discovery;

/// <inheritdoc cref="MethodDispatchIndex"/>
internal sealed partial class MethodDispatchIndex
{
    /// <summary>
    /// Resolves a final class implementation of an instance interface method for one closed receiver without indexing additional dispatch bodies.
    /// </summary>
    /// <param name="receiver">The closed receiver type.</param>
    /// <param name="interfaceType">The constructed interface declaring the slot.</param>
    /// <param name="methodName">The name of the interface method.</param>
    /// <returns>The final class implementation, or <see langword="null"/> for unresolved or overridable mappings.</returns>
    public DefaultBody? GetFinalInterfaceImplementation(
        TypeSignature receiver,
        GenericInstanceTypeSignature interfaceType,
        Utf8String methodName)
    {
        if (!receiver.TryResolve(_runtimeContext, out TypeDefinition? receiverDefinition) ||
            !interfaceType.TryResolve(_runtimeContext, out TypeDefinition? interfaceDefinition) ||
            interfaceDefinition.Methods.FirstOrDefault(method => method.Name == methodName && !method.IsStatic) is not { Signature: { } signature } declaration)
        {
            return null;
        }

        GenericContext receiverContext = new(receiver as GenericInstanceTypeSignature, null);
        HierarchyType[] hierarchy = [.. GetHierarchy(receiverDefinition).Select(entry => new HierarchyType(
            entry.Definition,
            entry.Signature.InstantiateGenericTypes(receiverContext)))];

        DefaultBody? implementation = GetClassInterfaceImplementation(
            new HierarchyType(interfaceDefinition, interfaceType),
            declaration,
            signature.InstantiateGenericTypes(new GenericContext(interfaceType, null)),
            hierarchy);

        return implementation?.Method.IsFinal is true ? implementation : null;
    }
}
