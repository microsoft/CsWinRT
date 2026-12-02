// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Generator
{
    public static class Helper
    {
        public static Guid EncodeGuid(byte[] data)
        {
            if (BitConverter.IsLittleEndian)
            {
                // swap bytes of int a
                byte t = data[0];
                data[0] = data[3];
                data[3] = t;
                t = data[1];
                data[1] = data[2];
                data[2] = t;
                // swap bytes of short b
                t = data[4];
                data[4] = data[5];
                data[5] = t;
                // swap bytes of short c and encode rfc time/version field
                t = data[6];
                data[6] = data[7];
                data[7] = (byte)((t & 0x0f) | (5 << 4));
                // encode rfc clock/reserved field
                data[8] = (byte)((data[8] & 0x3f) | 0x80);
            }
            return new Guid(data.Take(16).ToArray());
        }
    }

    class AttributeDataComparer : IEqualityComparer<AttributeData>
    {
        public bool Equals(AttributeData x, AttributeData y)
        {
            return string.CompareOrdinal(x.ToString(), y.ToString()) == 0;
        }

        public int GetHashCode(AttributeData obj)
        {
            return obj.ToString().GetHashCode();
        }
    }

    static class GeneratorExecutionContextHelper
    {
        public static string GetAssemblyName(this GeneratorExecutionContext context)
        {
            context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.AssemblyName", out var assemblyName);
            return assemblyName;
        }

        public static string GetAssemblyVersion(this GeneratorExecutionContext context)
        {
            context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.AssemblyVersion", out var assemblyVersion);
            return assemblyVersion;
        }

        [SuppressMessage("MicrosoftCodeAnalysisCorrectness", "RS1035", Justification = "We need to do file IO to invoke the 'cswinrt' tool.")]
        public static string GetGeneratedFilesDir(this GeneratorExecutionContext context)
        {
            context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.CsWinRTGeneratedFilesDir", out var generatedFilesDir);
            Directory.CreateDirectory(generatedFilesDir);
            return generatedFilesDir;
        }

        public static string GetCsWinRTExeTFM(this GeneratorExecutionContext context)
        {
            context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.CsWinRTExeTFM", out var csWinRTExeTFM);
            return csWinRTExeTFM;
        }

        public static bool IsNet7OrGreater(this GeneratorExecutionContext context)
        {
            string tfm = context.GetCsWinRTExeTFM();
            return tfm.StartsWith("net7.0") || tfm.StartsWith("net8.0") || tfm.StartsWith("net9.0");
        }

        public static bool IsCsWinRTComponent(this GeneratorExecutionContext context)
        {
            if (context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.CsWinRTComponent", out var isCsWinRTComponentStr))
            {
                return bool.TryParse(isCsWinRTComponentStr, out var isCsWinRTComponent) && isCsWinRTComponent;
            }

            return false;
        }

        public static bool IsCsWinRTComponent(this AnalyzerConfigOptionsProvider provider)
        {
            if (provider.GlobalOptions.TryGetValue("build_property.CsWinRTComponent", out var isCsWinRTComponentStr))
            {
                return bool.TryParse(isCsWinRTComponentStr, out var isCsWinRTComponent) && isCsWinRTComponent;
            }
            
            return false;
        }

        public static bool IsCsWinRTAotOptimizerEnabled(this AnalyzerConfigOptionsProvider provider)
        {
            if (provider.GlobalOptions.TryGetValue("build_property.CsWinRTAotOptimizerEnabled", out var isCsWinRTAotOptimizerEnabledStr))
            {
                return (bool.TryParse(isCsWinRTAotOptimizerEnabledStr, out var isCsWinRTAotOptimizerEnabled) && isCsWinRTAotOptimizerEnabled) ||
                    string.Equals(isCsWinRTAotOptimizerEnabledStr, "OptIn", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(isCsWinRTAotOptimizerEnabledStr, "Auto", StringComparison.OrdinalIgnoreCase);
            }

            return false;
        }

        private enum CsWinRTAotOptimizerMode
        {
            Disabled = 0,
            OptIn = 1,
            Auto = 2,
            Default = 3,
        }

        public static bool IsCsWinRTAotOptimizerInAutoMode(AnalyzerConfigOptionsProvider provider, Compilation compilation)
        {
            var mode = GetMode(provider);

            if (mode == CsWinRTAotOptimizerMode.Default)
            {
                // If mode is default and this is a WinUI or UWP project, which we detect by using the Button type as a marker,
                // then AOT optimizer is running in auto mode because in both projects the main API boundary is WinRT.
                // For CsWinRT components, we also run by default in auto mode.
                return provider.IsCsWinRTComponent() ||
                       compilation.GetTypeByMetadataName("Microsoft.UI.Xaml.Controls.Button") is not null ||
                       compilation.GetTypeByMetadataName("Windows.UI.Xaml.Controls.Button") is not null ||
                       // If warning level was explicitly set to 2 without a mode set,
                       // we don't want to change the behavior of those projects who were
                       // relying on it running. If they set the mode, then the mode would
                       // be respected.
                       provider.GetCsWinRTAotWarningLevel() >= 2;
            }

            // If mode is not the default, check if it is set explicitly to Auto.
            return mode == CsWinRTAotOptimizerMode.Auto;

            static CsWinRTAotOptimizerMode GetMode(AnalyzerConfigOptionsProvider provider)
            {
                if (provider.GlobalOptions.TryGetValue("build_property.CsWinRTAotOptimizerEnabled", out var isCsWinRTAotOptimizerEnabledStr))
                {
                    if (string.Equals(isCsWinRTAotOptimizerEnabledStr, "OptIn", StringComparison.OrdinalIgnoreCase))
                    {
                        return CsWinRTAotOptimizerMode.OptIn;
                    }

                    if (string.Equals(isCsWinRTAotOptimizerEnabledStr, "Auto", StringComparison.OrdinalIgnoreCase))
                    {
                        return CsWinRTAotOptimizerMode.Auto;
                    }

                    if (bool.TryParse(isCsWinRTAotOptimizerEnabledStr, out var isCsWinRTAotOptimizerEnabled) && isCsWinRTAotOptimizerEnabled)
                    {
                        return CsWinRTAotOptimizerMode.Default;
                    }
                }

                return CsWinRTAotOptimizerMode.Disabled;
            }
        }

        public static bool GetCsWinRTRcwFactoryFallbackGeneratorForceOptIn(this AnalyzerConfigOptionsProvider provider)
        {
            if (provider.GlobalOptions.TryGetValue("build_property.CsWinRTRcwFactoryFallbackGeneratorForceOptIn", out var csWinRTRcwFactoryFallbackGeneratorForceOptIn))
            {
                return bool.TryParse(csWinRTRcwFactoryFallbackGeneratorForceOptIn, out var isCsWinRTRcwFactoryFallbackGeneratorForceOptIn) && isCsWinRTRcwFactoryFallbackGeneratorForceOptIn;
            }

            return false;
        }

        public static bool GetCsWinRTMergeReferencedActivationFactories(this AnalyzerConfigOptionsProvider provider)
        {
            if (provider.GlobalOptions.TryGetValue("build_property.CsWinRTMergeReferencedActivationFactories", out var csWinRTMergeReferencedActivationFactories))
            {
                return bool.TryParse(csWinRTMergeReferencedActivationFactories, out var isCsWinRTMergeReferencedActivationFactories) && isCsWinRTMergeReferencedActivationFactories;
            }

            return false;
        }

        public static bool GetCsWinRTRcwFactoryFallbackGeneratorForceOptOut(this AnalyzerConfigOptionsProvider provider)
        {
            if (provider.GlobalOptions.TryGetValue("build_property.CsWinRTRcwFactoryFallbackGeneratorForceOptOut", out var csWinRTRcwFactoryFallbackGeneratorForceOptOut))
            {
                return bool.TryParse(csWinRTRcwFactoryFallbackGeneratorForceOptOut, out var isCsWinRTRcwFactoryFallbackGeneratorForceOptOut) && isCsWinRTRcwFactoryFallbackGeneratorForceOptOut;
            }

            return false;
        }

        public static bool IsCsWinRTCcwLookupTableGeneratorEnabled(this AnalyzerConfigOptionsProvider provider)
        {
            if (provider.GlobalOptions.TryGetValue("build_property.CsWinRTCcwLookupTableGeneratorEnabled", out var csWinRTCcwLookupTableGeneratorEnabled))
            {
                return bool.TryParse(csWinRTCcwLookupTableGeneratorEnabled, out var isCsWinRTCcwLookupTableGeneratorEnabled) && isCsWinRTCcwLookupTableGeneratorEnabled;
            }

            return false;
        }

        public static bool GetCsWinRTUseWindowsUIXamlProjections(this AnalyzerConfigOptionsProvider provider)
        {
            if (provider.GlobalOptions.TryGetValue("build_property.CsWinRTUseWindowsUIXamlProjections", out var csWinRTUseWindowsUIXamlProjections))
            {
                return bool.TryParse(csWinRTUseWindowsUIXamlProjections, out var isCsWinRTUseWindowsUIXamlProjectionsEnabled) && isCsWinRTUseWindowsUIXamlProjectionsEnabled;
            }

            return false;
        }

        public static bool GetEnableAotAnalyzer(this AnalyzerConfigOptionsProvider provider)
        {
            if (provider.GlobalOptions.TryGetValue("build_property.EnableAotAnalyzer", out var enableAotAnalyzer))
            {
                return bool.TryParse(enableAotAnalyzer, out var isAotAnalyzerEnabled) && isAotAnalyzerEnabled;
            }

            return false;
        }

        public static int GetCsWinRTAotWarningLevel(this AnalyzerConfigOptionsProvider provider)
        {
            if (provider.GlobalOptions.TryGetValue("build_property.CsWinRTAotWarningLevel", out var csWinRTAotWarningLevelStr) &&
                int.TryParse(csWinRTAotWarningLevelStr, out var csWinRTAotWarningLevel))
            {
                return csWinRTAotWarningLevel;
            }

            return 0;
        }

        /// <summary>
        /// Returns the set of fully qualified interface names which should be ignored when determining whether
        /// to report the AOT compatibility warning (CsWinRT1028) for non-partial classes. When a class only
        /// implements WinRT interfaces present in this set (such as the custom mapped <see cref="System.IDisposable"/>),
        /// the warning is suppressed. Classes still get vtables generated for these interfaces when marked partial.
        /// </summary>
        /// <param name="options">The <see cref="AnalyzerConfigOptions"/> to read the configuration from.</param>
        /// <returns>The set of fully qualified interface names to ignore for the warning.</returns>
        /// <remarks>
        /// The list is configured via the 'cswinrt_aot_warning_suppressed_interfaces' .editorconfig option as a
        /// comma separated list of fully qualified type names. Note that ';' cannot be used as a separator since
        /// .editorconfig treats it (and '#') as a comment character. Because it is read from the .editorconfig
        /// options of the syntax tree the type is declared in, it can be scoped to specific folders or files using
        /// .editorconfig sections.
        /// </remarks>
        public static ImmutableHashSet<string> GetCsWinRTAotWarningSuppressedInterfaces(this AnalyzerConfigOptions options)
        {
            if (options.TryGetValue("cswinrt_aot_warning_suppressed_interfaces", out var suppressedInterfacesStr) &&
                !string.IsNullOrWhiteSpace(suppressedInterfacesStr))
            {
                var builder = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
                foreach (var suppressedInterface in suppressedInterfacesStr.Split(new[] { ',', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    // Normalize away any 'global::' prefix so the value can be compared against the display string
                    // of an interface symbol regardless of how the user specified it in the editorconfig.
                    var normalizedInterface = suppressedInterface.Trim();
                    if (normalizedInterface.StartsWith("global::", StringComparison.Ordinal))
                    {
                        normalizedInterface = normalizedInterface.Substring("global::".Length);
                    }

                    if (normalizedInterface.Length > 0)
                    {
                        builder.Add(normalizedInterface);
                    }
                }

                return builder.ToImmutable();
            }

            return ImmutableHashSet<string>.Empty;
        }

        public static bool ShouldGenerateWinMDOnly(this GeneratorExecutionContext context)
        {
            if (context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.CsWinRTGenerateWinMDOnly", out var CsWinRTGenerateWinMDOnlyStr))
            {
                return bool.TryParse(CsWinRTGenerateWinMDOnlyStr, out var CsWinRTGenerateWinMDOnly) && CsWinRTGenerateWinMDOnly;
            }

            return false;
        }

        /// <summary>
        /// Gets whether the <c>"CsWinRTAotExportsEnabled"</c> MSBuild property is defined.
        /// </summary>
        /// <param name="context">The input <see cref="GeneratorExecutionContext"/> value to use.</param>
        /// <returns>Whether the <c>"CsWinRTAotExportsEnabled"</c> MSBuild property is defined.</returns>
        public static bool ShouldGenerateWinRTNativeExports(this GeneratorExecutionContext context)
        {
            if (context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.CsWinRTAotExportsEnabled", out var isCsWinRTAotExportsEnabledStr))
            {
                return bool.TryParse(isCsWinRTAotExportsEnabledStr, out var isCsWinRTAotExportsEnabled) && isCsWinRTAotExportsEnabled;
            }

            return false;
        }

        public static string GetCsWinRTExe(this GeneratorExecutionContext context)
        {
            context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.CsWinRTExe", out var cswinrtExe);
            return cswinrtExe;
        }

        public static bool GetKeepGeneratedSources(this GeneratorExecutionContext context)
        {
            context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.CsWinRTKeepGeneratedSources", out var keepGeneratedSourcesStr);
            return keepGeneratedSourcesStr != null && bool.TryParse(keepGeneratedSourcesStr, out var keepGeneratedSources) && keepGeneratedSources;
        }

        public static string GetCsWinRTWindowsMetadata(this GeneratorExecutionContext context)
        {
            context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.CsWinRTWindowsMetadata", out var cswinrtWindowsMetadata);
            return cswinrtWindowsMetadata;
        }

        public static string GetCsWinRTDependentMetadata(this GeneratorExecutionContext context)
        {
            context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.CsWinRTAuthoringInputs", out var winmds);
            return winmds;
        }

        public static string GetWinmdOutputFile(this GeneratorExecutionContext context)
        {
            var fileName = context.GetAssemblyName();
            if (context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.CsWinRTWinMDOutputFile", out var ret))
            {
                fileName = ret!;
            }
            return Path.Combine(context.GetGeneratedFilesDir(), fileName + ".winmd");
        }

        public static bool GetCsWinRTMergeReferencedActivationFactories(this GeneratorExecutionContext context)
        {
            if (context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.CsWinRTMergeReferencedActivationFactories", out var csWinRTMergeReferencedActivationFactories))
            {
                return bool.TryParse(csWinRTMergeReferencedActivationFactories, out var isCsWinRTMergeReferencedActivationFactories) && isCsWinRTMergeReferencedActivationFactories;
            }

            return false;
        }

        public static bool GetCsWinRTGenerateOverridedClassNameActivationFactory(this GeneratorExecutionContext context)
        {
            if (context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.CsWinRTGenerateOverridedClassNameActivationFactory", out var csWinRTGenerateOverridedClassNameActivationFactory))
            {
                return bool.TryParse(csWinRTGenerateOverridedClassNameActivationFactory, out var isCsWinRTGenerateOverridedClassNameActivationFactory) && isCsWinRTGenerateOverridedClassNameActivationFactory;
            }

            return false;
        }

        public static bool GetCsWinRTGenerateManagedDllGetActivationFactory(this GeneratorExecutionContext context)
        {
            if (context.AnalyzerConfigOptions.GlobalOptions.TryGetValue("build_property.CsWinRTGenerateManagedDllGetActivationFactory", out var csWinRTGenerateManagedDllGetActivationFactory))
            {
                return bool.TryParse(csWinRTGenerateManagedDllGetActivationFactory, out var isCsWinRTGenerateManagedDllGetActivationFactory) && isCsWinRTGenerateManagedDllGetActivationFactory;
            }

            return false;
        }
    }

    static class GeneratorHelper
    {
        private static bool IsFundamentalType(ISymbol type)
        {
            if (type is INamedTypeSymbol namedTypeSymbol)
            {
                switch (namedTypeSymbol.SpecialType)
                {
                    case SpecialType.System_Boolean:
                    case SpecialType.System_String:
                    case SpecialType.System_Single:
                    case SpecialType.System_Double:
                    case SpecialType.System_UInt16:
                    case SpecialType.System_UInt32:
                    case SpecialType.System_UInt64:
                    case SpecialType.System_Int16:
                    case SpecialType.System_Int32:
                    case SpecialType.System_Int64:
                    case SpecialType.System_Char:
                    case SpecialType.System_Byte:
                    case SpecialType.System_Object:
                        return true; 
                }
            }

            return type.ToDisplayString() == "System.Guid";
        }

        /// <summary>
        /// Checks whether an assembly contains old projections.
        /// </summary>
        /// <param name="assemblySymbol">The assembly to inspect.</param>
        /// <returns>Whether <paramref name="assemblySymbol"/> contains old projections.</returns>
        public static bool IsOldProjectionAssembly(IAssemblySymbol assemblySymbol)
        {
            // We only care about assemblies that have some dependent assemblies
            if (assemblySymbol.Modules.First() is not { ReferencedAssemblies: { Length: > 0 } dependentAssemblies })
            {
                return false;
            }

            // Scan all dependent assemblies to look for CsWinRT with version < 2.0.8
            foreach (AssemblyIdentity assemblyIdentity in dependentAssemblies)
            {
                if (assemblyIdentity.Name == "WinRT.Runtime")
                {
                    return assemblyIdentity.Version < new Version(2, 0, 8) &&
                        assemblyIdentity.Version != new Version(0, 0, 0, 0);
                }
            }

            // This assembly is not a projection assembly
            return false;
        }

        public static bool IsOldCsWinRTExe(GeneratorExecutionContext context)
        {
            string cswinrtExe = context.GetCsWinRTExe();
            var cswinrtExeVersion = new Version(FileVersionInfo.GetVersionInfo(cswinrtExe).FileVersion);
            return cswinrtExeVersion < new Version(2, 1, 0) && cswinrtExeVersion != new Version(0, 0, 0, 0);
        }

        public static bool AllowUnsafe(Compilation compilation)
        {
            return compilation is CSharpCompilation csharpCompilation && csharpCompilation.Options.AllowUnsafe;
        }

        // Returns whether the class is marked with the GeneratedBindableCustomProperty attribute or not.
        public static bool IsGeneratedBindableCustomPropertyClass(Compilation compilation, ISymbol type)
        {
            var generatedBindableCustomPropertyAttribute = compilation.GetTypeByMetadataName("WinRT.GeneratedBindableCustomPropertyAttribute");
            return HasAttributeWithType(type, generatedBindableCustomPropertyAttribute);
        }

        // Returns whether it is a WinRT class or interface.
        // If the bool parameter is true, then custom mapped interfaces are also considered.
        // This function is similar to whether it is a WinRT type, but custom type mapped
        // classes are excluded given those are C# implemented classes such as string.
        public static Func<ISymbol, bool, bool> IsWinRTClassOrInterface(Compilation compilation, Func<ISymbol, TypeMapper, bool> isWinRTType, TypeMapper mapper)
        {
            var winrtRuntimeTypeAttribute = compilation.GetTypeByMetadataName("WinRT.WindowsRuntimeTypeAttribute");
            return IsWinRTClassOrInterfaceHelper;

            bool IsWinRTClassOrInterfaceHelper(ISymbol type, bool includeMappedInterfaces)
            {
                if (type is ITypeSymbol typeSymbol && typeSymbol.TypeKind == TypeKind.Interface)
                {
                    return isWinRTType(type, mapper);
                }

                return HasAttributeWithType(type, winrtRuntimeTypeAttribute);
            }
        }

        public static bool IsWinRTType(ISymbol type, TypeMapper mapper)
        {
            return IsWinRTType(type, null, mapper);
        }

        public static bool IsWinRTType(ISymbol type, Func<ISymbol, TypeMapper, bool> isAuthoringWinRTType, TypeMapper mapper)
        {
            bool isProjectedType = type.GetAttributes().
                Any(static attribute => string.CompareOrdinal(attribute.AttributeClass.Name, "WindowsRuntimeTypeAttribute") == 0) ||
                IsFundamentalType(type);

            if (!isProjectedType & type.ContainingNamespace != null)
            {
                string qualifiedTypeName = string.Join(".", type.ContainingNamespace.ToDisplayString(), type.MetadataName);
                isProjectedType = mapper.HasMappingForType(qualifiedTypeName);

                // Check if CsWinRT component projected type from another project.
                if (!isProjectedType)
                {
                    isProjectedType = type.ContainingAssembly.GetTypeByMetadataName(GetAuthoringMetadataTypeName(qualifiedTypeName)) != null;
                }
            }

            // Ensure all generic parameters are WinRT types.
            if (isProjectedType && type is INamedTypeSymbol namedType && namedType.IsGenericType && !namedType.IsDefinition)
            {
                isProjectedType = namedType.TypeArguments.All(t => 
                    IsWinRTType(t, isAuthoringWinRTType, mapper) || 
                    (isAuthoringWinRTType != null && isAuthoringWinRTType(t, mapper)));
            }

            return isProjectedType;
        }

        public static bool IsWinRTType(ISymbol type, ITypeSymbol winrtRuntimeTypeAttribute, TypeMapper mapper, bool isComponentProject, IAssemblySymbol currentAssembly)
        {
            if (IsFundamentalType(type))
            {
                return true;
            }

            if (isComponentProject &&
                // Make sure type is in component project.
                SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, currentAssembly) &&
                type is ITypeSymbol typeSymbol && typeSymbol.IsPubliclyAccessible())
            {
                // Authoring diagnostics will make sure all public types are valid WinRT types.
                return true;
            }

            bool isProjectedType = HasAttributeWithType(type, winrtRuntimeTypeAttribute);
            if (!isProjectedType & type.ContainingNamespace != null)
            {
                string qualifiedTypeName = string.Join(".", type.ContainingNamespace.ToDisplayString(), type.MetadataName);
                isProjectedType = mapper.HasMappingForType(qualifiedTypeName);

                // Check if CsWinRT component projected type from another project.
                if (!isProjectedType)
                {
                    isProjectedType = type.ContainingAssembly.GetTypeByMetadataName(GetAuthoringMetadataTypeName(qualifiedTypeName)) != null;
                }
            }

            // Ensure all generic parameters are WinRT types.
            if (isProjectedType && 
                type is INamedTypeSymbol namedType && 
                namedType.IsGenericType && 
                !namedType.IsDefinition)
            {
                isProjectedType = namedType.TypeArguments.All(t => IsWinRTType(t, winrtRuntimeTypeAttribute, mapper, isComponentProject, currentAssembly));
            }

            return isProjectedType;
        }

        public static bool IsWinRTTypeOrImplementsWinRTType(ISymbol type, ITypeSymbol winrtRuntimeTypeAttribute, TypeMapper mapper, bool isComponentProject, IAssemblySymbol currentAssembly)
        {
            if (IsWinRTType(type, winrtRuntimeTypeAttribute, mapper, isComponentProject, currentAssembly))
            {
                return true;
            }

            if (type is INamedTypeSymbol namedType && 
                namedType.AllInterfaces.Any(iface => IsWinRTType(iface, winrtRuntimeTypeAttribute, mapper, isComponentProject, currentAssembly)))
            {
                return true;
            }

            return false;
        }

        // Assuming a type is a WinRT type, this determines whether it is a WinRT type from custom type mappings.
        // i.e Whether it is a built-in type that is also a WinRT type.
        public static bool IsCustomMappedType(ISymbol type, TypeMapper mapper)
        {
            if (IsFundamentalType(type))
            {
                return true;
            }

            bool isCustomMappedType = false;
            if (type.ContainingNamespace != null)
            {
                isCustomMappedType = mapper.HasMappingForType(string.Join(".", type.ContainingNamespace.ToDisplayString(), type.MetadataName));
            }

            // Ensure all generic parameters are WinRT types.
            if (isCustomMappedType &&
                type is INamedTypeSymbol namedType &&
                namedType.IsGenericType &&
                !namedType.IsDefinition)
            {
                isCustomMappedType = namedType.TypeArguments.All(t => IsCustomMappedType(t, mapper));
            }

            return isCustomMappedType;
        }

        // Checks if the interface references any internal types (either the interface itself or within its generic types).
        public static bool IsInternalInterfaceFromReferences(INamedTypeSymbol iface, IAssemblySymbol currentAssembly)
        {
            if (iface.DeclaredAccessibility == Accessibility.Internal &&
                !SymbolEqualityComparer.Default.Equals(iface.ContainingAssembly, currentAssembly))
            {
                return true;
            }

            if (iface.IsGenericType)
            {
                // Making use of HashSet to avoid checking multiple times for same type and to avoid doing recursive calls.
                HashSet<ITypeSymbol> genericArgumentsToProcess = new(iface.TypeArguments, SymbolEqualityComparer.Default);
                HashSet<ITypeSymbol> visitedTypes = new(SymbolEqualityComparer.Default);
                while (genericArgumentsToProcess.Count != 0)
                {
                    var currentType = genericArgumentsToProcess.First();
                    visitedTypes.Add(currentType);
                    genericArgumentsToProcess.Remove(currentType);

                    if (currentType.DeclaredAccessibility == Accessibility.Internal &&
                        !SymbolEqualityComparer.Default.Equals(currentType.ContainingAssembly, currentAssembly))
                    {
                        return true;
                    }

                    if (currentType is INamedTypeSymbol currentNamedTypeSymbol)
                    {
                        if (currentNamedTypeSymbol.IsGenericType)
                        {
                            foreach (var typeArgument in currentNamedTypeSymbol.TypeArguments)
                            {
                                if (!visitedTypes.Contains(typeArgument))
                                {
                                    genericArgumentsToProcess.Add(typeArgument);
                                }
                            }
                        }
                    }
                }
            }

            return false;
        }

        // Checks whether the symbol references any generic that hasn't been instantiated
        // and is used by a WinRT interface. For instance, List<T> where T is a generic.
        // If the generic isn't used by any WinRT interface, this returns false as for
        // instance, we can still generate the vtable attribute for it.
        public static bool HasNonInstantiatedWinRTGeneric(ITypeSymbol symbol, TypeMapper mapper)
        {
            return symbol is INamedTypeSymbol namedType && 
                (IsArgumentTypeParameter(namedType) || 
                 (namedType.TypeArguments.Any(IsArgumentTypeParameter) && 
                  namedType.AllInterfaces.Any(iface => iface.TypeArguments.Any(IsArgumentTypeParameter) && 
                  // Checks if without the non-instantiated generic, whether it would be a WinRT type.
                  IsWinRTType(iface.OriginalDefinition, null, mapper))));

            static bool IsArgumentTypeParameter(ITypeSymbol argument)
            {
                return argument.TypeKind == TypeKind.TypeParameter;
            }
        }

        public static bool IsPartial(INamedTypeSymbol symbol)
        {
            bool isPartial = true;
            for (ITypeSymbol parent = symbol; parent is not null; parent = parent.ContainingType)
            {
                isPartial &= parent.DeclaringSyntaxReferences.Any(
                    static syntax => syntax.GetSyntax() is BaseTypeDeclarationSyntax declaration &&
                    declaration.Modifiers.Any(SyntaxKind.PartialKeyword));
            }
            return isPartial;
        }

        public static bool IsPartial(TypeDeclarationSyntax node)
        {
            bool isPartial = true;
            for (TypeDeclarationSyntax parent = node; parent is not null; parent = parent.Parent as TypeDeclarationSyntax)
            {
                isPartial &= parent.Modifiers.Any(static m => m.IsKind(SyntaxKind.PartialKeyword));
            }
            return isPartial;
        }

        public static bool HasPrivateclass(ITypeSymbol symbol)
        {
            return symbol is INamedTypeSymbol namedType &&
                (namedType.DeclaredAccessibility == Accessibility.Private ||
                 namedType.TypeArguments.Any(static argument => argument.DeclaredAccessibility == Accessibility.Private));
        }

        public static bool HasWinRTExposedTypeAttribute(ISymbol type, Compilation compilation)
        {
            var attributeType = compilation.GetTypeByMetadataName("WinRT.WinRTExposedTypeAttribute");
            return attributeType is not null && HasAttributeWithType(type, attributeType);
        }

        public static bool HasWinRTRuntimeClassNameAttribute(ISymbol type, Compilation compilation)
        {
            var winrtRuntimeClassNameAttribute = compilation.GetTypeByMetadataName("WinRT.WinRTRuntimeClassNameAttribute");
            if (winrtRuntimeClassNameAttribute is null)
            {
                return false;
            }

            return HasAttributeWithType(type, winrtRuntimeClassNameAttribute);
        }

        public static bool IsWinRTType(MemberDeclarationSyntax node)
        {
            bool isProjectedType = node.AttributeLists.SelectMany(static list => list.Attributes).
                Any(static attribute => string.CompareOrdinal(attribute.Name.NormalizeWhitespace().ToFullString(), "global::WinRT.WindowsRuntimeType") == 0);
            return isProjectedType;
        }

        public static bool HasBindableCustomPropertyAttribute(MemberDeclarationSyntax node)
        {
            return node.AttributeLists.SelectMany(static list => list.Attributes).Any(IsBindableCustomPropertyAttribute);

            // Check based on identifier name if this is the GeneratedBindableCustomProperty attribute.
            // Technically this can be a different namespace, but we will confirm later once
            // we have access to the semantic model.
            static bool IsBindableCustomPropertyAttribute(AttributeSyntax attribute)
            {
                var nameSyntax = attribute.Name;
                if (nameSyntax is QualifiedNameSyntax qualifiedName)
                {
                    // Right would have the attribute while left is the namespace.
                    nameSyntax = qualifiedName.Right;
                }

                return nameSyntax is IdentifierNameSyntax name &&
                       (name.Identifier.ValueText == "GeneratedBindableCustomProperty" ||
                        name.Identifier.ValueText == "GeneratedBindableCustomPropertyAttribute");
            }
        }

        /// <summary>
        /// Checks whether or not a given symbol has an attribute with the specified type.
        /// </summary>
        /// <param name="symbol">The input <see cref="ISymbol"/> instance to check.</param>
        /// <param name="attributeTypeSymbol">The <see cref="ITypeSymbol"/> instance for the attribute type to look for.</param>
        /// <returns>Whether or not <paramref name="symbol"/> has an attribute with the specified type.</returns>
        public static bool HasAttributeWithType(ISymbol symbol, ITypeSymbol attributeTypeSymbol)
        {
            foreach (AttributeData attribute in symbol.GetAttributes())
            {
                if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeTypeSymbol))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Checks whether or not a given symbol has an attribute with any types in a given sequence.
        /// </summary>
        /// <param name="symbol">The input <see cref="ISymbol"/> instance to check.</param>
        /// <param name="attributeTypeSymbols">The <see cref="INamedTypeSymbol"/> instances for the attributes type to look for.</param>
        /// <returns>Whether or not <paramref name="symbol"/> has an attribute with any of the specified types.</returns>
        public static bool HasAttributeWithAnyType(ISymbol symbol, ImmutableArray<INamedTypeSymbol> attributeTypeSymbols)
        {
            foreach (AttributeData attribute in symbol.GetAttributes())
            {
                if (attributeTypeSymbols.Contains(attribute.AttributeClass, SymbolEqualityComparer.Default))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Checks whether a symbol is annotated with <c>[WinRTExposedType(typeof(WinRTManagedOnlyTypeDetails))]</c>.
        /// </summary>
        public static bool IsManagedOnlyType(ISymbol symbol, ITypeSymbol winrtExposedTypeAttribute, ITypeSymbol winrtManagedOnlyTypeDetails)
        {
            foreach (AttributeData attribute in symbol.GetAttributes())
            {
                if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, winrtExposedTypeAttribute))
                {
                    if (attribute.ConstructorArguments is [{ Kind: TypedConstantKind.Type, Value: ITypeSymbol exposedTypeDetails }] &&
                        SymbolEqualityComparer.Default.Equals(exposedTypeDetails, winrtManagedOnlyTypeDetails))
                    {
                        return true;
                    }

                    // A type can have just one [WinRTExposedType] attribute. If the details are not WinRTManagedOnlyTypeDetails,
                    // we can immediatley stop here and avoid checking all remaining attributes, as we couldn't possibly match.
                    return false;
                }
            }

            return false;
        }

        public static Func<ISymbol, TypeMapper, bool> IsWinRTType(Compilation compilation, bool isComponentProject)
        {
            var winrtTypeAttribute = compilation.GetTypeByMetadataName("WinRT.WindowsRuntimeTypeAttribute");
            return IsWinRTTypeHelper;

            bool IsWinRTTypeHelper(ISymbol type, TypeMapper typeMapper)
            {
                return IsWinRTType(type, winrtTypeAttribute, typeMapper, isComponentProject, compilation.Assembly);
            }
        }

        public static Func<ISymbol, bool> IsManagedOnlyType(Compilation compilation)
        {
            var winrtExposedTypeAttribute = compilation.GetTypeByMetadataName("WinRT.WinRTExposedTypeAttribute");
            var winrtManagedOnlyTypeDetails = compilation.GetTypeByMetadataName("WinRT.WinRTManagedOnlyTypeDetails");

            return IsManagedOnlyTypeHelper;

            bool IsManagedOnlyTypeHelper(ISymbol type)
            {
                return IsManagedOnlyType(type, winrtExposedTypeAttribute, winrtManagedOnlyTypeDetails);
            }
        }

        private static string GetAbiTypeForFundamentalType(ISymbol type)
        {
            if (type is INamedTypeSymbol namedTypeSymbol)
            {
                switch (namedTypeSymbol.SpecialType)
                {
                    case SpecialType.System_Boolean:
                        return "byte";
                    case SpecialType.System_String:
                        return "IntPtr";
                    case SpecialType.System_Char:
                        return "ushort";
                    case SpecialType.System_Object:
                        return "IntPtr";
                    case SpecialType.System_Single:
                    case SpecialType.System_Double:
                    case SpecialType.System_UInt16:
                    case SpecialType.System_UInt32:
                    case SpecialType.System_UInt64:
                    case SpecialType.System_Int16:
                    case SpecialType.System_Int32:
                    case SpecialType.System_Int64:
                    case SpecialType.System_Byte:
                        return type.ToDisplayString();
                }
            }

            return type.ToDisplayString();
        }

        public static bool IsBlittableValueType(ITypeSymbol type, TypeMapper typeMapper)
        {
            if (!type.IsValueType)
            {
                return false;
            }

            if (type.SpecialType != SpecialType.None)
            {
                switch (type.SpecialType)
                {
                    case SpecialType.System_Single:
                    case SpecialType.System_Double:
                    case SpecialType.System_UInt16:
                    case SpecialType.System_UInt32:
                    case SpecialType.System_UInt64:
                    case SpecialType.System_Int16:
                    case SpecialType.System_Int32:
                    case SpecialType.System_Int64:
                    case SpecialType.System_Byte:
                    case SpecialType.System_SByte:
                    case SpecialType.System_IntPtr:
                    case SpecialType.System_UIntPtr:
                        return true;
                    default:
                        return false;
                }
            }

            if (type.ContainingNamespace != null)
            {
                string customTypeMapKey = string.Join(".", type.ContainingNamespace.ToDisplayString(), type.MetadataName);
                if (typeMapper.HasMappingForType(customTypeMapKey))
                {
                    return typeMapper.GetMappedType(customTypeMapKey).IsBlittable();
                }
            }

            if (type.TypeKind == TypeKind.Enum)
            {
                return true;
            }
            
            if (type.TypeKind == TypeKind.Struct)
            {
                foreach (var typeMember in type.GetMembers())
                {
                    if (typeMember is IFieldSymbol field &&
                        !field.IsStatic &&
                        !IsBlittableValueType(field.Type, typeMapper))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        public static string GetAbiType(ITypeSymbol type, TypeMapper mapper)
        {
            if (IsFundamentalType(type))
            {
                return GetAbiTypeForFundamentalType(type);
            }

            var typeStr = type.ToDisplayString();
            if (typeStr == "System.Type")
            {
                return "ABI.System.Type";
            }
            else if (typeStr.StartsWith("System.Collections.Generic.KeyValuePair<"))
            {
                return "IntPtr";
            }
            else if (typeStr == "System.Exception")
            {
                return "ABI.System.Exception";
            }

            if (type.IsValueType && !type.NullableAnnotation.HasFlag(NullableAnnotation.Annotated))
            {
                string customTypeMapKey = string.Join(".", type.ContainingNamespace.ToDisplayString(), type.MetadataName);
                if (mapper.HasMappingForType(customTypeMapKey))
                {
                    string prefix = mapper.GetMappedType(customTypeMapKey).IsBlittable() ? "" : "ABI.";
                    return prefix + typeStr;
                }

                if (!IsBlittableValueType(type, mapper))
                {
                    var winrtHelperAttribute = type.GetAttributes().
                        Where(static attribute => string.CompareOrdinal(attribute.AttributeClass.Name, "WindowsRuntimeHelperTypeAttribute") == 0).
                        FirstOrDefault();
                    if (winrtHelperAttribute != null &&
                        winrtHelperAttribute.ConstructorArguments.Any())
                    {
                        return winrtHelperAttribute.ConstructorArguments[0].Value.ToString();
                    }
                    // Handling authoring scenario where Impl type has the attributes and
                    // if the current component is the one being authored, it may not be
                    // generated yet to check given it is the same compilation.
                    else
                    {
                        return "ABI." + typeStr;
                    }
                }
                else
                {
                    return typeStr;
                }
            }

            return "IntPtr";
        }

        public static string GetMarshalerClass(string type, string abiType, TypeKind kind, bool isArray, bool useGenericMarshaler = false)
        {
            if (type == "System.String" || type == "string")
            {
                return "MarshalString";
            }
            else if (type == "System.Type" || type == "Type")
            {
                if (isArray)
                {
                    return "MarshalNonBlittable<global::System.Type>";
                }
                else
                {
                    return "global::ABI.System.Type";
                }
            }
            else if (type == "System.Exception" || type == "Exception")
            {
                if (isArray)
                {
                    return "MarshalNonBlittable<global::System.Exception>";
                }
                else
                {
                    return "global::ABI.System.Exception";
                }
            }
            else if (type == "System.Object" || type == "object")
            {
                return "MarshalInspectable<object>";
            }
            else if (type.StartsWith("System.Collections.Generic.KeyValuePair<"))
            {
                return $$"""MarshalInterface<{{type}}>""";
            }
            else if (kind == TypeKind.Enum)
            {
                if (isArray)
                {
                    return $$"""MarshalBlittable<{{type}}>""";
                }
                else
                {
                    return "";
                }
            }
            else if (kind == TypeKind.Struct)
            {
                if (type == abiType)
                {
                    if (isArray)
                    {
                        return $$"""MarshalBlittable<{{type}}>""";
                    }
                    else
                    {
                        return "";
                    }
                }
                else
                {
                    if (isArray)
                    {
                        return $$"""MarshalNonBlittable<{{type}}>""";
                    }
                    else
                    {
                        return "global::ABI." + type;
                    }
                }
            }
            else if (kind == TypeKind.Interface)
            {
                return $$"""MarshalInterface<{{type}}>""";
            }
            else if (kind == TypeKind.Class || kind == TypeKind.Delegate)
            {
                return useGenericMarshaler ? "MarshalInspectable<object>" : "global::ABI." + type;
            }

            throw new ArgumentException();
        }

        public static string GetFromAbiMarshaler(GenericParameter genericParameter, string arg)
        {
            return GetFromAbiMarshaler(
                genericParameter.ProjectedType, 
                genericParameter.AbiType, 
                genericParameter.TypeKind,
                arg);
        }

        public static string GetFromAbiMarshaler(string type, string abiType, TypeKind kind, string arg)
        {
            string marshalerType = GetMarshalerClass(type, abiType, kind, false);
            if (kind == TypeKind.Enum || (kind == TypeKind.Struct && type == abiType))
            {
                return arg;
            }
            else if (type == "bool")
            {
                return $$"""({{arg}} != 0)""";
            }
            else if (type == "char")
            {
                return $$"""(char){{arg}}""";
            }
            else
            {
                return $$"""{{marshalerType}}.FromAbi({{arg}})""";
            }
        }

        public static string GetFromManagedMarshaler(GenericParameter genericParameter, string arg)
        {
            return GetFromManagedMarshaler(
                genericParameter.ProjectedType,
                genericParameter.AbiType,
                genericParameter.TypeKind,
                arg);
        }

        public static string GetFromManagedMarshaler(string type, string abiType, TypeKind kind, string arg)
        {
            string marshalerType = GetMarshalerClass(type, abiType, kind, false);
            if (kind == TypeKind.Enum || (kind == TypeKind.Struct && type == abiType))
            {
                return arg;
            }
            else if (type == "bool")
            {
                return $$"""(byte)({{arg}} ? 1 : 0)""";
            }
            else if (type == "char")
            {
                return $$"""(ushort){{arg}}""";
            }
            else
            {
                return $$"""{{marshalerType}}.FromManaged({{arg}})""";
            }
        }

        public static string GetCopyManagedArrayMarshaler(string type, string abiType, TypeKind kind, TypeFlags typeFlags)
        {
            if (kind == TypeKind.Class || kind == TypeKind.Delegate)
            {
                if (type is "System.String" || type is "string") return "global::WinRT.MarshalString";
                if (type is "System.Type") return "global::ABI.System.Type";
                if (type is "System.Object" || type is "object") return "global::WinRT.MarshalInspectable<object>";

                if (typeFlags.HasFlag(TypeFlags.Exception))
                {
                    return "global::WinRT.MarshalNonBlittable<Exception>";
                }

                // Handles all other classes and delegate types
                return $"global::WinRT.MarshalGenericHelper<{type}>";
            }
            else
            {
                return GetMarshalerClass(type, abiType, kind, true);
            }
        }

        public static string GetCreateMarshaler(GenericParameter genericParameter, string arg)
        {
            return GetCreateMarshaler(
                genericParameter.ProjectedType,
                genericParameter.AbiType,
                genericParameter.TypeKind,
                arg);
        }

        public static string GetCreateMarshaler(string type, string abiType, TypeKind kind, string arg)
        {
            if (kind == TypeKind.Enum || (kind == TypeKind.Struct && type == abiType) ||
                type == "bool" ||
                type == "char")
            {
                return "";
            }
            else if (type == "System.String" || type == "string")
            {
                // TODO: Consider switching to pinning
                return $$"""__{{arg}} = MarshalString.CreateMarshaler({{arg}});""";
            }
            else if (kind == TypeKind.Struct)
            {
                string marshalerClass = GetMarshalerClass(type, abiType, kind, false);
                return $$"""__{{arg}} = {{marshalerClass}}.CreateMarshaler({{arg}});""";
            }
            else
            {
                string marshalerClass = GetMarshalerClass(type, abiType, kind, false);
                return $$"""__{{arg}} = {{marshalerClass}}.CreateMarshaler2({{arg}});""";
            }
        }

        public static string GetDisposeMarshaler(GenericParameter genericParameter, string arg)
        {
            return GetDisposeMarshaler(
                genericParameter.ProjectedType,
                genericParameter.AbiType,
                genericParameter.TypeKind,
                arg);
        }

        public static string GetDisposeMarshaler(string type, string abiType, TypeKind kind, string arg)
        {
            if (kind == TypeKind.Enum || (kind == TypeKind.Struct && type == abiType) ||
                type == "bool" ||
                type == "char")
            {
                return "";
            }
            else
            {
                string marshalerClass = GetMarshalerClass(type, abiType, kind, false, true);
                return $$"""{{marshalerClass}}.DisposeMarshaler(__{{arg}});""";
            }
        }

        public static string GetAbiFromMarshaler(GenericParameter genericParameter, string arg)
        {
            return GetAbiFromMarshaler(
                genericParameter.ProjectedType,
                genericParameter.AbiType,
                genericParameter.TypeKind,
                arg);
        }

        public static string GetAbiFromMarshaler(string type, string abiType, TypeKind kind, string arg)
        {
            if (kind == TypeKind.Enum || (kind == TypeKind.Struct && type == abiType))
            {
                return arg;
            }
            else if (type == "bool")
            {
                return $"(byte){arg}";
            }
            else if (type == "char")
            {
                return $"(ushort){arg}";
            }
            else
            {
                string marshalerClass = GetMarshalerClass(type, abiType, kind, false, true);
                return $"{marshalerClass}.GetAbi(__{arg})";
            }
        }

        public static string GetMarshalerDeclaration(GenericParameter genericParameter, string arg)
        {
            return GetMarshalerDeclaration(
                genericParameter.ProjectedType,
                genericParameter.AbiType,
                genericParameter.TypeKind,
                arg);
        }

        public static string GetMarshalerDeclaration(string type, string abiType, TypeKind kind, string arg)
        {
            if (kind == TypeKind.Enum || (kind == TypeKind.Struct && type == abiType) ||
                type == "bool" ||
                type == "char")
            {
                return "";
            }
            else if (kind == TypeKind.Struct)
            {
                return $"{GetAbiMarshalerType(type, abiType, kind, false)}.Marshaler __{arg} = default;";
            }
            else
            {
                return $"{GetAbiMarshalerType(type, abiType, kind, false)} __{arg} = default;";
            }
        }

        public static string GetAbiMarshalerType(string type, string abiType, TypeKind kind, bool isArray)
        {
            if (type == "System.String" || type == "string")
            {
                return isArray ? "MarshalString.MarshalerArray" : "MarshalString";
            }
            else if (type == "System.Type" || type == "Type")
            {
                if (isArray)
                {
                    return "MarshalNonBlittable<global::System.Type>.MarshalerArray";
                }
                else
                {
                    return "global::ABI.System.Type.Marshaler";
                }
            }
            else if (type.StartsWith("System.Collections.Generic.KeyValuePair<"))
            {
                return isArray ? $$"""MarshalInterfaceHelper<{{type}}>.MarshalerArray""" : "ObjectReferenceValue";
            }
            else if (kind == TypeKind.Enum)
            {
                return isArray ? $$"""MarshalBlittable<{{type}}>.MarshalerArray""" : type;
            }
            else if (kind == TypeKind.Struct)
            {
                if (type == abiType)
                {
                    return isArray ? $$"""MarshalBlittable<{{type}}>.MarshalerArray""" : type;
                }
                else
                {
                    return isArray ? $$"""MarshalNonBlittable<{{type}}>.MarshalerArray""" : "ABI." + type;
                }
            }
            else if (type == "System.Object" || type == "object" || kind == TypeKind.Class || kind == TypeKind.Interface || kind == TypeKind.Delegate)
            {
                return isArray ? $$"""MarshalInterfaceHelper<{{type}}>.MarshalerArray""" : "ObjectReferenceValue";
            }

            throw new ArgumentException();
        }

        public static string EscapeAssemblyNameForIdentifier(string typeName)
        {
            if (string.IsNullOrEmpty(typeName))
            {
                return typeName;
            }

            var prefixedTypeName = char.IsDigit(typeName[0]) ? "_" + typeName : typeName;
            return Regex.Replace(prefixedTypeName, @"[^a-zA-Z0-9_]", "_");
        }

        public static string EscapeTypeNameForIdentifier(string typeName)
        {
            return Regex.Replace(typeName, """[(\ |:<>,\.\-@;+'^!`)]""", "_");
        }

        public readonly struct MappedType
        {
            private readonly string @namespace;
            private readonly string name;
            private readonly string assembly;
            private readonly bool isSystemType;
            private readonly bool isValueType;
            private readonly bool isBlittable;
            private readonly Func<ISymbol, (string, string, string, bool, bool)> multipleMappingFunc;

            public MappedType(string @namespace, string name, string assembly, bool isValueType = false, bool isBlittable = false)
            {
                this.@namespace = @namespace;
                this.name = name;
                this.assembly = assembly;
                isSystemType = string.CompareOrdinal(this.assembly, "mscorlib") == 0;
                this.isValueType = isValueType;
                this.isBlittable = isBlittable;
                multipleMappingFunc = null;
            }

            public MappedType(Func<ISymbol, (string, string, string, bool, bool)> multipleMappingFunc)
            {
                @namespace = null;
                name = null;
                assembly = null;
                isSystemType = false;
                isValueType = false;
                this.multipleMappingFunc = multipleMappingFunc;
            }

            public (string, string, string, bool, bool) GetMapping(ISymbol containingType = null)
            {
                return multipleMappingFunc != null ?
                    multipleMappingFunc(containingType) : (@namespace, name, assembly, isSystemType, isValueType);
            }

            public bool IsBlittable()
            {
                return isValueType && isBlittable;
            }
        }

        private static readonly Dictionary<string, string> AsyncMethodToTaskAdapter = new()
        {
            // AsAsyncOperation is an extension method, due to that using the format of ReducedFrom.
            { "System.WindowsRuntimeSystemExtensions.AsAsyncOperation<TResult>(System.Threading.Tasks.Task<TResult>)", "System.Threading.Tasks.TaskToAsyncOperationAdapter`1" },
            { "System.Runtime.InteropServices.WindowsRuntime.AsyncInfo.Run<TResult>(System.Func<System.Threading.CancellationToken, System.Threading.Tasks.Task<TResult>>)", "System.Threading.Tasks.TaskToAsyncOperationAdapter`1"},
            { "System.Runtime.InteropServices.WindowsRuntime.AsyncInfo.FromResult<TResult>(TResult)", "System.Threading.Tasks.TaskToAsyncOperationAdapter`1" },
            { "System.Runtime.InteropServices.WindowsRuntime.AsyncInfo.FromException<TResult>(System.Exception)", "System.Threading.Tasks.TaskToAsyncOperationAdapter`1" },
            { "System.Runtime.InteropServices.WindowsRuntime.AsyncInfo.CanceledOperation<TResult>()", "System.Threading.Tasks.TaskToAsyncOperationAdapter`1" },
            { "System.Runtime.InteropServices.WindowsRuntime.AsyncInfo.Run<TResult, TProgress>(System.Func<System.Threading.CancellationToken, System.IProgress<TProgress>, System.Threading.Tasks.Task<TResult>>)", "System.Threading.Tasks.TaskToAsyncOperationWithProgressAdapter`2" },
            { "System.Runtime.InteropServices.WindowsRuntime.AsyncInfo.FromResultWithProgress<TResult, TProgress>(TResult)", "System.Threading.Tasks.TaskToAsyncOperationWithProgressAdapter`2" },
            { "System.Runtime.InteropServices.WindowsRuntime.AsyncInfo.FromExceptionWithProgress<TResult, TProgress>(System.Exception)", "System.Threading.Tasks.TaskToAsyncOperationWithProgressAdapter`2" },
            { "System.Runtime.InteropServices.WindowsRuntime.AsyncInfo.CanceledOperationWithProgress<TResult, TProgress>()", "System.Threading.Tasks.TaskToAsyncOperationWithProgressAdapter`2" },
            { "System.Runtime.InteropServices.WindowsRuntime.AsyncInfo.Run<TProgress>(System.Func<System.Threading.CancellationToken, System.IProgress<TProgress>, System.Threading.Tasks.Task>)", "System.Threading.Tasks.TaskToAsyncActionWithProgressAdapter`1" },
            { "System.Runtime.InteropServices.WindowsRuntime.AsyncInfo.CompletedActionWithProgress<TProgress>()", "System.Threading.Tasks.TaskToAsyncActionWithProgressAdapter`1" },
            { "System.Runtime.InteropServices.WindowsRuntime.AsyncInfo.FromExceptionWithProgress<TProgress>(System.Exception)", "System.Threading.Tasks.TaskToAsyncActionWithProgressAdapter`1" },
            { "System.Runtime.InteropServices.WindowsRuntime.AsyncInfo.CanceledActionWithProgress<TProgress>()", "System.Threading.Tasks.TaskToAsyncActionWithProgressAdapter`1" }
        };

        public static string GetTaskAdapterIfAsyncMethod(IMethodSymbol symbol)
        {
            var symbolStr = symbol.IsExtensionMethod ? symbol.ReducedFrom?.ToDisplayString() : symbol.OriginalDefinition?.ToDisplayString();
            if (!string.IsNullOrEmpty(symbolStr))
            {
                if (AsyncMethodToTaskAdapter.TryGetValue(symbolStr, out var adapterTypeStr))
                {
                    return adapterTypeStr;
                }
            }

            return null;
        }

        public static string TrimGlobalFromTypeName(string typeName)
        {
            return typeName.StartsWith("global::") ? typeName[8..] : typeName;
        }

        public static string GetEscapedAssemblyName(string assemblyName)
        {
            // Make sure to escape invalid characters for namespace names.
            // See ECMA 335, II.6.2 and II.5.2/3.
            if (assemblyName.AsSpan().IndexOfAny("$@`?".AsSpan()) != -1)
            {
                char[] buffer = new char[assemblyName.Length];

                for (int i = 0; i < assemblyName.Length; i++)
                {
                    buffer[i] = assemblyName[i] is '$' or '@' or '`' or '?'
                        ? '_'
                        : assemblyName[i];
                }

                assemblyName = new string(buffer);
            }

            return assemblyName;
        }

        public static string GetAuthoringMetadataTypeName(string authoringTypeName)
        {
            return $"ABI.Impl.{authoringTypeName}";
        }
    }
}