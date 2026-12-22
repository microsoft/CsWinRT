// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using AsmResolver;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using WindowsRuntime.ProjectionWriter.Generation;
using WindowsRuntime.ProjectionWriter.Helpers;
using WindowsRuntime.ProjectionWriter.Metadata;
using WindowsRuntime.ProjectionWriter.Models;
using WindowsRuntime.ProjectionWriter.Writers;
using static WindowsRuntime.ProjectionWriter.References.WellKnownNamespaces;

namespace WindowsRuntime.ProjectionWriter.Factories;

/// <summary>
/// Interface, class, and ABI emission helpers.
/// </summary>
internal static class InterfaceFactory
{
    /// <inheritdoc cref="WriteGuidAttribute(IndentedTextWriter, TypeDefinition)"/>
    /// <returns>A callback emitting the <c>[Guid("...")]</c> attribute.</returns>
    public static IndentedTextWriterCallback WriteGuidAttribute(TypeDefinition type)
    {
        return writer => WriteGuidAttribute(writer, type);
    }

    /// <summary>
    /// Writes the <c>[Guid("...")]</c> attribute for a type.
    /// </summary>
    public static void WriteGuidAttribute(IndentedTextWriter writer, TypeDefinition type)
    {
        bool fullyQualify = type.Namespace == WindowsFoundationMetadata;
        writer.Write($"[{(fullyQualify ? "global::System.Runtime.InteropServices.Guid" : "Guid")}(\"");
        IidExpressionGenerator.WriteGuid(writer, type, false);
        writer.Write("\")]");
    }

    /// <summary>
    /// Writes a class or interface inheritance clause: " : Base, Iface1, Iface2&lt;T&gt;".
    /// </summary>
    public static void WriteTypeInheritance(IndentedTextWriter writer, ProjectionEmitContext context, TypeDefinition type, bool includeExclusiveInterface, bool includeWindowsRuntimeObject)
    {
        string delimiter = " : ";

        // Check the base type. If the class extends another runtime class (not System.Object),
        // emit the projected base type name. WindowsRuntime.WindowsRuntimeObject is a managed
        // type defined in WinRT.Runtime and is never referenced as a base type in any .winmd, so
        // there is no need to check for it here.
        bool hasNonObjectBase = false;

        if (type.BaseType is not null)
        {
            string? baseNs = type.BaseType.Namespace?.Value;
            string? baseName = type.BaseType.Name?.Value;
            hasNonObjectBase = !(baseNs == "System" && baseName == "Object");
        }

        if (hasNonObjectBase)
        {
            writer.Write(delimiter);

            // Same-namespace types stay unqualified (e.g. 'AppointmentActionEntity : ActionEntity'):
            // only emit 'global::' when the base class lives in a different namespace.
            ITypeDefOrRef baseType = type.BaseType!;
            (string ns, string name) = baseType.Names();
            _ = MappedTypes.ApplyMapping(ref ns, ref name);

            if (!string.IsNullOrEmpty(ns) && ns != context.CurrentNamespace)
            {
                writer.Write($"global::{ns}.");
            }

            writer.Write(IdentifierEscaping.StripBackticks(name));
            delimiter = ", ";
        }
        else if (includeWindowsRuntimeObject)
        {
            writer.Write($"{delimiter}WindowsRuntimeObject");
            delimiter = ", ";
        }

        foreach (InterfaceImplementation impl in type.Interfaces)
        {
            if (impl.Interface is null)
            {
                continue;
            }

            // For TypeDef interfaces, check exclusive_to attribute to decide inclusion.
            // For TypeRef interfaces, attempt to resolve via the runtime context.
            bool isExclusive = false;

            if (impl.Interface is TypeDefinition ifaceTypeDef)
            {
                isExclusive = ifaceTypeDef.IsExclusiveTo;
            }
            else
            {
                if (impl.TryResolveTypeDef(context.Cache, out TypeDefinition? resolved))
                {
                    isExclusive = resolved.IsExclusiveTo;
                }
            }

            if (!ShouldIncludeInterfaceInInheritance(impl, isExclusive, includeExclusiveInterface))
            {
                continue;
            }

            writer.Write(delimiter);
            delimiter = ", ";

            // Emit the interface name (CCW) with mapped-type remapping.
            WriteInterfaceTypeName(writer, context, impl.Interface);

            if (includeWindowsRuntimeObject && !context.Settings.ReferenceProjection)
            {
                writer.Write(", IWindowsRuntimeInterface<");
                WriteInterfaceTypeName(writer, context, impl.Interface);
                writer.Write(">");
            }
        }
    }

