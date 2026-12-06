// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Generic;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using AsmResolver.PE.DotNet.Cil;
using AsmResolver.PE.DotNet.Metadata.Tables;
using WindowsRuntime.InteropGenerator.Factories;
using WindowsRuntime.InteropGenerator.References;
using static AsmResolver.PE.DotNet.Cil.CilOpCodes;

namespace WindowsRuntime.InteropGenerator.Builders;

/// <inheritdoc cref="DynamicCustomMappedTypeMapEntriesBuilder"/>
internal partial class DynamicCustomMappedTypeMapEntriesBuilder
{
    /// <summary>
    /// Emits a concrete <c>WindowsRuntimeCustomProperty</c> subclass implementing the projected
    /// <c>ICustomProperty</c> interfaces found in the application's projection assemblies.
    /// </summary>
    /// <param name="sourceType">The runtime descriptor base type.</param>
    /// <param name="interopDefinitions">The <see cref="InteropDefinitions"/> instance to use.</param>
    /// <param name="interopReferences">The <see cref="InteropReferences"/> instance to use.</param>
    /// <param name="module">The generated <c>WinRT.Interop.dll</c> module that will contain the descriptor type.</param>
    /// <returns>The emitted concrete descriptor type definition.</returns>
    private static TypeDefinition CustomPropertyDescriptor(
        TypeSignature sourceType,
        InteropDefinitions interopDefinitions,
        InteropReferences interopReferences,
        ModuleDefinition module)
    {
        // We're declaring an 'internal sealed class' type derived from 'WindowsRuntimeCustomProperty'.
        // The runtime owns the descriptor state and native ABI, but cannot reference the XAML projections.
        // Implementing 'ICustomProperty' here lets projected interface marshallers cast the unwrapped
        // managed descriptor to their interface instead of requiring a separate native-object wrapper.
        TypeDefinition descriptorType = new(
            ns: InteropUtf8NameFactory.TypeNamespace(sourceType, interopReferences.RuntimeContext),
            name: InteropUtf8NameFactory.TypeName(sourceType, interopDefinitions),
            attributes: TypeAttributes.AutoLayout | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit,
            baseType: sourceType.ToTypeDefOrRef());

        module.TopLevelTypes.Add(descriptorType);

        TypeDefinition baseType = sourceType.Resolve(interopReferences.RuntimeContext)!;
        IMethodDefOrRef baseConstructor = baseType.GetMethod(".ctor"u8).ImportWith(module.DefaultImporter);

        // Define the constructor:
        //
        // public <CUSTOM_PROPERTY_TYPE>(string name, Type type, delegate*<object, object?> getter)
        //     : base(name, type, getter)
        // {
        // }
        //
        // The generated name and constructor signature must match the 'UnsafeAccessor' in
        // 'WindowsRuntimeCustomProperty.Create', which constructs the cached descriptors.
        descriptorType.Methods.Add(MethodDefinition.CreateConstructor(
            corLibTypeFactory: interopReferences.CorLibTypeFactory,
            constructorMethod: (MemberReference)baseConstructor,
            parameterTypes: [.. baseConstructor.Signature!.ParameterTypes]));

        // Look for WinUI's 'ICustomProperty' in the merged 'WinRT.Projection.dll' and UWP XAML's
        // 'ICustomProperty' in 'WinRT.Sdk.Xaml.Projection.dll'. Neither projection is required by
        // native-only consumers. 'CustomPropertyType' selects the reported native class name by XAML mode.
        List<TypeDefinition> interfaces = [];

        if (interopDefinitions.WindowsRuntimeProjectionModule is { } projection &&
            projection.TryGetType("Microsoft.UI.Xaml.Data"u8, "ICustomProperty"u8, out TypeDefinition? muxInterface))
        {
            interfaces.Add(muxInterface);
        }

        if (interopDefinitions.WindowsRuntimeSdkXamlProjectionModule is { } xamlProjection &&
            xamlProjection.TryGetType("Windows.UI.Xaml.Data"u8, "ICustomProperty"u8, out TypeDefinition? wuxInterface))
        {
            interfaces.Add(wuxInterface);
        }

        foreach (TypeDefinition interfaceType in interfaces)
        {
            descriptorType.Interfaces.Add(new InterfaceImplementation(interfaceType.ImportWith(module.DefaultImporter)));
        }

        if (interfaces.Count == 0)
        {
            // The concrete type still exposes native 'ICustomProperty' through the runtime's shared vtable
            return descriptorType;
        }

        // Forward each projected member to the runtime base, for example:
        //
        // object? ICustomProperty.GetValue(object target)
        // {
        //     return base.GetValue(target);
        // }
        //
        // Property accessors likewise call the corresponding base getter. These are ordinary managed
        // calls: the native vtable continues to use the shared ABI implementation in the runtime.
        foreach (MethodDefinition interfaceMethod in interfaces[0].Methods)
        {
            IMethodDescriptor baseMethod = baseType.GetMethod(interfaceMethod.Name!).ImportWith(module.DefaultImporter);

            MethodDefinition method = new(
                name: $"ICustomProperty.{interfaceMethod.Name}",
                attributes: (interfaceMethod.IsSpecialName
                    ? WellKnownMethodAttributesFactory.ExplicitInterfaceImplementationInstanceAccessorMethod
                    : WellKnownMethodAttributesFactory.ExplicitInterfaceImplementationInstanceMethod) | MethodAttributes.NewSlot,
                signature: baseMethod.Signature);

            _ = method.CilInstructions.Add(Ldarg_0);

            for (int i = 0; i < method.Signature!.ParameterTypes.Count; i++)
            {
                method.CilInstructions.Add(CilInstruction.CreateLdarg(i + 1));
            }

            _ = method.CilInstructions.Add(Call, baseMethod);
            _ = method.CilInstructions.Add(Ret);

            descriptorType.Methods.Add(method);

            // Each 'ICustomProperty' member has the same CLR signature in WinUI and UWP XAML.
            // Map the shared forwarding body to each interface declaration found above.
            foreach (TypeDefinition interfaceType in interfaces)
            {
                descriptorType.MethodImplementations.Add(new MethodImplementation(
                    interfaceType.GetMethod(interfaceMethod.Name!).ImportWith(module.DefaultImporter),
                    method));
            }
        }

        return descriptorType;
    }
}
