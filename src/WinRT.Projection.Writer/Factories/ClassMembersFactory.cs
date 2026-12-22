// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Generic;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using WindowsRuntime.ProjectionWriter.Generation;
using WindowsRuntime.ProjectionWriter.Helpers;
using WindowsRuntime.ProjectionWriter.Metadata;
using WindowsRuntime.ProjectionWriter.Models;
using WindowsRuntime.ProjectionWriter.Resolvers;
using WindowsRuntime.ProjectionWriter.Writers;

namespace WindowsRuntime.ProjectionWriter.Factories;

/// <summary>
/// Emits the per-class member surface (instance methods, properties, events) plus the
/// per-required-interface DIM thunks for runtime classes.
/// </summary>
/// <remarks>
/// The implementation is split across several partial files:
/// <list type="bullet">
///   <item><description><c>ClassMembersFactory.WriteClassMembers.cs</c> - top-level class-member emission entry point + the per-method dedupe key helper.</description></item>
///   <item><description><c>ClassMembersFactory.WriteInterfaceMembers.cs</c> - per-required-interface member emission (recursive walk + the per-interface emitter).</description></item>
/// </list>
/// </remarks>
internal static partial class ClassMembersFactory
{
    /// <summary>
    /// Checks the projected members of ancestor runtime classes for a member hidden by a new declaration.
    /// </summary>
    internal static bool HasInheritedMember(ProjectionEmitContext context, TypeDefinition type, string name, string? methodKey = null)
    {
        while (type.HasNonObjectBaseType() && type.BaseType?.TryResolve(context.Cache.RuntimeContext) is { } baseType)
        {
            HashSet<TypeDefinition> visited = [];
            Stack<TypeDefinition> interfaces = new();

            foreach (InterfaceImplementation implementation in baseType.Interfaces)
            {
                if (implementation.TryResolveTypeDef(context.Cache, out TypeDefinition? iface))
                {
                    interfaces.Push(iface);
                }
            }

            foreach (KeyValuePair<string, AttributedType> entry in AttributedTypes.Get(baseType, context.Cache))
            {
                if (entry.Value is { Statics: true, Type: { } iface })
                {
                    interfaces.Push(iface);
                }
            }

            while (interfaces.TryPop(out TypeDefinition? iface))
            {
                if (!visited.Add(iface))
                {
                    continue;
                }

                foreach (PropertyDefinition property in iface.Properties)
                {
                    (MethodDefinition? getter, MethodDefinition? setter) = property.GetMethods();

                    if (property.GetRawName() == name && (getter ?? setter) is { IsRemoved: false })
                    {
                        return true;
                    }
                }

                foreach (EventDefinition evt in iface.Events)
                {
                    if (evt.GetRawName() == name && evt.AddMethod is { IsRemoved: false })
                    {
                        return true;
                    }
                }

                foreach (MethodDefinition method in iface.GetNonSpecialMethods())
                {
                    if (!method.IsRemoved && method.GetRawName() == name
                        && (methodKey is null || new MethodSignatureInfo(method).GetDedupeKey(name) == methodKey))
                    {
                        return true;
                    }
                }

                foreach (InterfaceImplementation implementation in iface.Interfaces)
                {
                    if (implementation.TryResolveTypeDef(context.Cache, out TypeDefinition? required))
                    {
                        interfaces.Push(required);
                    }
                }
            }

            type = baseType;
        }

        return false;
    }

    /// <summary>
    /// Returns true if the given interface implementation should appear in the class's inheritance list
    /// (i.e., it has [Overridable], or is not [ExclusiveTo], or includeExclusiveInterface is set).
    /// </summary>
    internal static bool IsInterfaceInInheritanceList(MetadataCache cache, InterfaceImplementation impl, bool includeExclusiveInterface)
    {
        if (impl.Interface is null)
        {
            return false;
        }

        if (impl.IsOverridable())
        {
            return true;
        }

        if (includeExclusiveInterface)
        {
            return true;
        }

        if (!impl.TryResolveTypeDef(cache, out TypeDefinition? td))
        {
            return true;
        }

        return !td.IsExclusiveTo;
    }