    /// <inheritdoc cref="WriteTypeInheritance(IndentedTextWriter, ProjectionEmitContext, TypeDefinition, bool, bool)"/>
    /// <returns>A callback that writes the inheritance clause to the writer it's appended to.</returns>
    public static IndentedTextWriterCallback WriteTypeInheritance(ProjectionEmitContext context, TypeDefinition type, bool includeExclusiveInterface, bool includeWindowsRuntimeObject)
    {
        return writer => WriteTypeInheritance(writer, context, type, includeExclusiveInterface, includeWindowsRuntimeObject);
    }

    /// <summary>
    /// Gets whether an interface implementation appears in projected inheritance.
    /// IDIC member emission must follow the same rule as the projected declaration.
    /// </summary>
    /// <param name="implementation">The implemented or required interface.</param>
    /// <param name="isExclusive">Whether the resolved interface is exclusive to a runtime class.</param>
    /// <param name="includeExclusiveInterface">Whether to include exclusive interfaces unconditionally.</param>
    /// <returns>Whether the interface appears in the inheritance clause.</returns>
    internal static bool ShouldIncludeInterfaceInInheritance(InterfaceImplementation implementation, bool isExclusive, bool includeExclusiveInterface)
    {
        return implementation.IsOverridable() || !isExclusive || includeExclusiveInterface;
    }

    /// <summary>
    /// Writes the projected name for an interface reference (TypeDefinition, TypeReference, or
    /// generic instance), applying mapped-type remapping (e.g.,
    /// <c>Windows.Foundation.Collections.IMap&lt;K,V&gt;</c> -> <c>System.Collections.Generic.IDictionary&lt;K,V&gt;</c>).
    /// </summary>
    public static void WriteInterfaceTypeName(IndentedTextWriter writer, ProjectionEmitContext context, ITypeDefOrRef ifaceType, bool forceWriteNamespace = false)
    {
        if (ifaceType is TypeDefinition td)
        {
            TypedefNameWriter.WriteTypedefName(writer, context, td, TypedefNameType.CCW, forceWriteNamespace);
            TypedefNameWriter.WriteTypeParams(writer, td);
        }
        else if (ifaceType is TypeReference tr)
        {
            (string ns, string name) = tr.Names();
            _ = MappedTypes.ApplyMapping(ref ns, ref name);

            // Only emit the global:: prefix when the namespace doesn't match the current emit
            // namespace (mirrors WriteTypedefName behavior -- same-namespace stays unqualified).
            if (!string.IsNullOrEmpty(ns) && (forceWriteNamespace || ns != context.CurrentNamespace))
            {
                writer.Write($"global::{ns}.");
            }

            writer.Write(IdentifierEscaping.StripBackticks(name));
        }
        else if (ifaceType.TryGetGenericInstance(out GenericInstanceTypeSignature? gi))
        {
            ITypeDefOrRef gt = gi.GenericType;
            (string ns, string name) = gt.Names();
            _ = MappedTypes.ApplyMapping(ref ns, ref name);

            if (!string.IsNullOrEmpty(ns) && (forceWriteNamespace || ns != context.CurrentNamespace))
            {
                writer.Write($"global::{ns}.");
            }

            writer.Write($"{IdentifierEscaping.StripBackticks(name)}<");
            for (int i = 0; i < gi.TypeArguments.Count; i++)
            {
                writer.WriteIf(i > 0, ", ");

                // Pass forceWriteNamespace=false so type args also respect the current namespace.
                TypedefNameWriter.WriteTypeName(writer, context, TypeSemanticsFactory.Get(gi.TypeArguments[i]), TypedefNameType.Projected, forceWriteNamespace);
            }
            writer.Write(">");
        }
    }

    /// <summary>
    /// Returns the projected property type for <paramref name="prop"/>.
    /// </summary>
    public static string WritePropType(ProjectionEmitContext context, PropertyDefinition prop, bool isSetProperty = false)
        => WritePropType(context, prop, null, isSetProperty);

    /// <summary>
    /// Returns the projected property type for <paramref name="prop"/>, optionally substituting generic args.
    /// </summary>
    public static string WritePropType(ProjectionEmitContext context, PropertyDefinition prop, GenericContext? genericContext, bool isSetProperty = false)
    {
        TypeSignature? typeSig = prop.Signature?.ReturnType;

        if (typeSig is null)
        {
            return "object";
        }

        if (genericContext is not null)
        {
            typeSig = typeSig.InstantiateGenericTypes(genericContext.Value);
        }

        string result = MethodFactory.WriteProjectedSignature(context, typeSig, isSetProperty).Format();
        return result;
    }

