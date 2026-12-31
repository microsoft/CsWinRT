// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using AsmResolver.PE.DotNet.Cil;
using AsmResolver.PE.DotNet.Metadata.Tables;
using WindowsRuntime.InteropGenerator.Errors;
using WindowsRuntime.InteropGenerator.Factories;
using WindowsRuntime.InteropGenerator.Generation;
using WindowsRuntime.InteropGenerator.Helpers;
using WindowsRuntime.InteropGenerator.Models;
using WindowsRuntime.InteropGenerator.References;
using WindowsRuntime.InteropGenerator.Resolvers;
using static AsmResolver.PE.DotNet.Cil.CilOpCodes;

namespace WindowsRuntime.InteropGenerator.Builders;

/// <inheritdoc cref="InteropTypeDefinitionBuilder"/>
internal partial class InteropTypeDefinitionBuilder
{
    /// <summary>
    /// Helpers for user-defined types (exposed as CCWs).
    /// </summary>
    public static class UserDefinedType
    {
        /// <summary>
        /// The thread-local list to build COM interface entries.
        /// </summary>
        [ThreadStatic]
        private static List<InteropInterfaceEntryInfo>? entriesList;

        /// <summary>
        /// Creates a new type definition for the implementation of the COM interface entries for a user-defined type.
        /// </summary>
        /// <param name="userDefinedType">The <see cref="TypeSignature"/> for the user-defined type.</param>
        /// <param name="vtableTypes">The vtable types implemented by <paramref name="userDefinedType"/>.</param>
        /// <param name="interopDefinitions">The <see cref="InteropDefinitions"/> instance to use.</param>
        /// <param name="interopReferences">The <see cref="InteropReferences"/> instance to use.</param>
        /// <param name="emitState">The emit state for this invocation.</param>
        /// <param name="module">The module that will contain the type being created.</param>
        /// <param name="useWindowsUIXamlProjections">Whether to use <c>Windows.UI.Xaml</c> projections.</param>
        /// <param name="orderedVtableTypes">The prepared interface order for this shared set.</param>
        /// <param name="interfaceEntriesType">The resulting interface entries type.</param>
        /// <param name="interfaceEntriesImplType">The resulting implementation type.</param>
        /// <param name="searchKind">The <c>IVector&lt;string&gt;</c> vtable implementation to use for the concrete receivers.</param>
        /// <param name="readOnlySearchKind">The <c>IVectorView&lt;string&gt;</c> vtable implementation to use for the concrete receivers.</param>
        public static void InterfaceEntriesImpl(
            TypeSignature userDefinedType,
            TypeSignatureEquatableSet vtableTypes,
            InteropDefinitions interopDefinitions,
            InteropReferences interopReferences,
            InteropGeneratorEmitState emitState,
            ModuleDefinition module,
            bool useWindowsUIXamlProjections,
            IReadOnlyList<TypeSignature> orderedVtableTypes,
            out TypeDefinition interfaceEntriesType,
            out TypeDefinition interfaceEntriesImplType,
            StringListSearchKind searchKind,
            StringListSearchKind readOnlySearchKind)
        {
            // Reuse the same list, to minimize allocations (since we always need to build the entries at runtime here)
            List<InteropInterfaceEntryInfo> entriesList = UserDefinedType.entriesList ??= [];

            // It's not guaranteed that the list is empty, so we must always reset it first
            entriesList.Clear();

            // Covariant reference arrays that are not Windows Runtime types are handled as user-defined types, but still
            // need 'IReferenceArray<Object>' and 'IPropertyValue' to support native array unboxing. These entries are
            // added first, to match the ordering used for the other SZ array types.
            entriesList.AddRange(InteropInterfaceEntriesResolver.EnumerateCovariantSzArrayInterfaceEntries(
                type: userDefinedType,
                interopReferences: interopReferences));

            // Add the default 'ICustomPropertyProvider' unless it is disabled or explicitly implemented
            entriesList.AddRange(InteropInterfaceEntriesResolver.EnumerateDefaultCustomPropertyProviderInterfaceEntries(
                vtableTypes: vtableTypes,
                interopDefinitions: interopDefinitions,
                interopReferences: interopReferences));

            // Add all entries for explicitly implemented interfaces
            entriesList.AddRange(InteropInterfaceEntriesResolver.EnumerateMetadataInterfaceEntries(
                vtableTypes: vtableTypes,
                interopDefinitions: interopDefinitions,
                interopReferences: interopReferences,
                emitState: emitState,
                useWindowsUIXamlProjections: useWindowsUIXamlProjections,
                orderedVtableTypes: orderedVtableTypes,
                searchKind: searchKind,
                readOnlySearchKind: readOnlySearchKind));

            // Add entries for authored struct types, if needed
            entriesList.AddRange(InteropInterfaceEntriesResolver.EnumerateComponentInterfaceEntries(
                componentType: userDefinedType,
                interopDefinitions: interopDefinitions,
                interopReferences: interopReferences));

            // Add the built-in native interfaces at the end
            entriesList.AddRange(InteropInterfaceEntriesResolver.EnumerateNativeInterfaceEntries(
                vtableTypes: vtableTypes,
                interopReferences: interopReferences));

            // Get or create the interface entries type for this user-defined type (we reuse them based on number of entries)
            interfaceEntriesType = interopDefinitions.UserDefinedInterfaceEntries(entriesList.Count, vtableTypes);

            InteropTypeDefinitionBuilder.InterfaceEntriesImpl(
                ns: "WindowsRuntime.Interop.UserDefinedTypes"u8,
                name: InteropUtf8NameFactory.TypeName(userDefinedType, interopDefinitions, "InterfaceEntriesImpl", includeNamespace: true),
                entriesFieldType: interfaceEntriesType,
                interopReferences: interopReferences,
                module: module,
                implType: out interfaceEntriesImplType,
                implTypes: CollectionsMarshal.AsSpan(entriesList));
        }

