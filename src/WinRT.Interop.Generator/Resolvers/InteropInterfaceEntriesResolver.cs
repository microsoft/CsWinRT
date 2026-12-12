// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Code.Cil;
using AsmResolver.DotNet.Signatures;
using WindowsRuntime.InteropGenerator.Generation;
using WindowsRuntime.InteropGenerator.Models;
using WindowsRuntime.InteropGenerator.References;
using static AsmResolver.PE.DotNet.Cil.CilOpCodes;

namespace WindowsRuntime.InteropGenerator.Resolvers;

/// <summary>
/// A resolver for CCW interface entries for some managed type to be exposed to native code.
/// </summary>
internal static class InteropInterfaceEntriesResolver
{
    /// <summary>
    /// The number of default, always present COM interface entries (returned by <see cref="EnumerateNativeInterfaceEntries"/>).
    /// </summary>
    public const int NumberOfNativeComInterfaceEntries = 6;

    /// <summary>
    /// Creates an <see cref="InteropInterfaceEntryInfo"/> instance with a provided set of methods.
    /// </summary>
    /// <param name="get_IID">The <see cref="IMethodDefOrRef"/> value to get the interface IID.</param>
    /// <param name="get_Vtable">The <see cref="IMethodDefOrRef"/> value to get the interface vtable.</param>
    /// <returns>The resulting <see cref="InteropInterfaceEntryInfo"/> instance.</returns>
    public static InteropInterfaceEntryInfo Create(IMethodDefOrRef get_IID, IMethodDefOrRef get_Vtable)
    {
        return new WindowsRuntimeInterfaceEntryInfo(get_IID, get_Vtable);
    }

    /// <summary>
    /// Enumerates the <c>IReferenceArray&lt;Object&gt;</c> and <c>IPropertyValue</c> entries for a covariant SZ array type
    /// handled as a user-defined type (needed to support native array unboxing), if applicable.
    /// </summary>
    /// <param name="type">The type to analyze.</param>
    /// <param name="interopReferences">The <see cref="InteropReferences"/> instance to use.</param>
    /// <remarks>
    /// If <paramref name="type"/> is not a covariant SZ array type, this method will just return an empty set.
    /// </remarks>
    public static IEnumerable<InteropInterfaceEntryInfo> EnumerateCovariantSzArrayInterfaceEntries(
        TypeSignature type,
        InteropReferences interopReferences)
    {
        if (type is not SzArrayTypeSignature arrayType || !arrayType.IsCovariantSzArrayType(interopReferences))
        {
            yield break;
        }

        (IMethodDefOrRef arrayIid, IMethodDefOrRef arrayVtable) = InteropImplTypeResolver.GetInspectableArrayTypeImpl(interopReferences);

        yield return Create(arrayIid, arrayVtable);

        (IMethodDefOrRef propertyValueIid, IMethodDefOrRef propertyValueVtable) = InteropImplTypeResolver.GetSzArrayTypeImpl(arrayType, interopReferences);

        yield return Create(propertyValueIid, propertyValueVtable);
    }

    /// <summary>
    /// Enumerates the default <c>ICustomPropertyProvider</c> entry, unless disabled or explicitly implemented.
    /// </summary>
    /// <param name="vtableTypes">The explicitly implemented interfaces, or <see langword="null"/> for types that cannot implement a custom provider.</param>
    /// <param name="interopDefinitions">The <see cref="InteropDefinitions"/> instance to use.</param>
    /// <param name="interopReferences">The <see cref="InteropReferences"/> instance to use.</param>
    public static IEnumerable<InteropInterfaceEntryInfo> EnumerateDefaultCustomPropertyProviderInterfaceEntries(
        TypeSignatureEquatableSet? vtableTypes,
        InteropDefinitions interopDefinitions,
        InteropReferences interopReferences)
    {
        if (!interopDefinitions.EnableDefaultCustomPropertyProviderSupport)
        {
            yield break;
        }

        // Match the IID so inherited and custom COM implementations of 'ICustomPropertyProvider' take precedence
        if (vtableTypes is not null)
        {
            foreach (TypeSignature interfaceType in vtableTypes)
            {
                if (interfaceType.Resolve(interopReferences.RuntimeContext).TryGetGuidAttribute(interopReferences, out Guid iid) &&
                    iid == WellKnownInterfaceIIDs.IID_ICustomPropertyProvider)
                {
                    yield break;
                }
            }
        }

        yield return Create(
            interopReferences.ICustomPropertyProviderImplget_IID,
            interopReferences.ICustomPropertyProviderImplget_Vtable);
    }