    /// <summary>
    /// Emits all method, property, and event signatures of an interface.
    /// </summary>
    public static void WriteInterfaceMemberSignatures(IndentedTextWriter writer, ProjectionEmitContext context, TypeDefinition type)
    {
        foreach (MethodDefinition method in type.GetNonSpecialMethods())
        {
            // Skip members removed via '[Deprecated(..., DeprecationType.Remove, ...)]': their ABI
            // vtable slot is preserved separately, but they are omitted from the projected interface.
            if (method.IsRemoved)
            {
                continue;
            }

            MethodSignatureInfo sig = new(method);

            // Carried-over metadata attributes ([Overload], [DefaultOverload], [Experimental]) are
            // reference-projection-only.
            WriteMethodCustomAttributes(writer, context, method);
            CustomAttributeFactory.WriteObsoleteAttribute(writer, method);
            IndentedTextWriterCallback ret = MethodFactory.WriteProjectionReturnType(context, sig);
            IndentedTextWriterCallback parms = MethodFactory.WriteParameterList(context, sig);
            writer.WriteLine($"{ret} {method.GetRawName()}({parms});");
        }

        foreach (PropertyDefinition prop in type.Properties)
        {
            (MethodDefinition? getter, MethodDefinition? setter) = prop.GetMethods();

            // MIDL places '[Deprecated]' on the property accessor (the getter for read/write
            // properties), not on the Property row, so deprecation is checked on the accessor.
            MethodDefinition? accessor = getter ?? setter;

            if (accessor is { IsRemoved: true })
            {
                continue;
            }

            // Add 'new' when this interface has a setter-only property AND a property of the same
            // name exists on a base interface (typically the getter-only counterpart). This hides
            // the inherited member.
            string newKeyword = (getter is null && setter is not null
                && TryFindPropertyInBaseInterfaces(context.Cache, type, prop.GetRawName(), out _, projectedOnly: true))
                ? "new " : string.Empty;
            string propType = WritePropType(context, prop);

            if (accessor is not null)
            {
                CustomAttributeFactory.WriteObsoleteAttribute(writer, accessor);
            }

            writer.Write($"{newKeyword}{propType} {prop.GetRawName()} {{");

            // A setter-only property still exposes a getter, which the explicit implementation forwards
            // to the interface declaring it (see 'AbiInterfaceIDicFactory'). Only declare it if one exists.
            bool hasForwardableGetter = getter is null
                && setter is not null
                && TryFindPropertyGetterInterface(context.Cache, type, prop.GetRawName(), out _);

            writer.WriteIf(getter is not null || hasForwardableGetter, " get;");

            writer.WriteIf(setter is not null, " set;");

            writer.WriteLine(" }");
        }

        foreach (EventDefinition evt in type.Events)
        {
            // MIDL places '[Deprecated]' on the event 'add' accessor, not on the Event row.
            MethodDefinition? addMethod = evt.AddMethod;

            if (addMethod is { IsRemoved: true })
            {
                continue;
            }

            if (addMethod is not null)
            {
                CustomAttributeFactory.WriteObsoleteAttribute(writer, addMethod);
            }

            IndentedTextWriterCallback eventType = TypedefNameWriter.WriteEventType(context, evt);
            writer.WriteLine($"event {eventType} {evt.Name?.Value};");
        }
    }

    /// <summary>
    /// Recursively walks the base interfaces of <paramref name="type"/> looking for a property
    /// with the given <paramref name="propName"/>. Returns true if any base interface declares
    /// a property with that name (used to decide whether a setter-only property in a derived
    /// interface needs the <c>new</c> modifier to hide the base getter). When found, the base
    /// interface where the property was declared is returned via <paramref name="foundInterface"/>.
    /// </summary>
    internal static bool TryFindPropertyInBaseInterfaces(MetadataCache cache, TypeDefinition type, string propName, [NotNullWhen(true)] out TypeDefinition? foundInterface, bool projectedOnly = false)
    {
        if (string.IsNullOrEmpty(propName))
        {
            foundInterface = null;
            return false;
        }

        HashSet<TypeDefinition> visited = [];
        return TryFindPropertyInBaseInterfacesRecursive(cache, type, propName, type, visited, out foundInterface, projectedOnly);
    }