        /// <summary>
        /// Creates a new type definition for the marshaller attribute of some user-defined type.
        /// </summary>
        /// <param name="userDefinedType">The <see cref="TypeSignature"/> for the user-defined type.</param>
        /// <param name="interfaceEntriesType">The <see cref="TypeDefinition"/> for the interface entries type returned by <see cref="InterfaceEntriesImpl"/>.</param>
        /// <param name="interfaceEntriesImplType">The <see cref="TypeDefinition"/> for the interface entries implementation type returned by <see cref="InterfaceEntriesImpl"/>.</param>
        /// <param name="interopDefinitions">The <see cref="InteropDefinitions"/> instance to use.</param>
        /// <param name="interopReferences">The <see cref="InteropReferences"/> instance to use.</param>
        /// <param name="module">The module that will contain the type being created.</param>
        /// <param name="marshallerType">The resulting marshaller type.</param>
        public static void ComWrappersMarshallerAttribute(
            TypeSignature userDefinedType,
            TypeDefinition interfaceEntriesType,
            TypeDefinition interfaceEntriesImplType,
            InteropDefinitions interopDefinitions,
            InteropReferences interopReferences,
            ModuleDefinition module,
            out TypeDefinition marshallerType)
        {
            // We're declaring an 'internal sealed class' type
            marshallerType = new(
                ns: "WindowsRuntime.Interop.UserDefinedTypes"u8,
                name: InteropUtf8NameFactory.TypeName(userDefinedType, interopDefinitions, "ComWrappersMarshallerAttribute", includeNamespace: true),
                attributes: TypeAttributes.AutoLayout | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit,
                baseType: interopReferences.WindowsRuntimeComWrappersMarshallerAttribute);

            module.TopLevelTypes.Add(marshallerType);

            // Define the constructor
            MethodDefinition ctor = MethodDefinition.CreateDefaultConstructor(
                corLibTypeFactory: interopReferences.CorLibTypeFactory,
                constructorMethod: interopReferences.WindowsRuntimeComWrappersMarshallerAttribute_ctor);

            marshallerType.Methods.Add(ctor);

            // The 'ComputeVtables' method returns the 'ComWrappers.ComInterfaceEntry*' type
            PointerTypeSignature computeVtablesReturnType = interopReferences.ComInterfaceEntry.MakeValueTypePointerType();

            // Define the 'ComputeVtables' method as follows:
            //
            // public static ComInterfaceEntry* ComputeVtables(out int count)
            MethodDefinition computeVtablesMethod = new(
                name: "ComputeVtables"u8,
                attributes: MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.Virtual,
                signature: MethodSignature.CreateInstance(
                    returnType: computeVtablesReturnType,
                    parameterTypes: [interopReferences.Int32.MakeByReferenceType()]))
            {
                CilOutParameterIndices = [1],
                CilInstructions =
                {
                    { Ldarg_1 },
                    { CilInstruction.CreateLdcI4(interfaceEntriesType.Fields.Count) },
                    { Stind_I4 },
                    { Call, interfaceEntriesImplType.GetMethod("get_Vtables"u8) },
                    { Ret }
                }
            };

            marshallerType.Methods.Add(computeVtablesMethod);

            // Define the 'GetOrCreateComInterfaceForObject' method as follows:
            //
            // public static void* GetOrCreateComInterfaceForObject(object value)
            MethodDefinition getOrCreateComInterfaceForObjectMethod = new(
                name: "GetOrCreateComInterfaceForObject"u8,
                attributes: MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.Virtual,
                signature: MethodSignature.CreateInstance(
                    returnType: interopReferences.Void.MakePointerType(),
                    parameterTypes: [interopReferences.Object]))
            {
                CilInstructions =
                {
                    { Ldarg_1 },
                    { CilInstruction.CreateLdcI4((int)CreateComInterfaceFlags.TrackerSupport) },
                    { Call, interopReferences.WindowsRuntimeComWrappersMarshalGetOrCreateComInterfaceForObject },
                    { Ret }
                }
            };

            marshallerType.Methods.Add(getOrCreateComInterfaceForObjectMethod);
        }