    /// <summary>
    /// Enumerates all <see cref="InteropInterfaceEntryInfo"/> values from a given source set of vtable types.
    /// </summary>
    /// <param name="vtableTypes">The vtable types to use as source.</param>
    /// <param name="interopDefinitions">The <see cref="InteropDefinitions"/> instance to use.</param>
    /// <param name="interopReferences">The <see cref="InteropReferences"/> instance to use.</param>
    /// <param name="emitState">The emit state for this invocation.</param>
    /// <param name="useWindowsUIXamlProjections">Whether to use <c>Windows.UI.Xaml</c> projections.</param>
    /// <param name="orderedVtableTypes">The prepared interface order for user-defined types, if available.</param>
    /// <param name="searchKind">The <c>IVector&lt;string&gt;</c> vtable implementation to use for the concrete receiver.</param>
    /// <param name="readOnlySearchKind">The <c>IVectorView&lt;string&gt;</c> vtable implementation to use for the concrete receiver.</param>
    public static IEnumerable<InteropInterfaceEntryInfo> EnumerateMetadataInterfaceEntries(
        TypeSignatureEquatableSet vtableTypes,
        InteropDefinitions interopDefinitions,
        InteropReferences interopReferences,
        InteropGeneratorEmitState emitState,
        bool useWindowsUIXamlProjections,
        IReadOnlyList<TypeSignature>? orderedVtableTypes = null,
        StringListSearchKind searchKind = StringListSearchKind.General,
        StringListSearchKind readOnlySearchKind = StringListSearchKind.General)
    {
        // Equivalent sets can have different insertion orders after parallel discovery
        foreach (TypeSignature typeSignature in orderedVtableTypes ?? vtableTypes.OrderByFullyQualifiedTypeName(interopReferences.RuntimeContext))
        {
            // Handle generic types first, and then custom-mapped and manually projected types.
            // These require special handling, because their ABI types are in different locations.
            if (typeSignature is GenericInstanceTypeSignature genericTypeSignature)
            {
                (IMethodDefOrRef get_IIDMethod, IMethodDefOrRef get_VtableMethod) = InteropImplTypeResolver.GetGenericInstanceTypeImpl(
                    type: genericTypeSignature,
                    interopDefinitions: interopDefinitions,
                    emitState: emitState);

                // A receiver can customize 'IList<string>.IndexOf' independently of its 'IReadOnlyList<string>' count and indexer.
                // Select the vtable implementation for this interface only.
                if ((searchKind != StringListSearchKind.General || readOnlySearchKind != StringListSearchKind.General) &&
                    genericTypeSignature.TypeArguments[0].IsTypeOfString())
                {
                    StringListSearchKind interfaceSearchKind =
                        interopReferences.SignatureComparer.Equals(genericTypeSignature.GenericType, interopReferences.IList1) ? searchKind :
                        interopReferences.SignatureComparer.Equals(genericTypeSignature.GenericType, interopReferences.IReadOnlyList1) ? readOnlySearchKind :
                        StringListSearchKind.General;

                    if (interfaceSearchKind != StringListSearchKind.General)
                    {
                        get_VtableMethod = emitState.LookupTypeDefinition(genericTypeSignature, interfaceSearchKind.GetImplementationName()).GetMethod("get_Vtable"u8);
                    }
                }

                yield return new WindowsRuntimeInterfaceEntryInfo(get_IIDMethod, get_VtableMethod);

                continue;
            }

            // If the interface type is custom-mapped or manually projected, it means its interop code lives in
            // the 'WinRT.Runtime.dll' assembly. So we have to special-case this scenario for all of those types.
            if (typeSignature.IsCustomMappedWindowsRuntimeInterfaceType(interopReferences) ||
                typeSignature.IsManuallyProjectedWindowsRuntimeInterfaceType(interopReferences))
            {
                // If the user explicitly implemented 'IStringable', we skip it here. We want to always emit it
                // at the end of the list of entries, to have consistent ordering with the built-in interfaces.
                if (interopReferences.SignatureComparer.Equals(typeSignature, interopReferences.IStringable))
                {
                    continue;
                }

                // For all other cases, we just emit the entry in the same order we found it, same as above
                (IMethodDefOrRef get_IIDMethod, IMethodDefOrRef get_VtableMethod) = InteropImplTypeResolver.GetCustomMappedOrManuallyProjectedTypeImpl(
                    type: typeSignature,
                    interopReferences: interopReferences,
                    useWindowsUIXamlProjections: useWindowsUIXamlProjections);

                yield return new WindowsRuntimeInterfaceEntryInfo(get_IIDMethod, get_VtableMethod);

                continue;
            }

            // We always need to resolve the user-defined types in all cases below, so just do it once first
            TypeDefinition interfaceType = typeSignature.Resolve(interopReferences.RuntimeContext);

            // If the type represents an '[exclusiveto]' interface for an authored type from a Windows Runtime component
            // written in C#, we resolve the implementation from the generated 'WinRT.Component.dll' assembly. We check
            // this before the general projected type check, because these interfaces also have '[WindowsRuntimeMetadata]'
            // but their implementations live in 'WinRT.Component.dll', not in projections.
            if (interopDefinitions.WindowsRuntimeComponentModule is not null &&
                ReferenceEquals(interfaceType.DeclaringModule, interopDefinitions.WindowsRuntimeComponentModule) &&
                !interfaceType.IsPublic)
            {
                (IMethodDefOrRef get_IIDMethod, IMethodDefOrRef get_VtableMethod) = InteropImplTypeResolver.GetComponentTypeImpl(
                    type: interfaceType,
                    interopDefinitions: interopDefinitions);

                yield return new WindowsRuntimeInterfaceEntryInfo(get_IIDMethod, get_VtableMethod);

                continue;
            }

            // Handle the common case for all normally projected, non-generic Windows Runtime interface types. For those, all the
            // interop code will just live in the 'WinRT.Projection.dll' assembly, with all projected types for the application domain.
            // The interface is recognized either by its '[WindowsRuntimeMetadata]' attribute (implementation projections) or by being
            // defined in a reference projection assembly (reference projections don't carry that per-type attribute).
            if (interfaceType.IsProjectedWindowsRuntimeType || interfaceType.IsReferenceProjectionWindowsRuntimeType)
            {
                (IMethodDefOrRef get_IIDMethod, IMethodDefOrRef get_VtableMethod) = InteropImplTypeResolver.GetProjectedTypeImpl(
                    type: interfaceType,
                    interopReferences: interopReferences);

                yield return new WindowsRuntimeInterfaceEntryInfo(get_IIDMethod, get_VtableMethod);

                continue;
            }

            // For public (non-exclusive) interfaces from authored component assemblies, the type resolves
            // from the authored assembly but the Impl and IID live in 'WinRT.Component.dll'.
            if (interopDefinitions.WindowsRuntimeComponentModule is not null &&
                interfaceType.IsInterface && interfaceType.IsComponentWindowsRuntimeType(interopDefinitions.WindowsRuntimeComponentModule))
            {
                (IMethodDefOrRef get_IIDMethod, IMethodDefOrRef get_VtableMethod) = InteropImplTypeResolver.GetComponentPublicInterfaceTypeImpl(
                    type: interfaceType,
                    interopDefinitions: interopDefinitions);

                yield return new WindowsRuntimeInterfaceEntryInfo(get_IIDMethod, get_VtableMethod);

                continue;
            }

            // For '[GeneratedComInterface]', we need to retrieve and use the generated vtable from the COM generators
            if (interfaceType.IsGeneratedComInterfaceType)
            {
                // Ignore interfaces we can't retrieve information for (this should never happen, interfaces are filtered during discovery)
                if (!interfaceType.TryGetInterfaceInformationType(interopReferences, out TypeSignature? interfaceInformationType))
                {
                    continue;
                }

                // Get the IID of the interface (same as above, this is pre-validated)
                if (!interfaceType.TryGetGuidAttribute(interopReferences, out Guid interfaceId))
                {
                    continue;
                }

                // If we find the special 'IMarshal' interface, ignore it here. We want to use this
                // later to replace our built-in 'IMarshal' implementation in its own vtable slot.
                if (interfaceId == WellKnownInterfaceIIDs.IID_IMarshal)
                {
                    continue;
                }

                yield return new ComInterfaceEntryInfo(interfaceInformationType);

                continue;
            }
        }
    }

