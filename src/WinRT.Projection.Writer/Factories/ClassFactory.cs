// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.Globalization;
using AsmResolver.DotNet;
using WindowsRuntime.ProjectionWriter.Generation;
using WindowsRuntime.ProjectionWriter.Helpers;
using WindowsRuntime.ProjectionWriter.Metadata;
using WindowsRuntime.ProjectionWriter.Models;
using WindowsRuntime.ProjectionWriter.Writers;
using static WindowsRuntime.ProjectionWriter.References.WellKnownAttributeNames;
using static WindowsRuntime.ProjectionWriter.References.WellKnownNamespaces;

namespace WindowsRuntime.ProjectionWriter.Factories;

/// <summary>
/// Emits the projected runtime class type and its members (constructors, properties,
/// methods, events, and the activation-factory glue), plus the static-only variant
/// for <c>[Static]</c> classes.
/// </summary>
internal static class ClassFactory
{
    /// <summary>
    /// Returns whether <paramref name="type"/> is marked with the <c>[FastAbi]</c> attribute,
    /// indicating that fast-ABI calling conventions apply to its members.
    /// </summary>
    /// <param name="type">The runtime class definition to inspect.</param>
    /// <returns><see langword="true"/> if <paramref name="type"/> is decorated with <c>[FastAbi]</c>.</returns>
    public static bool IsFastAbiClass(TypeDefinition type)
    {
        // Fast ABI is enabled when the type is marked [FastAbi]. (CsWinRT 3.0 has no
        // netstandard_compat gate -- it was always false in the C# port.)
        return type.HasWindowsFoundationMetadataAttribute(FastAbiAttribute);
    }

    /// <summary>
    /// Returns the fast-abi class type for <paramref name="iface"/> if the interface is
    /// exclusive_to a class marked <c>[FastAbi]</c>; otherwise <c>null</c>.
    /// </summary>
    public static TypeDefinition? FindFastAbiClassType(MetadataCache cache, TypeDefinition iface)
    {
        TypeDefinition? exclusiveToClass = AbiTypeHelpers.GetExclusiveToType(cache, iface);

        if (exclusiveToClass is null)
        {
            return null;
        }

        if (!IsFastAbiClass(exclusiveToClass))
        {
            return null;
        }

        return exclusiveToClass;
    }

    /// <summary>
    /// Returns the fast-abi class info (class type + default interface + sorted other exclusive
    /// interfaces) for <paramref name="iface"/>, if the interface is exclusive_to a fast-abi
    /// class; otherwise <c>null</c>.
    /// </summary>
    public static (TypeDefinition Class, TypeDefinition? Default, List<TypeDefinition> Others)? GetFastAbiClassForInterface(MetadataCache cache, TypeDefinition iface)
    {
        TypeDefinition? cls = FindFastAbiClassType(cache, iface);

        if (cls is null)
        {
            return null;
        }

        (TypeDefinition? def, List<TypeDefinition> others) = GetFastAbiInterfaces(cache, cls);
        return (cls, def, others);
    }