    /// <summary>
    /// Finds the interface declaring the getter of a property whose setter is declared on
    /// <paramref name="type"/>, so an explicit implementation can forward its get accessor there.
    /// </summary>
    /// <remarks>
    /// Searches base interfaces, then the interfaces of the <c>[exclusiveto]</c> class, then its factory
    /// and statics interfaces. The latter two matter because versioned interfaces are flat: an
    /// <c>IFooStatics2</c> adding a setter does not inherit the <c>IFooStatics</c> declaring the getter.
    /// </remarks>
    internal static bool TryFindPropertyGetterInterface(MetadataCache cache, TypeDefinition type, string propName, [NotNullWhen(true)] out TypeDefinition? foundInterface)
    {
        if (string.IsNullOrEmpty(propName))
        {
            foundInterface = null;
            return false;
        }

        if (TryFindPropertyInBaseInterfaces(cache, type, propName, out foundInterface))
        {
            return true;
        }

        if (AbiTypeHelpers.GetExclusiveToType(cache, type) is not { } exclusiveToType)
        {
            foundInterface = null;
            return false;
        }

        HashSet<TypeDefinition> visited = [];

        if (TryFindPropertyInBaseInterfacesRecursive(cache, exclusiveToType, propName, type, visited, out foundInterface))
        {
            return true;
        }

        foreach (KeyValuePair<string, AttributedType> entry in AttributedTypes.Get(exclusiveToType, cache))
        {
            if (entry.Value.Type is not { } factoryType || factoryType == type)
            {
                continue;
            }

            if (DeclaresProperty(factoryType, propName))
            {
                foundInterface = factoryType;
                return true;
            }

            if (TryFindPropertyInBaseInterfacesRecursive(cache, factoryType, propName, type, visited, out foundInterface))
            {
                return true;
            }
        }

        foundInterface = null;
        return false;
    }