    /// <summary>
    /// Enumerates all <see cref="InteropInterfaceEntryInfo"/> values for a given component type, if applicable.
    /// </summary>
    /// <param name="componentType">The component type to analyze.</param>
    /// <param name="interopDefinitions">The <see cref="InteropDefinitions"/> instance to use.</param>
    /// <param name="interopReferences">The <see cref="InteropReferences"/> instance to use.</param>
    /// <remarks>
    /// This method doesn't enumerate a set of interfaces, because it's responsible for producing Windows Runtime interfaces
    /// for a value type from a component written in C# (as such, there's no managed interface type to use). If the type is
    /// not a value type from a component, this method will just return an empty set. The logic is here for consistency.
    /// </remarks>
    public static IEnumerable<InteropInterfaceEntryInfo> EnumerateComponentInterfaceEntries(
        TypeSignature componentType,
        InteropDefinitions interopDefinitions,
        InteropReferences interopReferences)
    {
        // For exported value types from component assemblies, add 'IReference<T>' and 'IPropertyValue' entries.
        // These are needed so the struct can be boxed as 'IReference<T>' when used as a generic type argument.
        TypeDefinition userDefinedTypeDefinition = componentType.Resolve(interopReferences.RuntimeContext);

        // We're only looking for value types (classes are already handled just like any other user-defined type)
        if (!userDefinedTypeDefinition.IsValueType)
        {
            yield break;
        }

        // Filter down to just authored types from components written in C#
        if (!userDefinedTypeDefinition.IsComponentWindowsRuntimeType(interopDefinitions.WindowsRuntimeComponentModule) ||
            interopDefinitions.WindowsRuntimeComponentModule is not { } componentModule)
        {
            yield break;
        }

        // Special case: we want to exclude enum types, and only look at user-defined structs. The reason why we are handling
        // struct types here is that they might be implementing 'ICustomPropertyProvider', which is the only special Windows
        // Runtime interface that's allowed in authored struct types. For enum types, the set of implemented interfaces is
        // fixed, so the full CCW implementation is just statically generated as part of 'WinRT.Component.dll', meaning it
        // doesn't require any supporting dynamic code produced by this generator.
        if (userDefinedTypeDefinition.IsEnum)
        {
            yield break;
        }

        // Look up the 'ReferenceImpl' type in the component module by exact name
        string referenceImplName = $"{userDefinedTypeDefinition.Name}ReferenceImpl";
        string abiNamespace = $"ABI.{userDefinedTypeDefinition.Namespace}";

        // Retrieve the 'ReferenceImpl' type from the component module via the optimized mapping
        if (!componentModule.GetTopLevelTypesLookup().TryGetValue(
            key: (abiNamespace, referenceImplName),
            value: out TypeDefinition? referenceImplType))
        {
            yield break;
        }

        // Get the 'IReference<T>' IID from the component module's 'ABI.InterfaceIIDs'
        string referenceIidName = $"{userDefinedTypeDefinition.FullName}Reference";
        MethodDefinition referenceIidMethod = componentModule
            .GetType("ABI"u8, "InterfaceIIDs"u8)
            .GetMethod($"get_IID_{referenceIidName.Replace('.', '_')}");

        // Get the vtable from the 'ReferenceImpl' type
        MethodDefinition referenceVtableMethod = referenceImplType.GetMethod("get_Vtable"u8);

        // Add the 'IReferenceValue' entry
        yield return new WindowsRuntimeInterfaceEntryInfo(referenceIidMethod, referenceVtableMethod);

        // Add the 'IPropertyValue' entry
        yield return new WindowsRuntimeInterfaceEntryInfo(
            interopReferences.WellKnownInterfaceIIDsget_IID_IPropertyValue,
            interopReferences.IPropertyValueImplget_OtherTypeVtable);
    }