    /// <summary>
    /// Whether <paramref name="iface"/> is a non-default exclusive interface of a fast-abi class
    /// (i.e. its members are merged into the default interface's vtable and dispatched through
    /// the default interface's ABI <c>Methods</c> class).
    /// </summary>
    public static bool IsFastAbiOtherInterface(MetadataCache cache, TypeDefinition iface)
    {
        (TypeDefinition Class, TypeDefinition? Default, List<TypeDefinition> Others)? fastAbi = GetFastAbiClassForInterface(cache, iface);

        if (fastAbi is null)
        {
            return false;
        }

        if (fastAbi.Value.Default is not null && AbiTypeHelpers.InterfacesEqualByName(fastAbi.Value.Default, iface))
        {
            return false;
        }

        foreach (TypeDefinition other in fastAbi.Value.Others)
        {
            if (AbiTypeHelpers.InterfacesEqualByName(other, iface))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Returns the [Default] interface and the [ExclusiveTo] interfaces (sorted) for fast ABI.
    /// </summary>
    public static (TypeDefinition? DefaultInterface, List<TypeDefinition> OtherInterfaces) GetFastAbiInterfaces(MetadataCache cache, TypeDefinition classType)
    {
        TypeDefinition? defaultIface = null;
        List<TypeDefinition> exclusiveIfaces = [];
        foreach (InterfaceImplementation impl in classType.Interfaces)
        {
            if (impl.Interface is null)
            {
                continue;
            }

            TypeDefinition? ifaceTd = impl.Interface as TypeDefinition
                ?? impl.Interface.TryResolve(cache.RuntimeContext);

            if (ifaceTd is null)
            {
                continue;
            }

            if (impl.IsDefaultInterface())
            {
                defaultIface = ifaceTd;
            }
            else if (ifaceTd.IsExclusiveTo)
            {
                exclusiveIfaces.Add(ifaceTd);
            }
        }

        // Sort exclusive interfaces by:
        // 1. Number of [PreviousContractVersion] attrs (ascending; newer interfaces have more)
        // 2. Contract version (ascending)
        // 3. Type version (ascending)
        // 4. Type namespace and name (ascending)
        exclusiveIfaces.Sort((a, b) =>
        {
            int aPrev = -a.CountAttributes(WindowsFoundationMetadata, "PreviousContractVersionAttribute");
            int bPrev = -b.CountAttributes(WindowsFoundationMetadata, "PreviousContractVersionAttribute");

            if (aPrev != bPrev)
            {
                return aPrev.CompareTo(bPrev);
            }

            int? aCV = a.GetContractVersion();
            int? bCV = b.GetContractVersion();

            if (aCV.HasValue && bCV.HasValue && aCV.Value != bCV.Value)
            {
                return aCV.Value.CompareTo(bCV.Value);
            }

            int? aV = a.GetVersion();
            int? bV = b.GetVersion();

            if (aV.HasValue && bV.HasValue && aV.Value != bV.Value)
            {
                return aV.Value.CompareTo(bV.Value);
            }

            (string aNs, string aName) = a.Names();
            (string bNs, string bName) = b.Names();

            if (aNs != bNs)
            {
                return StringComparer.Ordinal.Compare(aNs, bNs);
            }

            return StringComparer.Ordinal.Compare(aName, bName);
        });
        return (defaultIface, exclusiveIfaces);
    }

    /// <summary>
    /// Returns the GC-pressure cost (in bytes) declared by <c>[GCPressureAttribute]</c> on <paramref name="type"/>, or <c>0</c> if not annotated.
    /// </summary>
    public static int GetGcPressureAmount(TypeDefinition type)
    {
        if (!type.IsSealed)
        {
            return 0;
        }

        CustomAttribute? attr = type.GetWindowsFoundationMetadataAttribute("GCPressureAttribute");

        if (attr is null || attr.Signature is null)
        {
            return 0;
        }

        // The attribute has a single named arg "Amount" of an enum type. Defaults: 0=Low, 1=Medium, 2=High.
        // We try both fixed args and named args.
        int amount = -1;

        if (attr.Signature.NamedArguments.Count > 0)
        {
            object? v = attr.Signature.NamedArguments[0].Argument.Element;

            if (v is int i)
            {
                amount = i;
            }
        }

        return amount switch
        {
            0 => 12000,
            1 => 120000,
            2 => 1200000,
            _ => 0
        };
    }

    /// <summary>
    /// Writes a static class declaration with [ContractVersion]-derived platform suppression.
    /// </summary>
    public static void WriteStaticClass(IndentedTextWriter writer, ProjectionEmitContext context, TypeDefinition type)
    {
        using (context.EnterPlatformSuppressionScope(string.Empty))
        {
            IndentedTextWriterCallback metadataAttr = MetadataAttributeFactory.WriteWinRTMetadataAttribute(context, type);
            IndentedTextWriterCallback customAttrs = CustomAttributeFactory.WriteTypeCustomAttributes(context, type, true);
            IndentedTextWriterCallback name = TypedefNameWriter.WriteTypedefNameWithTypeParams(context, type, TypedefNameType.Projected, false);
            writer.WriteLine(isMultiline: true, $$"""
                {{metadataAttr}}
                {{customAttrs}}
                public static class {{name}}
                """);
            using (writer.WriteBlock())
            {
                WriteStaticClassMembers(writer, context, type);
            }
        }
    }

    /// <summary>
    /// Emits static members from [Static] factory interfaces.
    /// </summary>
    public static void WriteStaticClassMembers(IndentedTextWriter writer, ProjectionEmitContext context, TypeDefinition type)
    {
        // Per-property accessor state (origin tracking for getter/setter)
        Dictionary<string, StaticPropertyAccessorState> properties = [];

        // Track the static factory ifaces we've emitted objref fields for (to dedupe)
        HashSet<string> emittedObjRefs = [];

        string runtimeClassFullName = type.FullName ?? string.Empty;

        foreach (KeyValuePair<string, AttributedType> kv in AttributedTypes.Get(type, context.Cache))
        {
            AttributedType factory = kv.Value;

            if (!(factory.Statics && factory.Type is not null))
            {
                continue;
            }

            TypeDefinition staticIface = factory.Type;

            // Skip static members from a removed static factory interface: the interface is omitted
            // from the projection and ABI, so its IID / ABI Methods class would not exist to dispatch to.
            if (staticIface.IsRemoved)
            {
                continue;
            }

            // Compute the objref name for this static factory interface.
            string objRef = ObjRefNameGenerator.GetObjRefName(context, staticIface);

            // Compute the ABI Methods static class name (e.g. "global::ABI.Windows.System.ILauncherStaticsMethods")
            string abiClass = TypedefNameWriter.WriteTypedefName(context, staticIface, TypedefNameType.StaticAbiClass, true).Format();

            // Emit the lazy static objref field (mirrors truth's pattern) once per static iface.
            if (emittedObjRefs.Add(objRef))
            {
                WriteStaticFactoryObjRef(writer, context, staticIface, runtimeClassFullName, objRef);
            }

            // Compute the platform attribute string from the static factory interface's
            // [ContractVersion] attribute
            string platformAttribute = CustomAttributeFactory.GetPlatformAttribute(context, staticIface);

            // Methods
            foreach (MethodDefinition method in staticIface.GetNonSpecialMethods())
            {
                // Skip removed static methods (omitted from the projection)
                if (method.IsRemoved)
                {
                    continue;
                }

                MethodSignatureInfo sig = new(method);
                string mname = method.GetRawName();
                writer.WriteLine();

                CustomAttributeFactory.WriteObsoleteAttribute(writer, method);

                writer.WriteIf(!string.IsNullOrEmpty(platformAttribute), platformAttribute);

                IndentedTextWriterCallback ret = MethodFactory.WriteProjectionReturnType(context, sig);
                IndentedTextWriterCallback parms = MethodFactory.WriteParameterList(context, sig);
                writer.Write($"public static {ret} {mname}({parms}");

                if (context.Settings.ReferenceProjection)
                {
                    // method bodies become 'throw null' in reference projection mode.
                    writer.WriteLine(") => throw null;");
                }
                else
                {
                    IndentedTextWriterCallback args = MethodFactory.WriteCallArguments(context, sig, leadingComma: true);
                    writer.WriteLine($") => {abiClass}.{mname}({objRef}{args});");
                }
            }

            // Events: dispatch via static ABI class which returns an event source.
            bool isStaticsOnly = AbiTypeHelpers.IsStaticsOnlyInterface(context, staticIface);

            foreach (EventDefinition evt in staticIface.Events)
            {
                // MIDL places '[Deprecated]' on the event 'add' accessor, not on the Event row.
                if (evt.AddMethod is { IsRemoved: true })
                {
                    continue;
                }

                string evtName = evt.GetRawName();
                writer.WriteLine();

                if (evt.AddMethod is { } addMethod)
                {
                    CustomAttributeFactory.WriteObsoleteAttribute(writer, addMethod);
                }

                writer.WriteIf(!string.IsNullOrEmpty(platformAttribute), platformAttribute);

                IndentedTextWriterCallback eventType = TypedefNameWriter.WriteEventType(context, evt);

                if (context.Settings.ReferenceProjection)
                {
                    writer.WriteLine(isMultiline: true, $$"""
                        public static event {{eventType}} {{evtName}}
                        {
                            add => throw null;
                            remove => throw null;
                        }
                        """);
                }
                else if (isStaticsOnly)
                {
                    writer.WriteLine(isMultiline: true, $$"""
                        public static event {{eventType}} {{evtName}}
                        {
                            add => {{abiClass}}.{{evtName}}({{objRef}}).Subscribe(value);
                            remove => {{abiClass}}.{{evtName}}({{objRef}}).Unsubscribe(value);
                        }
                        """);
                }
                else
                {
                    // The factory objref property is evaluated only once, as it can return a different instance if the factory is re-resolved
                    // in between (the event source is keyed on the objref, so the same instance must be used as both the key and the target).
                    writer.WriteLine(isMultiline: true, $$"""
                        public static event {{eventType}} {{evtName}}
                        {
                            add
                            {
                                WindowsRuntimeObjectReference objRef = {{objRef}};

                                {{abiClass}}.{{evtName}}(objRef, objRef).Subscribe(value);
                            }
                            remove
                            {
                                WindowsRuntimeObjectReference objRef = {{objRef}};

                                {{abiClass}}.{{evtName}}(objRef, objRef).Unsubscribe(value);
                            }
                        }
                        """);
                }
            }

            // Properties (merge getter/setter across interfaces, tracking origin per accessor)
            foreach (PropertyDefinition prop in staticIface.Properties)
            {
                string propName = prop.GetRawName();
                (MethodDefinition? getter, MethodDefinition? setter) = prop.GetMethods();

                // MIDL places '[Deprecated]' on the accessor (the getter for read/write properties),
                // not on the Property row, so removal/deprecation is checked on the accessor.
                MethodDefinition? accessor = getter ?? setter;

                if (accessor is { IsRemoved: true })
                {
                    continue;
                }

                string propType = InterfaceFactory.WritePropType(context, prop);

                if (!properties.TryGetValue(propName, out StaticPropertyAccessorState? state))
                {
                    state = new StaticPropertyAccessorState
                    {
                        PropTypeText = propType,
                        DeprecationAccessor = accessor,
                    };
                    properties[propName] = state;
                }
                else
                {
                    state.DeprecationAccessor ??= accessor;
                }

                if (getter is not null && !state.HasGetter)
                {
                    state.HasGetter = true;
                    state.GetterAbiClass = abiClass;
                    state.GetterObjRef = objRef;
                    state.GetterPlatformAttribute = platformAttribute;
                }

                if (setter is not null && !state.HasSetter)
                {
                    state.HasSetter = true;
                    state.SetterAbiClass = abiClass;
                    state.SetterObjRef = objRef;
                    state.SetterPlatformAttribute = platformAttribute;
                }
            }
        }

        // Emit properties with merged accessors
        foreach (KeyValuePair<string, StaticPropertyAccessorState> kv in properties)
        {
            StaticPropertyAccessorState s = kv.Value;
            writer.WriteLine();

            if (s.DeprecationAccessor is { } deprecationAccessor)
            {
                CustomAttributeFactory.WriteObsoleteAttribute(writer, deprecationAccessor);
            }

            // when getter and setter platforms match; otherwise emit per-accessor.
            string getterPlat = s.GetterPlatformAttribute;
            string setterPlat = s.SetterPlatformAttribute;
            string propertyPlat = string.Empty;
            bool bothSidesPresent = s.HasGetter && s.HasSetter;

            if (!bothSidesPresent || getterPlat == setterPlat)
            {
                propertyPlat = !string.IsNullOrEmpty(getterPlat) ? getterPlat : setterPlat;
                getterPlat = string.Empty;
                setterPlat = string.Empty;
            }

            writer.WriteIf(!string.IsNullOrEmpty(propertyPlat), propertyPlat);

            writer.Write($"public static {(ClassMembersFactory.HasInheritedMember(context, type, kv.Key) ? "new " : string.Empty)}{s.PropTypeText} {kv.Key}");

            // Getter-only -> expression body; otherwise -> accessor block (matches truth).
            // In ref mode, all accessor bodies emit '=> throw null;'
            bool getterOnly = s.HasGetter && !s.HasSetter;

            if (getterOnly)
            {
                if (context.Settings.ReferenceProjection)
                {
                    writer.WriteLine(" => throw null;");
                }
                else
                {
                    writer.WriteLine($" => {s.GetterAbiClass}.{kv.Key}({s.GetterObjRef});");
                }
            }
            else
            {
                writer.WriteLine();
                using (writer.WriteBlock())
                {
                    if (s.HasGetter)
                    {
                        writer.WriteIf(!string.IsNullOrEmpty(getterPlat), getterPlat);

                        if (context.Settings.ReferenceProjection)
                        {
                            writer.WriteLine("get => throw null;");
                        }
                        else
                        {
                            writer.WriteLine($"get => {s.GetterAbiClass}.{kv.Key}({s.GetterObjRef});");
                        }
                    }

                    if (s.HasSetter)
                    {
                        writer.WriteIf(!string.IsNullOrEmpty(setterPlat), setterPlat);

                        if (context.Settings.ReferenceProjection)
                        {
                            writer.WriteLine("set => throw null;");
                        }
                        else
                        {
                            writer.WriteLine($"set => {s.SetterAbiClass}.{kv.Key}({s.SetterObjRef}, value);");
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Emits the static objref property for an activation factory interface (ie. a <c>[Static]</c>, <c>[Activatable]</c>,
    /// or <c>[Composable]</c> factory interface), see <see cref="WriteActivationFactoryObjRef"/>.
    /// </summary>
    internal static void WriteStaticFactoryObjRef(IndentedTextWriter writer, ProjectionEmitContext context, TypeDefinition staticIface, string runtimeClassFullName, string objRefName)
    {
        // The static factory '_objRef_*' field is a private implementation detail typed as the
        // implementation-only 'WindowsRuntimeObjectReference', so it is omitted from reference
        // projections (which compile against the stripped 'WinRT.Runtime' reference assembly).
        if (context.Settings.ReferenceProjection)
        {
            return;
        }

        WriteActivationFactoryObjRef(writer, runtimeClassFullName, objRefName, ObjRefNameGenerator.WriteIidExpression(context, staticIface));
    }

    /// <summary>
    /// Emits the static objref property for an activation factory of a given runtime class (using the property backing field to cache it).
    /// </summary>
    /// <param name="writer">The <see cref="IndentedTextWriter"/> instance to write to.</param>
    /// <param name="runtimeClassFullName">The full name of the runtime class to get the activation factory for.</param>
    /// <param name="objRefName">The name of the objref property to emit (ie. <c>_objRef_*</c>).</param>
    /// <param name="iid">The IID expression for the activation factory interface, or <see langword="null"/> for the default <c>IActivationFactory</c> interface.</param>
    /// <remarks>
    /// This method should not be called for reference projections (where the objref is omitted).
    /// </remarks>
    internal static void WriteActivationFactoryObjRef(IndentedTextWriter writer, string runtimeClassFullName, string objRefName, IndentedTextWriterCallback? iid)
    {
        writer.WriteLine();

        // The cached activation factory (the property backing field) is managed by 'WindowsRuntimeObjectReference', which also takes
        // care of resolving a new activation factory when the cached one can't be used (ie. on a different context, or after its server died).
        if (iid is null)
        {
            writer.WriteLine($"""private static WindowsRuntimeObjectReference {objRefName} => WindowsRuntimeObjectReference.GetActivationFactory(ref field, "{runtimeClassFullName}");""");
        }
        else
        {
            writer.WriteLine($"""private static WindowsRuntimeObjectReference {objRefName} => WindowsRuntimeObjectReference.GetActivationFactory(ref field, "{runtimeClassFullName}", {iid});""");
        }
    }

    /// <summary>
    /// Writes a projected runtime class.
    /// </summary>
    public static void WriteClass(IndentedTextWriter writer, ProjectionEmitContext context, TypeDefinition type)
    {
        if (context.Settings.Component)
        {
            return;
        }

        if (type.IsStatic)
        {
            WriteStaticClass(writer, context, type);
            return;
        }

        // Tracks the highest platform seen within this class to suppress redundant
        // [SupportedOSPlatform(...)] emissions across interface boundaries.
        using (context.EnterPlatformSuppressionScope(string.Empty))
        {
            WriteClassCore(writer, context, type);
        }
    }

    private static void WriteClassCore(IndentedTextWriter writer, ProjectionEmitContext context, TypeDefinition type)
    {
        string typeName = type.GetRawName();
        int gcPressure = GetGcPressureAmount(type);

        // Header attributes + class declaration as a single multiline template.
        IndentedTextWriterCallback metadataAttr = MetadataAttributeFactory.WriteWinRTMetadataAttribute(context, type);
        IndentedTextWriterCallback customAttrs = CustomAttributeFactory.WriteTypeCustomAttributes(context, type, true);
        IndentedTextWriterCallback comWrappersAttr = MetadataAttributeFactory.WriteComWrapperMarshallerAttribute(context, type);

        // are emitted as plain (non-partial) classes.
        string modifiers = type.IsStatic ? "static " : type.IsSealed ? "sealed " : "";
        IndentedTextWriterCallback name = TypedefNameWriter.WriteTypedefNameWithTypeParams(context, type, TypedefNameType.Projected, false);
        IndentedTextWriterCallback inheritance = InterfaceFactory.WriteTypeInheritance(context, type, false, true);
        writer.WriteLine();
        writer.WriteLine(isMultiline: true, $$"""
            {{metadataAttr}}
            {{customAttrs}}
            {{comWrappersAttr}}
            public {{modifiers}}class {{name}}{{inheritance}}
            """);
        using IndentedTextWriter.Block __classBlock = writer.WriteBlock();

        // ObjRef field definitions for each implemented interface.
        // These back the per-interface dispatch in instance methods/properties and the
        // IWindowsRuntimeInterface<T>.GetInterface() implementations.
        ObjRefNameGenerator.WriteClassObjRefDefinitions(writer, context, type);

        // Constructor: WindowsRuntimeObjectReference-based constructor (RCW-like)
        if (!context.Settings.ReferenceProjection)
        {
            string ctorAccess = type.IsSealed ? "internal" : "protected internal";

            // For unsealed classes, the default interface objref needs to be initialized only
            // when GetType() matches the projected class exactly (derived classes have their own
            // default interface). The init; accessor on _objRef_<DefaultIface> allows this set.
            // 'GC.AddMemoryPressure' is emitted for any class with non-zero [GcPressure].
            void WriteCtorBody(IndentedTextWriter writer)
            {
                if (!type.IsSealed)
                {
                    ITypeDefOrRef? defaultIface = type.GetDefaultInterface();

                    if (defaultIface is not null)
                    {
                        string defaultObjRefName = ObjRefNameGenerator.GetObjRefName(context, defaultIface);

                        writer.WriteLine(isMultiline: true, $$"""
                            if (GetType() == typeof({{typeName}}))
                            {
                                {{defaultObjRefName}} = NativeObjectReference;
                            }
                            """);
                    }
                }

                if (gcPressure > 0)
                {
                    writer.Write($"GC.AddMemoryPressure({gcPressure.ToString(CultureInfo.InvariantCulture)});");
                }
            }

            writer.WriteLine();
            writer.WriteLine(isMultiline: true, $$"""
                {{ctorAccess}} {{typeName}}(WindowsRuntimeObjectReference nativeObjectReference)
                : base(nativeObjectReference)
                {
                    {{WriteCtorBody}}
                }
                """);
        }
        else
        {
            // In ref mode, a synthetic non-public parameterless ctor is emitted in two situations:
            //
            //  1. To suppress the C# compiler's implicit public default constructor (which would expose
            //     an unintended API) when 'WriteAttributedTypes' emits no constructors at all.
            //  2. To give derived projected classes a base-chain target. A derived class's ref-mode ctor
            //     implicitly calls 'base()', but the real 'WindowsRuntimeObjectReference'-based base ctor
            //     is not emitted in ref mode, so an unsealed class must expose an accessible parameterless
            //     ctor unless it already emits a public one (a default '[Activatable]', or a factory /
            //     composable method with no user parameters).
            //
            // Sealed classes can never be a base, so they only need case 1; unsealed classes need a
            // parameterless ctor whenever they don't already emit one (which also covers case 1).
            // Both checks live in 'ConstructorFactory' so they stay in sync with what it actually emits
            // (in particular, they must agree on which factories and overloads are skipped as removed).
            if (type.IsSealed)
            {
                if (!ConstructorFactory.EmitsAnyConstructor(type, context.Cache))
                {
                    RefModeStubFactory.EmitSyntheticPrivateCtor(writer, typeName, isSealed: true);
                }
            }
            else if (!ConstructorFactory.EmitsParameterlessConstructor(type, context.Cache))
            {
                RefModeStubFactory.EmitSyntheticPrivateCtor(writer, typeName, isSealed: false);
            }
        }

        // Activator/composer constructors from [Activatable]/[Composable] factory interfaces.
        // write_static_members) BEFORE the override hooks and instance members.
        ConstructorFactory.WriteAttributedTypes(writer, context, type);

        // Static members from [Static] factory interfaces (e.g. GetForCurrentView), emitted
        // right after the attributed types to preserve the overall ordering.
        WriteStaticClassMembers(writer, context, type);

        // Conditional finalizer
        if (gcPressure > 0)
        {
            writer.WriteLine(isMultiline: true, $$"""
                ~{{typeName}}()
                {
                GC.RemoveMemoryPressure({{gcPressure.ToString(CultureInfo.InvariantCulture)}});
                }
                """);
        }

        // Class members from interfaces (instance methods, properties, events).
        // Override hooks (HasUnwrappableNativeObjectReference and IsOverridableInterface) must
        // be emitted BEFORE the public members.
        if (!context.Settings.ReferenceProjection)
        {
            string unwrappable = type.IsSealed ? "true" : $"GetType() == typeof({typeName});";

            List<string> overridableClauses = [];
            foreach (InterfaceImplementation impl in type.Interfaces)
            {
                if (!impl.IsOverridable())
                {
                    continue;
                }

                ITypeDefOrRef? implRef = impl.Interface;

                if (implRef is null)
                {
                    continue;
                }

                IndentedTextWriterCallback iid = ObjRefNameGenerator.WriteIidExpression(context, implRef);
                overridableClauses.Add($"{iid.Format()} == iid");
            }

            // base call when type has a non-object base class
            bool hasBaseClass = type.HasNonObjectBaseType();

            if (hasBaseClass)
            {
                overridableClauses.Add("base.IsOverridableInterface(in iid)");
            }

            string overridableExpr = overridableClauses.Count == 0
                ? "false"
                : string.Join(" || ", overridableClauses);

            writer.WriteLine();
            writer.WriteLine(isMultiline: true, $$"""
                protected override bool HasUnwrappableNativeObjectReference => {{unwrappable}}{{(type.IsSealed ? ";" : "")}}

                protected override bool IsOverridableInterface(in Guid iid) => {{overridableExpr}};
                """);
        }

        ClassMembersFactory.WriteClassMembers(writer, context, type);
    }
}