    /// <inheritdoc cref="WriteParameterNameWithModifier(IndentedTextWriter, ProjectionEmitContext, ParameterInfo)"/>
    /// <returns>A callback emitting the parameter name with its modifier.</returns>
    internal static IndentedTextWriterCallback WriteParameterNameWithModifier(ProjectionEmitContext context, ParameterInfo p)
    {
        return writer => WriteParameterNameWithModifier(writer, context, p);
    }

    /// <summary>
    /// Writes a parameter name prefixed with its modifier (in/out/ref) for use as a call argument.
    /// </summary>
    internal static void WriteParameterNameWithModifier(IndentedTextWriter writer, ProjectionEmitContext context, ParameterInfo p)
    {
        ParameterCategory cat = ParameterCategoryResolver.Resolve(p);
        switch (cat)
        {
            case ParameterCategory.Out:
                writer.Write("out ");
                break;
            case ParameterCategory.Ref:
                writer.Write("in ");
                break;
            case ParameterCategory.ReceiveArray:
                writer.Write("out ");
                break;
        }
        MethodFactory.WriteParameterName(writer, p);
    }

    /// <summary>
    /// Writes the projected name for an interface reference (TypeDefinition, TypeReference, or
    /// generic instance), applying mapped-type remapping. Used inside <c>IWindowsRuntimeInterface&lt;T&gt;</c>.
    /// </summary>
    internal static void WriteInterfaceTypeNameForCcw(IndentedTextWriter writer, ProjectionEmitContext context, ITypeDefOrRef ifaceType)
    {
        // If the reference is to a type in the same module, resolve to TypeDefinition so
        // WriteTypedefName can drop the 'global::<NS>.' prefix when the namespace matches.
        if (ifaceType is not (TypeDefinition or TypeSpecification))
        {
            TypeDefinition? resolved = ifaceType.TryResolve(context.Cache.RuntimeContext);

            if (resolved is not null)
            {
                ifaceType = resolved;
            }
        }

        if (ifaceType is TypeDefinition td)
        {
            TypedefNameWriter.WriteTypedefName(writer, context, td, TypedefNameType.CCW, false);
            TypedefNameWriter.WriteTypeParams(writer, td);
        }
        else if (ifaceType is TypeReference tr)
        {
            (string ns, string name) = tr.Names();
            _ = MappedTypes.ApplyMapping(ref ns, ref name);

            writer.Write(TypedefNameWriter.BuildGlobalQualifiedName(ns, name));
        }
        else if (ifaceType.TryGetGenericInstance(out GenericInstanceTypeSignature? gi))
        {
            ITypeDefOrRef gt = gi.GenericType;
            (string ns, string name) = gt.Names();
            _ = MappedTypes.ApplyMapping(ref ns, ref name);

            writer.Write($"{TypedefNameWriter.BuildGlobalQualifiedName(ns, name)}<");
            for (int i = 0; i < gi.TypeArguments.Count; i++)
            {
                writer.WriteIf(i > 0, ", ");

                TypedefNameWriter.WriteTypeName(writer, context, TypeSemanticsFactory.Get(gi.TypeArguments[i]), TypedefNameType.Projected, true);
            }
            writer.Write(">");
        }
    }

    /// <inheritdoc cref="WriteInterfaceTypeNameForCcw(IndentedTextWriter, ProjectionEmitContext, ITypeDefOrRef)"/>
    /// <returns>A callback that writes the CCW interface type name to the writer it's appended to.</returns>
    internal static IndentedTextWriterCallback WriteInterfaceTypeNameForCcw(ProjectionEmitContext context, ITypeDefOrRef ifaceType)
    {
        return writer => WriteInterfaceTypeNameForCcw(writer, context, ifaceType);
    }
}