    /// <summary>
    /// Enumerates all <see cref="InteropInterfaceEntryInfo"/> values for native interfaces.
    /// </summary>
    /// <param name="vtableTypes">The vtable types to use as source.</param>
    /// <param name="interopReferences">The <see cref="InteropReferences"/> instance to use.</param>
    public static IEnumerable<InteropInterfaceEntryInfo> EnumerateNativeInterfaceEntries(
        TypeSignatureEquatableSet vtableTypes,
        InteropReferences interopReferences)
    {
        // Only include the built-in 'IStringable' implementation (which just calls 'object.ToString()') if the user didn't explicitly implement the
        // projected 'IStringable' interface. If that's the case (since we can only have one of the two), we give precedence to the explicit one.
        if (!TryGetUserDefinedIStringableInterfaceImplementation(
            vtableTypes: vtableTypes,
            interopReferences: interopReferences,
            interfaceEntryInfo: out InteropInterfaceEntryInfo? stringableInterfaceEntryInfo))
        {
            stringableInterfaceEntryInfo = new WindowsRuntimeInterfaceEntryInfo(interopReferences.WellKnownInterfaceIIDsget_IID_IStringable, interopReferences.IStringableImplget_Vtable);
        }

        // Get the entry info for 'IMarshal', either user-provided or the built-in one
        if (!TryGetUserDefinedIMarshalInterfaceImplementation(
            vtableTypes: vtableTypes,
            interopReferences: interopReferences,
            interfaceEntryInfo: out InteropInterfaceEntryInfo? marshalInterfaceEntryInfo))
        {
            marshalInterfaceEntryInfo = new WindowsRuntimeInterfaceEntryInfo(interopReferences.WellKnownInterfaceIIDsget_IID_IMarshal, interopReferences.IMarshalImplget_Vtable);
        }

        // Prepare the set of all built-in native interface implementations. These always follow the vtable slots for
        // user-defined interfaces implemented by exposed types. 'IUnknown' in particular must always be the last one.
        yield return stringableInterfaceEntryInfo;
        yield return new WindowsRuntimeInterfaceEntryInfo(interopReferences.WellKnownInterfaceIIDsget_IID_IWeakReferenceSource, interopReferences.IWeakReferenceSourceImplget_Vtable);
        yield return marshalInterfaceEntryInfo;
        yield return new WindowsRuntimeInterfaceEntryInfo(interopReferences.WellKnownInterfaceIIDsget_IID_IAgileObject, interopReferences.IAgileObjectImplget_Vtable);
        yield return new WindowsRuntimeInterfaceEntryInfo(interopReferences.WellKnownInterfaceIIDsget_IID_IInspectable, interopReferences.IInspectableImplget_Vtable);
        yield return new WindowsRuntimeInterfaceEntryInfo(interopReferences.WellKnownInterfaceIIDsget_IID_IUnknown, interopReferences.IUnknownImplget_Vtable);
    }