    private static bool DeclaresProperty(TypeDefinition type, string propName)
    {
        foreach (PropertyDefinition prop in type.Properties)
        {
            if (prop.GetRawName() == propName)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryFindPropertyInBaseInterfacesRecursive(MetadataCache cache, TypeDefinition type, string propName, TypeDefinition excludeInterface, HashSet<TypeDefinition> visited, [NotNullWhen(true)] out TypeDefinition? foundInterface, bool projectedOnly = false)
    {
        foreach (InterfaceImplementation impl in type.Interfaces)
        {
            if (impl.Interface is null)
            {
                continue;
            }

            if (!impl.TryResolveTypeDef(cache, out TypeDefinition? baseIface))
            {
                continue;
            }

            if (projectedOnly && !ShouldIncludeInterfaceInInheritance(impl, baseIface.IsExclusiveTo, includeExclusiveInterface: false))
            {
                continue;
            }

            // Skip the interface declaring the setter, wherever it is reached from. Also dedupe via the visited set.
            if (baseIface == excludeInterface)
            {
                continue;
            }

            if (!visited.Add(baseIface))
            {
                continue;
            }

            if (DeclaresProperty(baseIface, propName))
            {
                foundInterface = baseIface;
                return true;
            }

            if (TryFindPropertyInBaseInterfacesRecursive(cache, baseIface, propName, excludeInterface, visited, out foundInterface, projectedOnly))
            {
                return true;
            }
        }

        foundInterface = null;
        return false;
    }

    /// <summary>
    /// Emits the projected custom attributes for an interface method (filtered for the projected
    /// attributes: Overload, DefaultOverload, Experimental).
    /// </summary>
    /// <remarks>
    /// These attributes are only consumed by compilers, analyzers and metadata tooling, all of which
    /// see the reference projection. Implementation projections are only ever loaded at runtime, and
    /// attribute blobs cannot be trimmed by ILLink or ILC, so nothing is emitted for them.
    /// </remarks>
    private static void WriteMethodCustomAttributes(IndentedTextWriter writer, ProjectionEmitContext context, MethodDefinition method)
    {
        if (!context.Settings.ReferenceProjection)
        {
            return;
        }

        foreach (CustomAttribute attr in method.CustomAttributes)
        {
            ITypeDefOrRef? attrType = attr.Constructor?.DeclaringType;

            if (attrType is null)
            {
                continue;
            }

            (string ns, string nm) = attrType.Names();

            if (ns != WindowsFoundationMetadata)
            {
                continue;
            }

            string baseName = nm.EndsWith("Attribute", StringComparison.Ordinal) ? nm[..^"Attribute".Length] : nm;

            // '[Experimental]' is custom-mapped to the .NET attribute of the same name, which needs a
            // synthesized diagnostic id, so it goes through the shared writer rather than being copied
            if (baseName == "Experimental")
            {
                CustomAttributeFactory.WriteExperimentalAttribute(writer);

                continue;
            }

            if (baseName is not ("Overload" or "DefaultOverload"))
            {
                continue;
            }

            writer.Write($"[global::Windows.Foundation.Metadata.{baseName}");

            // Args: only handle string args (sufficient for [Overload(@"X")]). [DefaultOverload] has none.
            if (attr.Signature is not null && attr.Signature.FixedArguments.Count > 0)
            {
                writer.Write("(");
                for (int i = 0; i < attr.Signature.FixedArguments.Count; i++)
                {
                    writer.WriteIf(i > 0, ", ");

                    object? val = attr.Signature.FixedArguments[i].Element;

                    if (val is Utf8String s)
                    {
                        writer.Write($"@\"{s.Value}\"");
                    }
                    else if (val is string ss)
                    {
                        writer.Write($"@\"{ss}\"");
                    }
                    else
                    {
                        writer.Write(val?.ToString() ?? string.Empty);
                    }
                }
                writer.Write(")");
            }

            writer.WriteLine("]");
        }
    }

    /// <summary>
    /// Writes a projected interface declaration.
    /// </summary>
    public static void WriteInterface(IndentedTextWriter writer, ProjectionEmitContext context, TypeDefinition type)
    {
        // [Default] and overridable interfaces aren't used in the projection. Skip other exclusive-to
        // interfaces unless they are explicitly public or dynamically castable (or in reference projection
        // or component mode). Interfaces that a runtime class being implemented in C# needs are also
        // emitted, as 'internal', so the abstract bases and interop can reference them without changing
        // the projection's public surface.
        if (!context.Settings.ReferenceProjection &&
            !context.Settings.Component &&
            !AbiImplementableClassFactory.IsImplementableExclusiveToInterface(context, type) &&
            type.IsExclusiveTo &&
            !context.Settings.IsPublicExclusiveTo(type.FullName) &&
            !context.Settings.IsIdicExclusiveTo(type.FullName) &&
            !IsDefaultOrOverridableInterfaceTypedef(context.Cache, type))
        {
            return;
        }

        if (context.Settings.Component && !type.IsExclusiveTo)
        {
            return;
        }

        writer.WriteLine();
        IndentedTextWriterCallback metadataAttr = MetadataAttributeFactory.WriteWinRTMetadataAttribute(context, type);
        IndentedTextWriterCallback guidAttr = WriteGuidAttribute(type);
        writer.WriteLine(isMultiline: true, $$"""
            {{metadataAttr}}
            {{guidAttr}}
            """);
        CustomAttributeFactory.WriteTypeCustomAttributes(writer, context, type, false);

        bool isInternal = (type.IsExclusiveTo && !context.Settings.IsPublicExclusiveTo(type.FullName)) ||
                          type.IsProjectionInternal;
        IndentedTextWriterCallback name = TypedefNameWriter.WriteTypedefNameWithTypeParams(context, type, TypedefNameType.CCW, false);
        IndentedTextWriterCallback inheritance = WriteTypeInheritance(context, type, false, false);
        writer.WriteLine($"{(isInternal ? "internal" : "public")} interface {name}{inheritance}");
        using (writer.WriteBlock())
        {
            WriteInterfaceMemberSignatures(writer, context, type);
        }
    }

    /// <summary>Returns true if the given exclusive interface is referenced as a [Default] or
    /// [Overridable] interface impl on the class it's exclusive to.</summary>
    private static bool IsDefaultOrOverridableInterfaceTypedef(MetadataCache cache, TypeDefinition iface)
    {
        if (!iface.IsExclusiveTo)
        {
            return false;
        }

        TypeDefinition? classType = AbiTypeHelpers.GetExclusiveToType(cache, iface);

        if (classType is null)
        {
            return false;
        }

        foreach (InterfaceImplementation impl in classType.Interfaces)
        {
            if (!impl.IsDefaultInterface() && !impl.IsOverridable())
            {
                continue;
            }

            ITypeDefOrRef? implRef = impl.Interface;

            if (implRef is null)
            {
                continue;
            }

            TypeDefinition? implDef = implRef.ResolveAsTypeDefinition(cache);

            if (implDef is not null && implDef == iface)
            {
                return true;
            }
        }
        return false;
    }
}