        /// <summary>
        /// Creates a new type definition for the proxy type of some user-defined type.
        /// </summary>
        /// <param name="userDefinedType">The <see cref="TypeSignature"/> for the user-defined type.</param>
        /// <param name="vtableTypes">The interfaces the CCW for <paramref name="userDefinedType"/> exposes.</param>
        /// <param name="comWrappersMarshallerAttributeType">The <see cref="TypeDefinition"/> instance returned by <see cref="ComWrappersMarshallerAttribute"/>.</param>
        /// <param name="interopDefinitions">The <see cref="InteropDefinitions"/> instance to use.</param>
        /// <param name="interopReferences">The <see cref="InteropReferences"/> instance to use.</param>
        /// <param name="module">The module that will contain the type being created.</param>
        /// <param name="useWindowsUIXamlProjections">Whether to use <c>Windows.UI.Xaml</c> projections.</param>
        /// <param name="proxyType">The resulting proxy type.</param>
        public static void Proxy(
            TypeSignature userDefinedType,
            TypeSignatureEquatableSet vtableTypes,
            TypeDefinition? comWrappersMarshallerAttributeType,
            InteropDefinitions interopDefinitions,
            InteropReferences interopReferences,
            ModuleDefinition module,
            bool useWindowsUIXamlProjections,
            out TypeDefinition proxyType)
        {
            // Almost every user-defined type resolves. The exception is the list types used by
            // 'NotifyCollectionChangedEventArgs', which are registered by name (see 'CollectionChangedListTypes').
            // Those carry none of the attributes checked below, so they just take the same path as any other
            // non-authored type. Any other type failing to resolve is still an error, so resolve it again to throw.
            if (!userDefinedType.TryResolve(module.RuntimeContext, out TypeDefinition? userDefinedTypeDefinition) &&
                !interopReferences.CollectionChangedListTypes.Contains(userDefinedType))
            {
                _ = userDefinedType.Resolve(module.RuntimeContext);
            }

            // Special-case covariant arrays and report 'IReferenceArray<Object>' as their runtime class name, so that when marshalling
            // this CCW it will be correctly recognized as an array by consumers and unboxed, rather than being treated as an arbitrary
            // custom object collection.
            if (userDefinedType is SzArrayTypeSignature szArrayType && szArrayType.IsCovariantSzArrayType(interopReferences))
            {
                InteropTypeDefinitionBuilder.Proxy(
                    ns: InteropUtf8NameFactory.TypeNamespace(userDefinedType, interopReferences.RuntimeContext),
                    name: InteropUtf8NameFactory.TypeName(userDefinedType, interopDefinitions),
                    mappedMetadata: null,
                    runtimeClassName: "Windows.Foundation.IReferenceArray`1<Object>",
                    metadataTypeName: null,
                    mappedType: null,
                    referenceType: null,
                    comWrappersMarshallerAttributeType: comWrappersMarshallerAttributeType,
                    interopReferences: interopReferences,
                    module: module,
                    out proxyType);
            }
            else if (userDefinedTypeDefinition?.HasCustomAttribute(interopReferences.WindowsRuntimeClassNameAttribute, interopReferences.SignatureComparer) is true)
            {
                // The user-defined type has '[WindowsRuntimeClassName]', which specifies a custom runtime class
                // name that we want to preserve. Emit '[WindowsRuntimeMappedType]' on the proxy, so runtime lookup
                // finds the original type and reads the name from its '[WindowsRuntimeClassName]' attribute.
                InteropTypeDefinitionBuilder.Proxy(
                    ns: InteropUtf8NameFactory.TypeNamespace(userDefinedType, interopReferences.RuntimeContext),
                    name: InteropUtf8NameFactory.TypeName(userDefinedType, interopDefinitions),
                    mappedMetadata: null,
                    runtimeClassName: null,
                    metadataTypeName: null,
                    mappedType: userDefinedType,
                    referenceType: null,
                    comWrappersMarshallerAttributeType: comWrappersMarshallerAttributeType,
                    interopReferences: interopReferences,
                    module: module,
                    out proxyType);
            }
            else if (userDefinedTypeDefinition?.TryGetImplementedRuntimeClassName(interopReferences, out string? implementedRuntimeClassName) is true)
            {
                // The type implements a Windows Runtime class declared in existing metadata (it derives from one of
                // the abstract base classes CsWinRT generates for that purpose). Its runtime class name must be that
                // of the implemented class, not of the deriving type: native callers must not be able to tell an
                // authored implementation apart from the real thing, and the class name carries that identity.
                InteropTypeDefinitionBuilder.Proxy(
                    ns: InteropUtf8NameFactory.TypeNamespace(userDefinedType, interopReferences.RuntimeContext),
                    name: InteropUtf8NameFactory.TypeName(userDefinedType, interopDefinitions),
                    mappedMetadata: null,
                    runtimeClassName: implementedRuntimeClassName,
                    metadataTypeName: null,
                    mappedType: null,
                    referenceType: null,
                    comWrappersMarshallerAttributeType: comWrappersMarshallerAttributeType,
                    interopReferences: interopReferences,
                    module: module,
                    out proxyType);
            }
            else if (userDefinedTypeDefinition?.IsComponentWindowsRuntimeType(interopReferences.WindowsRuntimeComponentModule) is true)
            {
                // For authored component types, the runtime class name is the type's own fully-qualified name.
                InteropTypeDefinitionBuilder.Proxy(
                    ns: InteropUtf8NameFactory.TypeNamespace(userDefinedType, interopReferences.RuntimeContext),
                    name: InteropUtf8NameFactory.TypeName(userDefinedType, interopDefinitions),
                    mappedMetadata: null,
                    runtimeClassName: MetadataTypeNameGenerator.GetMetadataTypeName(userDefinedType, useWindowsUIXamlProjections),
                    metadataTypeName: null,
                    mappedType: null,
                    referenceType: null,
                    comWrappersMarshallerAttributeType: comWrappersMarshallerAttributeType,
                    interopReferences: interopReferences,
                    module: module,
                    out proxyType);
            }
            else
            {
                TypeSignature runtimeClassNameType;

                // If the type derives from a projected Windows Runtime class, report the name of the nearest one.
                // This only affects the runtime class name, and not the set of interfaces exposed by the CCW.
                if (userDefinedTypeDefinition is not null &&
                    WindowsRuntimeTypeAnalyzer.TryGetProjectedWindowsRuntimeBaseClass(
                        type: userDefinedType,
                        interopReferences: interopReferences,
                        baseClass: out TypeSignature? baseClass))
                {
                    runtimeClassNameType = baseClass;
                }
                else if (WindowsRuntimeTypeAnalyzer.TryGetMostDerivedWindowsRuntimeInterfaceType(
                    interfaceTypes: vtableTypes,
                    interopReferences: interopReferences,
                    interfaceType: out TypeSignature? interfaceType))
                {
                    // There is no projected base class (or the type can't be resolved, so we can't inspect its base
                    // types), so report the name of the most derived Windows Runtime interface exposed by the CCW.
                    runtimeClassNameType = interfaceType;
                }
                else
                {
                    // We should always find either a projected base class or at least one Windows Runtime interface, or the
                    // user-defined type wouldn't have been tracked during discovery. However, let's validate that here too.
                    throw WellKnownInteropExceptions.PrimaryWindowsRuntimeInterfaceNotFoundError(userDefinedType);
                }

                InteropTypeDefinitionBuilder.Proxy(
                    ns: InteropUtf8NameFactory.TypeNamespace(userDefinedType, interopReferences.RuntimeContext),
                    name: InteropUtf8NameFactory.TypeName(userDefinedType, interopDefinitions),
                    mappedMetadata: null,
                    runtimeClassName: RuntimeClassNameGenerator.GetRuntimeClassName(runtimeClassNameType, interopReferences.RuntimeContext, useWindowsUIXamlProjections),
                    metadataTypeName: null,
                    mappedType: null,
                    referenceType: null,
                    comWrappersMarshallerAttributeType: comWrappersMarshallerAttributeType,
                    interopReferences: interopReferences,
                    module: module,
                    out proxyType);
            }

            if (comWrappersMarshallerAttributeType is null)
            {
                // Name-only subclasses reuse the exact opaque-object vtables instead of generating new interface entries
                proxyType.CustomAttributes.Add(new CustomAttribute(interopReferences.ObjectComWrappersMarshallerAttribute_ctor));
            }
        }

        /// <summary>
        /// Creates the type map attributes for some user-defined type.
        /// </summary>
        /// <param name="userDefinedType">The <see cref="TypeSignature"/> for the user-defined type.</param>
        /// <param name="proxyType">The <see cref="TypeDefinition"/> instance returned by <see cref="Proxy"/>.</param>
        /// <param name="interopReferences">The <see cref="InteropReferences"/> instance to use.</param>
        /// <param name="module">The module that will contain the type being created.</param>
        public static void TypeMapAttributes(
            TypeSignature userDefinedType,
            TypeDefinition proxyType,
            InteropReferences interopReferences,
            ModuleDefinition module)
        {
            InteropTypeDefinitionBuilder.TypeMapAttributes(
                runtimeClassName: null,
                metadataTypeName: null,
                externalTypeMapTargetType: null,
                externalTypeMapTrimTargetType: null,
                marshallingTypeMapSourceType: userDefinedType,
                marshallingTypeMapProxyType: proxyType.ToReferenceTypeSignature(),
                metadataTypeMapSourceType: null,
                metadataTypeMapProxyType: null,
                interfaceTypeMapSourceType: null,
                interfaceTypeMapProxyType: null,
                interopReferences: interopReferences,
                module: module);
        }
    }
}