    /// <summary>
    /// Tries to get the <see cref="InteropInterfaceEntryInfo"/> value for a user-defined <c>IStringable</c> interface.
    /// </summary>
    /// <param name="vtableTypes">The vtable types to use as source.</param>
    /// <param name="interopReferences">The <see cref="InteropReferences"/> instance to use.</param>
    /// <param name="interfaceEntryInfo">The resulting <see cref="InteropInterfaceEntryInfo"/> value for <c>IStringable</c>, if found.</param>
    /// <returns>Whether <paramref name="interfaceEntryInfo"/> was found.</returns>
    public static bool TryGetUserDefinedIStringableInterfaceImplementation(
        TypeSignatureEquatableSet vtableTypes,
        InteropReferences interopReferences,
        [NotNullWhen(true)] out InteropInterfaceEntryInfo? interfaceEntryInfo)
    {
        TypeSignature typeSignature = interopReferences.IStringable.ToReferenceTypeSignature();

        if (vtableTypes.Contains(typeSignature))
        {
            // Get the implementation for the manually-projected 'IStringable' interface. Note that
            // we're always specifying 'Microsoft.UI.Xaml' projections to be used, but this doesn't
            // matter here since 'IStringable' is not a XAML interface. We're hardcoding this here
            // to simplify callsites, and allow them to not have to pass this parameter through.
            (IMethodDefOrRef get_IIDMethod, IMethodDefOrRef get_VtableMethod) = InteropImplTypeResolver.GetCustomMappedOrManuallyProjectedTypeImpl(
                type: typeSignature,
                interopReferences: interopReferences,
                useWindowsUIXamlProjections: false);

            interfaceEntryInfo = new WindowsRuntimeInterfaceEntryInfo(get_IIDMethod, get_VtableMethod);

            return true;
        }

        interfaceEntryInfo = null;

        return false;
    }

    /// <summary>
    /// Tries to get the <see cref="InteropInterfaceEntryInfo"/> value for a user-defined <c>IMarshal</c> interface.
    /// </summary>
    /// <param name="vtableTypes">The vtable types to use as source.</param>
    /// <param name="interopReferences">The <see cref="InteropReferences"/> instance to use.</param>
    /// <param name="interfaceEntryInfo">The resulting <see cref="InteropInterfaceEntryInfo"/> value for <c>IMarshal</c>, if found.</param>
    /// <returns>Whether <paramref name="interfaceEntryInfo"/> was found.</returns>
    private static bool TryGetUserDefinedIMarshalInterfaceImplementation(
        TypeSignatureEquatableSet vtableTypes,
        InteropReferences interopReferences,
        [NotNullWhen(true)] out InteropInterfaceEntryInfo? interfaceEntryInfo)
    {
        foreach (TypeSignature typeSignature in vtableTypes)
        {
            // Ignore generic interfaces ('IMarshal' isn't generic)
            if (typeSignature is GenericInstanceTypeSignature)
            {
                continue;
            }

            // Ignore all custom-mapped and special interfaces as well
            if (typeSignature.IsCustomMappedWindowsRuntimeInterfaceType(interopReferences) ||
                typeSignature.IsManuallyProjectedWindowsRuntimeInterfaceType(interopReferences))
            {
                continue;
            }

            // Resolve the user-defined interface type (same as above)
            TypeDefinition interfaceType = typeSignature.Resolve(interopReferences.RuntimeContext);

            // We only care about '[GeneratedComInterface]' types
            if (!interfaceType.IsGeneratedComInterfaceType)
            {
                continue;
            }

            // Get the IID of the interface (same as above)
            if (!interfaceType.TryGetGuidAttribute(interopReferences, out Guid interfaceId))
            {
                continue;
            }

            // Make sure that this is the 'IMarshal' implementation (we might not find one at all)
            if (interfaceId != WellKnownInterfaceIIDs.IID_IMarshal)
            {
                continue;
            }

            // Only get the information type now that we know we do need it
            if (!interfaceType.TryGetInterfaceInformationType(interopReferences, out TypeSignature? interfaceInformationType))
            {
                continue;
            }

            interfaceEntryInfo = new ComInterfaceEntryInfo(interfaceInformationType);

            return true;
        }

        interfaceEntryInfo = null;

        return false;
    }

    /// <summary>
    /// An <see cref="InteropInterfaceEntryInfo"/> type for Windows Runtime types.
    /// </summary>
    /// <param name="get_IID">The <see cref="IMethodDefOrRef"/> value to get the interface IID.</param>
    /// <param name="get_Vtable">The <see cref="IMethodDefOrRef"/> value to get the interface vtable.</param>
    private sealed class WindowsRuntimeInterfaceEntryInfo(IMethodDefOrRef get_IID, IMethodDefOrRef get_Vtable) : InteropInterfaceEntryInfo
    {
        /// <inheritdoc/>
        public override void LoadIID(CilInstructionCollection instructions, InteropReferences interopReferences)
        {
            _ = instructions.Add(Call, get_IID);
            _ = instructions.Add(Ldobj, interopReferences.Guid);
        }

        /// <inheritdoc/>
        public override void LoadVtable(CilInstructionCollection instructions, InteropReferences interopReferences)
        {
            _ = instructions.Add(Call, get_Vtable);
        }
    }

    /// <summary>
    /// An <see cref="InteropInterfaceEntryInfo"/> type for COM types.
    /// </summary>
    /// <param name="interfaceInformationType">The <c>InterfaceInformation</c> type for the current interface.</param>
    private sealed class ComInterfaceEntryInfo(TypeSignature interfaceInformationType) : InteropInterfaceEntryInfo
    {
        /// <inheritdoc/>
        public override void LoadIID(CilInstructionCollection instructions, InteropReferences interopReferences)
        {
            _ = instructions.Add(Constrained, interfaceInformationType.ToTypeDefOrRef());
            _ = instructions.Add(Call, interopReferences.IIUnknownInterfaceTypeget_Iid);
        }

        /// <inheritdoc/>
        public override void LoadVtable(CilInstructionCollection instructions, InteropReferences interopReferences)
        {
            _ = instructions.Add(Constrained, interfaceInformationType.ToTypeDefOrRef());
            _ = instructions.Add(Call, interopReferences.IIUnknownInterfaceTypeget_ManagedVirtualMethodTable);
        }
    }
}
