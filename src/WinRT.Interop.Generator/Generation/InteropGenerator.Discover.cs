// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using AsmResolver;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using AsmResolver.PE;
using ConsoleAppFramework;
using WindowsRuntime.Generator.Errors;
using WindowsRuntime.Generator.Extensions;
using WindowsRuntime.Generator.References;
using WindowsRuntime.InteropGenerator.Discovery;
using WindowsRuntime.InteropGenerator.Errors;
using WindowsRuntime.InteropGenerator.Helpers;
using WindowsRuntime.InteropGenerator.Models;
using WindowsRuntime.InteropGenerator.References;

#pragma warning disable IDE0046

namespace WindowsRuntime.InteropGenerator.Generation;

/// <inheritdoc cref="InteropGenerator"/>
internal partial class InteropGenerator
{
    /// <summary>
    /// Runs the discovery logic for the generator.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <returns>The resulting state.</returns>
    private static InteropGeneratorDiscoveryState Discover(InteropGeneratorArgs args)
    {
        args.Token.ThrowIfCancellationRequested();

        // Get the .NET runtime version that the output .dll is targeting
        DotNetRuntimeInfo targetRuntime = GetTargetRuntimeInfo(args);

        args.Token.ThrowIfCancellationRequested();

        // Get the set of assemblies to actually process (filtered from all input assemblies)
        string[] assembliesToProcess = GetAssembliesToProcess(args);

        // Initialize the assembly resolver (we need to reuse this to allow caching)
        PathAssemblyResolver pathAssemblyResolver = new(assembliesToProcess);

        args.Token.ThrowIfCancellationRequested();

        // Create the runtime context that we'll reuse for the entire generation. This will internally
        // use our assembly resolver, and it will also take care of caching all loaded modules. Every
        // module load will go through this object, rather than using the assembly resolver directly.
        RuntimeContext runtimeContext = new(targetRuntime, pathAssemblyResolver);
        SignatureComparer signatureComparer = new(runtimeContext, SignatureComparisonFlags.VersionAgnostic);

        // Anchor target-corlib references before any parallel reader can enumerate assembly references
        ModuleDefinition outputModule = runtimeContext.LoadModule(args.OutputAssemblyPath);
        CorLibTypeFactory corLibTypeFactory = new(targetRuntime.GetDefaultCorLib().ImportWith(outputModule.DefaultImporter));

        // Normalize assembly selections to simple names for matching against loaded modules.
        HashSet<string> marshallingEnabledAssemblyNames = NormalizeMarshallingAssemblyNames(args.MarshallingEnabledAssemblyNames);
        HashSet<string> marshallingDisabledAssemblyNames = NormalizeMarshallingAssemblyNames(args.MarshallingDisabledAssemblyNames);

        // The generic and SZ-array enumerations use linked registries, so limit warnings are only reported once per module
        (DispatchContextRegistry genericDispatchContexts, DispatchContextRegistry szArrayDispatchContexts) = DispatchContextRegistry.CreateLinkedPair();

        // Initialize the state, which contains all the discovered info we'll use for generation.
        // No additional parameters will be passed to later steps: all the info is in this object.
        InteropGeneratorDiscoveryState discoveryState = new(runtimeContext, signatureComparer)
        {
            CorLibTypeFactory = corLibTypeFactory,
            GenericDispatchContexts = genericDispatchContexts,
            SzArrayDispatchContexts = szArrayDispatchContexts,
            MarshallingEnabledAssemblyNames = marshallingEnabledAssemblyNames,
            MarshallingDisabledAssemblyNames = marshallingDisabledAssemblyNames
        };

        // First, load the special 'WinRT.Sdk.Projection.dll', 'WinRT.Sdk.Xaml.Projection.dll', 'WinRT.Projection.dll'
        // and 'WinRT.Component.dll' modules (the last three are optional). These are necessary for surfacing some
        // information needed to generate code, that is not present otherwise.
        LoadWinRTModules(args, discoveryState);

        try
        {
            // Finish loading before indexing dispatch relationships: an implementation can be in a later input
            ParallelLoopResult result = Parallel.ForEach(
                source: assembliesToProcess.Concat([args.OutputAssemblyPath]),
                parallelOptions: new ParallelOptions { CancellationToken = args.Token, MaxDegreeOfParallelism = args.MaxDegreesOfParallelism },
                body: path => LoadModule(args, discoveryState, path));

            // Ensure we did complete all iterations (this should always be the case)
            if (!result.IsCompleted)
            {
                throw WellKnownInteropExceptions.LoadAndDiscoverModulesLoopDidNotComplete();
            }

            // Stable ordinals keep bounded dispatch independent of input ordering and parallelism
            ModuleDefinition[] modules = [.. discoveryState.Modules
                .OrderBy(static pair => pair.Value.Assembly?.Name?.Value, StringComparer.Ordinal)
                .ThenBy(static pair => pair.Value.Assembly?.Version)
                .ThenBy(static pair => pair.Value.Mvid)
                .ThenBy(static pair => pair.Key, StringComparer.Ordinal)
                .Select(static pair => pair.Value)
                .Distinct<ModuleDefinition>(ReferenceEqualityComparer.Instance)];

            discoveryState.TrackDispatchIndex(new MethodDispatchIndex(
                modules: modules,
                runtimeContext: runtimeContext,
                comparer: signatureComparer,
                token: args.Token,
                shouldProcessModule: module => ShouldProcessModule(args, discoveryState, module) && !module.ReferencesWindowsRuntimeVersion2Assembly));

            // Distribute one module at a time so expensive modules are not held in another worker's chunk.
            // Keep the array in stable ordinal order for the shared, read-only dispatch index.
            result = Parallel.ForEachUnbuffered(
                source: modules,
                token: args.Token,
                maxDegreesOfParallelism: args.MaxDegreesOfParallelism,
                body: module => ProcessModule(args, discoveryState, module));

            if (!result.IsCompleted)
            {
                throw WellKnownInteropExceptions.LoadAndDiscoverModulesLoopDidNotComplete();
            }

            // Complete late receiver/method-argument joins only after all module publishers have finished
            DiscoverGenericTypeInstantiations(args, discoveryState, outputModule, completeCrossModuleJoins: true);
            DiscoverSzArrayTypes(args, discoveryState, outputModule, completeCrossModuleJoins: true);
        }
        catch (AggregateException e)
        {
            Exception innerException = e.InnerExceptions.FirstOrDefault()!;

            // If the first inner exception is well known, just rethrow it.
            // We're not concerned about always throwing the same one across
            // re-runs with parallelism. It can be disabled for debugging.
            throw innerException.IsWellKnown
                ? innerException
                : WellKnownInteropExceptions.LoadAndDiscoverModulesLoopError(innerException);
        }

        // Discover activation factory types from the component module, if available.
        // These types are in 'WinRT.Component.dll' (which is not in the main processing set),
        // and they need CCW support so that 'WindowsRuntimeInterfaceMarshaller<IActivationFactory>'
        // can create COM callable wrappers for them when they are handed out to native callers.
        DiscoverComponentActivationFactoryTypes(args, discoveryState);

        // Discover the list types that 'NotifyCollectionChangedEventArgs' uses for its changed items
        DiscoverCollectionChangedListTypes(args, discoveryState);

        // Resolve concrete interface mappings after all user-defined receiver types have been discovered
        InteropReferences interopReferences = CreateDiscoveryInteropReferences(outputModule, discoveryState);
        StringListSearchClassifier stringListSearch = new(interopReferences, discoveryState.DispatchIndex);
        GenericInstanceTypeSignature stringList = interopReferences.IList1.MakeGenericReferenceType([interopReferences.String]);
        GenericInstanceTypeSignature readOnlyStringList = interopReferences.IReadOnlyList1.MakeGenericReferenceType([interopReferences.String]);

        foreach ((TypeSignature type, TypeSignatureEquatableSet interfaces) in discoveryState.UserDefinedAndVtableTypes)
        {
            args.Token.ThrowIfCancellationRequested();

            if (interfaces.Any(candidate => signatureComparer.Equals(candidate, stringList)) &&
                stringListSearch.CanUseOptimizedListSearch(type))
            {
                discoveryState.TrackOptimizedListSearchType(type);
            }

            if (interfaces.Any(candidate => signatureComparer.Equals(candidate, readOnlyStringList)) &&
                stringListSearch.CanUseOptimizedReadOnlyListSearch(type))
            {
                discoveryState.TrackOptimizedReadOnlyListSearchType(type);
            }
        }

        // We want to ensure the state will never be mutated after this method completes
        discoveryState.MakeReadOnly();

        // Validate referenced assemblies for CsWinRT 2.x
        ValidateWinRTRuntimeDllVersion2References(args, discoveryState);

        // Report missing and conflicting assembly selections (diagnostics do not affect discovery).
        ValidateMarshallingAssemblySelections(args, discoveryState);

        return discoveryState;
    }

    /// <summary>
    /// Normalizes assembly selections to case-insensitive simple names.
    /// </summary>
    /// <param name="entries">The configured assembly names or paths.</param>
    /// <returns>The assembly names without directories or extensions.</returns>
    private static HashSet<string> NormalizeMarshallingAssemblyNames(IEnumerable<string> entries)
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);

        foreach (string entry in entries)
        {
            _ = names.Add(Path.GetFileNameWithoutExtension(entry));
        }

        return names;
    }

    /// <summary>
    /// Gets the <see cref="DotNetRuntimeInfo"/> for the target output assembly.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <returns>The <see cref="DotNetRuntimeInfo"/> for the target output assembly.</returns>
    private static DotNetRuntimeInfo GetTargetRuntimeInfo(InteropGeneratorArgs args)
    {
        PEImage outputAssemblyImage;

        // Load the output assembly as a PE image (we don't need the full .NET module yet)
        try
        {
            outputAssemblyImage = PEImage.FromFile(args.OutputAssemblyPath);
        }
        catch (Exception e)
        {
            throw WellKnownInteropExceptions.OutputAssemblyLoadError(args.OutputAssemblyPath, e);
        }

        // Probe the .NET runtime version for the output .dll (which might be greater than that of 'WinRT.Runtime.dll')
        if (!TargetRuntimeProber.TryGetLikelyTargetRuntime(outputAssemblyImage, out DotNetRuntimeInfo targetRuntime))
        {
            throw WellKnownInteropExceptions.OutputAssemblyRuntimeVersionNotFound(args.OutputAssemblyPath);
        }

        // Validate that the probed runtime version is valid
        if (!targetRuntime.IsNetCoreApp || targetRuntime.Version < new Version(10, 0))
        {
            throw WellKnownInteropExceptions.OutputAssemblyRuntimeVersionNotSupported(args.OutputAssemblyPath, targetRuntime);
        }

        return targetRuntime;
    }

    /// <summary>
    /// Loads the special WinRT module definitions.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <param name="discoveryState">The discovery state for this invocation.</param>
    private static void LoadWinRTModules(InteropGeneratorArgs args, InteropGeneratorDiscoveryState discoveryState)
    {
        // Load the 'WinRT.Sdk.Projection.dll' module, this should always be available
        ModuleDefinition winRTSdkProjectionModule = discoveryState.RuntimeContext.LoadModule(args.WinRTSdkProjectionAssemblyPath);

        discoveryState.TrackWindowsRuntimeSdkProjectionModule(winRTSdkProjectionModule);

        args.Token.ThrowIfCancellationRequested();

        // Load the 'WinRT.Sdk.Xaml.Projection.dll' module, if available
        if (args.WinRTSdkXamlProjectionAssemblyPath is not null)
        {
            ModuleDefinition winRTSdkXamlProjectionModule = discoveryState.RuntimeContext.LoadModule(args.WinRTSdkXamlProjectionAssemblyPath);

            discoveryState.TrackWindowsRuntimeSdkXamlProjectionModule(winRTSdkXamlProjectionModule);

            args.Token.ThrowIfCancellationRequested();
        }

        // Load the 'WinRT.Projection.dll' module, if available
        if (args.WinRTProjectionAssemblyPath is not null)
        {
            ModuleDefinition winRTProjectionModule = discoveryState.RuntimeContext.LoadModule(args.WinRTProjectionAssemblyPath);

            discoveryState.TrackWindowsRuntimeProjectionModule(winRTProjectionModule);

            args.Token.ThrowIfCancellationRequested();
        }

        // Load the 'WinRT.Component.dll' module, if available
        if (args.WinRTComponentAssemblyPath is not null)
        {
            ModuleDefinition winRTComponentModule = discoveryState.RuntimeContext.LoadModule(args.WinRTComponentAssemblyPath);

            discoveryState.TrackWindowsRuntimeComponentModule(winRTComponentModule);
        }
    }

    /// <summary>
    /// Loads a module definition without processing its member bodies.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <param name="discoveryState">The discovery state for this invocation.</param>
    /// <param name="path">The path of the module to load.</param>
    private static void LoadModule(
        InteropGeneratorArgs args,
        InteropGeneratorDiscoveryState discoveryState,
        string path)
    {
        ReadOnlySpan<char> fileName = Path.GetFileName(path.AsSpan());

        // Validate that the possible private implementation detail .dll-s we expect have a matching path. These are:
        //   - 'WinRT.Sdk.Projection.dll': the precompiled projection assembly for the Windows SDK.
        //   - 'WinRT.Sdk.Xaml.Projection.dll': the precompiled projection assembly for the Windows SDK XAML types.
        //   - 'WinRT.Projection.dll': the generated merged projection assembly.
        //   - 'WinRT.Component.dll': the optional generated merged component assembly.
        if ((fileName.SequenceEqual(InteropNames.WindowsRuntimeSdkProjectionDllName) && path != args.WinRTSdkProjectionAssemblyPath) ||
            (fileName.SequenceEqual(InteropNames.WindowsRuntimeSdkXamlProjectionDllName) && path != args.WinRTSdkXamlProjectionAssemblyPath) ||
            (fileName.SequenceEqual(InteropNames.WindowsRuntimeProjectionDllName) && path != args.WinRTProjectionAssemblyPath) ||
            (fileName.SequenceEqual(InteropNames.WindowsRuntimeComponentDllName) && path != args.WinRTComponentAssemblyPath))
        {
            throw WellKnownInteropExceptions.ReservedDllOriginalPathMismatch(fileName.ToString());
        }

        // If the current module is one of those two .dll-s, we just skip it. They will be loaded separately (see above).
        // However since they're also passed in the reference set (as they need to be referenced by the app directly),
        // they will also show up here. This is intended, and it simplifies the targets (no need for them to filter items).
        if (fileName.SequenceEqual(InteropNames.WindowsRuntimeSdkProjectionDllName) ||
            fileName.SequenceEqual(InteropNames.WindowsRuntimeSdkXamlProjectionDllName) ||
            fileName.SequenceEqual(InteropNames.WindowsRuntimeProjectionDllName) ||
            fileName.SequenceEqual(InteropNames.WindowsRuntimeComponentDllName))
        {
            return;
        }

        // Validate that the reserved 'WinRT.Interop.dll' is not passed as input. This is the .dll that this tool is generating,
        // so for it to already exist and be passed as input would always be invalid (and would indicate some kind of build issue).
        if (fileName.SequenceEqual(InteropNames.WindowsRuntimeInteropDllName))
        {
            throw WellKnownInteropExceptions.ReservedDllNameReferenceError(fileName.ToString());
        }

        ModuleDefinition module;

        // Try to load the .dll at the current path
        try
        {
            module = discoveryState.RuntimeContext.LoadModule(path);
        }
        catch (BadImageFormatException)
        {
            // The input .dll is not a valid .NET assembly. This is generally the case either for
            // native .dll-s, or for malformed .NET .dll-s. We don't need to worry about either one.
            return;
        }

        discoveryState.TrackModule(path, module);

        // Check application and library inputs before marshalling policy can exclude their method bodies
        DiscoverIidLookupReferences(args, discoveryState, module);

        args.Token.ThrowIfCancellationRequested();
    }

    /// <summary>
    /// Detects references to the IID lookup API independently of marshalling policy.
    /// </summary>
    /// <param name="args">The invocation arguments.</param>
    /// <param name="discoveryState">The mutable discovery state.</param>
    /// <param name="module">The loaded input module.</param>
    private static void DiscoverIidLookupReferences(
        InteropGeneratorArgs args,
        InteropGeneratorDiscoveryState discoveryState,
        ModuleDefinition module)
    {
        // A single reference enables the full IID map, so further scans would only add overhead
        // The runtime and reference projections never call 'GetIid<T>', so they can always be skipped
        if (discoveryState.HasIidLookupReferences ||
            module.IsWindowsRuntimeModule ||
            module.Assembly is { IsWindowsRuntimeReferenceAssembly: true })
        {
            return;
        }

        try
        {
            if (module.ReferencesMethod(
                typeNamespace: IidLookupNames.TypeNamespace,
                typeName: IidLookupNames.TypeName,
                methodName: IidLookupNames.MethodName,
                token: args.Token))
            {
                discoveryState.MarkIidLookupReferences();
            }
        }
        catch (BadImageFormatException e)
        {
            WellKnownInteropExceptions.IidReferenceInspectionWarning(module, e).LogOrThrow(args.TreatWarningsAsErrors);
        }
    }

    /// <summary>
    /// Processes an already loaded module using the complete invocation metadata index.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <param name="discoveryState">The invocation state.</param>
    /// <param name="module">The loaded module.</param>
    private static void ProcessModule(
        InteropGeneratorArgs args,
        InteropGeneratorDiscoveryState discoveryState,
        ModuleDefinition module)
    {
        // Determine whether this module should be analyzed, based on the runtime it targets, the configured
        // marshalling mode, and the explicit assembly selections. Modules referencing the Windows Runtime
        // assembly are analyzed in every mode unless explicitly excluded.
        if (!ShouldProcessModule(args, discoveryState, module))
        {
            return;
        }

        // If the module references the CsWinRT 2.x runtime assembly, we need to stop, as it's invalid.
        // We'll emit an error after loading all modules, to let the user know of the wrong configuration.
        if (module.ReferencesWindowsRuntimeVersion2Assembly)
        {
            discoveryState.MarkWinRTRuntimeDllVersion2References();

            return;
        }

        args.Token.ThrowIfCancellationRequested();

        // Discover all type hierarchy types
        DiscoverTypeHierarchyTypes(args, discoveryState, module);

        args.Token.ThrowIfCancellationRequested();

        // Discover all exposed non-generic, user-defined types
        DiscoverExposedUserDefinedTypes(args, discoveryState, module);

        args.Token.ThrowIfCancellationRequested();

        // Discover all types explicitly opted into CCW marshalling code generation
        DiscoverNativeExposedTypes(args, discoveryState, module);

        args.Token.ThrowIfCancellationRequested();

        // Discover all generic type instantiations
        DiscoverGenericTypeInstantiations(args, discoveryState, module);

        args.Token.ThrowIfCancellationRequested();

        // Discover all SZ array types
        DiscoverSzArrayTypes(args, discoveryState, module);
    }

    /// <summary>
    /// Determines whether a given module should be analyzed for discovery, based on the marshalling mode.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <param name="discoveryState">The discovery state for this invocation.</param>
    /// <param name="module">The module to check.</param>
    /// <returns>Whether <paramref name="module"/> should be analyzed for discovery.</returns>
    /// <remarks>
    /// Modules targeting .NET Framework are never analyzed, and .NET Standard modules are skipped when
    /// <see cref="InteropGeneratorArgs.AnalyzeNetStandardAssemblies"/> is disabled. Otherwise, modules that reference the
    /// Windows Runtime assembly were built targeting a Windows TFM (i.e. <c>netX.0-windows10.0.XXXX.0</c>), and
    /// the Windows Runtime assembly itself, are analyzed regardless of mode unless explicitly excluded via
    /// <c>CsWinRTMarshallingDisabledAssembly</c>. Exclusions take precedence over opt-ins. Only modules that
    /// don't reference any CsWinRT assembly and aren't opted in or excluded use mode-specific filtering.
    /// </remarks>
    private static bool ShouldProcessModule(InteropGeneratorArgs args, InteropGeneratorDiscoveryState discoveryState, ModuleDefinition module)
    {
        // Evaluate module eligibility only on a cache miss
        static bool ComputeShouldProcessModule(InteropGeneratorArgs args, InteropGeneratorDiscoveryState discoveryState, ModuleDefinition module)
        {
            // Apply framework exclusions before explicit opt-ins and marshalling-mode filtering
            if (module.TargetsNetFramework || (!args.AnalyzeNetStandardAssemblies && module.TargetsNetStandard))
            {
                return false;
            }

            // Explicit assembly exclusions take precedence over opt-ins and marshalling-mode selection
            if (discoveryState.IsMarshallingDisabledModule(module))
            {
                return false;
            }

            // Assemblies explicitly opted in via 'CsWinRTMarshallingEnabledAssembly' are always analyzed,
            // regardless of the marshalling mode. This lets users fine-tune which assemblies are analyzed
            // (e.g. using the 'strict' mode while opting in a few specific assemblies they know are needed).
            if (module.Assembly?.Name is { } assemblyName &&
                discoveryState.MarshallingEnabledAssemblyNames.Contains(assemblyName.Value))
            {
                return true;
            }

            return args.MarshallingMode switch
            {
                // 'All' analyzes every module, even those not referencing any CsWinRT assembly
                CsWinRTMarshallingMode.All => true,

                // 'Minimal' analyzes every module except those from the BCL. Non-BCL modules are checked
                // first, as that is the common case for user code and avoids the more expensive Windows
                // Runtime reference lookup (a BCL module can only match via the checks that follow if a
                // future framework assembly were to reference the Windows Runtime assembly).
                CsWinRTMarshallingMode.Minimal =>
                    !module.IsBaseClassLibraryModule ||
                    module.IsWindowsRuntimeModule ||
                    module.ReferencesWindowsRuntimeAssembly,

                // 'Strict' only analyzes modules referencing the Windows Runtime assembly. This matches the
                // historical behavior, effectively filtering to '-windows' TFM projects.
                CsWinRTMarshallingMode.Strict => module.IsWindowsRuntimeModule || module.ReferencesWindowsRuntimeAssembly,

                // The marshalling mode is always one of the values above (validated during argument parsing)
                _ => throw new ArgumentOutOfRangeException(nameof(args), args.MarshallingMode, "Unexpected marshalling mode.")
            };
        }

        return discoveryState.GetOrAddModuleProcessingDecision(
            module,
            candidate => ComputeShouldProcessModule(args, discoveryState, candidate));
    }

    /// <summary>
    /// Discovers all type hierarchy types in a given assembly.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <param name="discoveryState">The discovery state for this invocation.</param>
    /// <param name="module">The module currently being analyzed.</param>
    private static void DiscoverTypeHierarchyTypes(
        InteropGeneratorArgs args,
        InteropGeneratorDiscoveryState discoveryState,
        ModuleDefinition module)
    {
        try
        {
            // Optimization: we only need to crawl Windows Runtime reference assemblies for
            // this, since normal assemblies will never contain projected types we could want.
            if (module.Assembly is not { IsWindowsRuntimeReferenceAssembly: true })
            {
                return;
            }

            InteropReferences interopReferences = CreateDiscoveryInteropReferences(module, discoveryState);

            foreach (TypeDefinition type in module.GetAllTypes())
            {
                args.Token.ThrowIfCancellationRequested();

                InteropTypeDiscovery.TryTrackTypeHierarchyType(type, args, discoveryState, interopReferences);
            }
        }
        catch (Exception e)
        {
            WellKnownInteropExceptions.DiscoverTypeHierarchyTypesError(module.Name, e).ThrowOrAttach(e);
        }
    }

    /// <summary>
    /// Discovers all (non-generic) exposed user-defined types in a given assembly.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <param name="discoveryState">The discovery state for this invocation.</param>
    /// <param name="module">The module currently being analyzed.</param>
    private static void DiscoverExposedUserDefinedTypes(
        InteropGeneratorArgs args,
        InteropGeneratorDiscoveryState discoveryState,
        ModuleDefinition module)
    {
        try
        {
            // Optimization: we only need to crawl assemblies that are not Windows Runtime
            // reference assemblies, since otherwise they'd only contain projections and no
            // user-defined types we'd actually need to generate CCW marshalling code for.
            if (module.Assembly is not { IsWindowsRuntimeReferenceAssembly: false })
            {
                return;
            }

            InteropReferences interopReferences = CreateDiscoveryInteropReferences(module, discoveryState);
            InteropDefinitions interopDefinitions = new(
                interopReferences: interopReferences,
                windowsRuntimeSdkProjectionModule: discoveryState.WindowsRuntimeSdkProjectionModule!,
                windowsRuntimeSdkXamlProjectionModule: discoveryState.WindowsRuntimeSdkXamlProjectionModule,
                windowsRuntimeProjectionModule: discoveryState.WindowsRuntimeProjectionModule,
                windowsRuntimeComponentModule: discoveryState.WindowsRuntimeComponentModule,
                enableDefaultCustomPropertyProviderSupport: args.EnableDefaultCustomPropertyProviderSupport);

            foreach (TypeDefinition type in module.GetAllTypes())
            {
                args.Token.ThrowIfCancellationRequested();

                // Track the type (if it's not applicable, it will be a no-op)
                InteropTypeDiscovery.TryTrackExposedUserDefinedType(
                    typeDefinition: type,
                    typeSignature: type.ToTypeSignature(),
                    args: args,
                    discoveryState: discoveryState,
                    interopDefinitions: interopDefinitions,
                    interopReferences: interopReferences,
                    module: module);
            }
        }
        catch (Exception e)
        {
            WellKnownInteropExceptions.DiscoverExposedUserDefinedTypesError(module.Name, e).ThrowOrAttach(e);
        }
    }

    /// <summary>
    /// Discovers all types explicitly opted into CCW marshalling code generation via <c>[WindowsRuntimeNativeExposedType]</c>.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <param name="discoveryState">The discovery state for this invocation.</param>
    /// <param name="module">The module currently being analyzed.</param>
    /// <remarks>
    /// Projected Windows Runtime types are normally skipped when discovering exposed user-defined types, as they are backed
    /// by native objects and never need CCW marshalling code. This method handles the niche cases where a projected type
    /// does need such code, by processing the types explicitly requested through the attribute as any other user-defined type.
    /// </remarks>
    private static void DiscoverNativeExposedTypes(
        InteropGeneratorArgs args,
        InteropGeneratorDiscoveryState discoveryState,
        ModuleDefinition module)
    {
        try
        {
            // Optimization: only implementation assemblies can carry the attribute, as Windows Runtime
            // reference assemblies only contain projections and no user authored assembly metadata.
            if (module.Assembly is not { IsWindowsRuntimeReferenceAssembly: false } assembly)
            {
                return;
            }

            InteropReferences interopReferences = CreateDiscoveryInteropReferences(module, discoveryState);
            InteropDefinitions interopDefinitions = new(
                interopReferences: interopReferences,
                windowsRuntimeSdkProjectionModule: discoveryState.WindowsRuntimeSdkProjectionModule!,
                windowsRuntimeSdkXamlProjectionModule: discoveryState.WindowsRuntimeSdkXamlProjectionModule,
                windowsRuntimeProjectionModule: discoveryState.WindowsRuntimeProjectionModule,
                windowsRuntimeComponentModule: discoveryState.WindowsRuntimeComponentModule,
                enableDefaultCustomPropertyProviderSupport: args.EnableDefaultCustomPropertyProviderSupport);

            // Enumerate all '[assembly: WindowsRuntimeNativeExposedType(typeof(<TYPE>))]' attributes on the module
            foreach (CustomAttribute attribute in assembly.FindCustomAttributes("WindowsRuntime.InteropServices"u8, "WindowsRuntimeNativeExposedTypeAttribute"u8))
            {
                args.Token.ThrowIfCancellationRequested();

                // Match '[WindowsRuntimeNativeExposedType(typeof(<TYPE>))]' and extract the exposed type
                if (attribute.Signature is not { FixedArguments: [{ Element: TypeSignature exposedType }] })
                {
                    continue;
                }

                // Resolve the exposed type to its definition. If we can't, it likely means a reference is
                // missing. We just warn and move on, as the rest of the discovery can still be completed.
                if (!exposedType.TryResolve(interopReferences.RuntimeContext, out TypeDefinition? typeDefinition))
                {
                    WellKnownInteropExceptions.NativeExposedTypeNotResolvedWarning(exposedType, module).LogOrThrow(args.TreatWarningsAsErrors);

                    continue;
                }

                // Track the exposed type as a user-defined type, bypassing the check that would normally skip
                // projected types. All other filters still apply, so if the type is not actually a projected
                // type that would benefit from CCW support (e.g. it's an interface), this will just be a no-op.
                InteropTypeDiscovery.TryTrackExposedUserDefinedType(
                    typeDefinition: typeDefinition,
                    typeSignature: typeDefinition.ToTypeSignature(),
                    args: args,
                    discoveryState: discoveryState,
                    interopDefinitions: interopDefinitions,
                    interopReferences: interopReferences,
                    module: module,
                    isNativeExposedType: true);
            }
        }
        catch (Exception e)
        {
            WellKnownInteropExceptions.DiscoverNativeExposedTypesError(module.Name, e).ThrowOrAttach(e);
        }
    }

    /// <summary>
    /// Discovers all generic type instantiations in a given assembly.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <param name="discoveryState">The discovery state for this invocation.</param>
    /// <param name="module">The module currently being analyzed.</param>
    /// <param name="completeCrossModuleJoins">Whether to join published contexts instead of scanning roots.</param>
    private static void DiscoverGenericTypeInstantiations(
        InteropGeneratorArgs args,
        InteropGeneratorDiscoveryState discoveryState,
        ModuleDefinition module,
        bool completeCrossModuleJoins = false)
    {
        try
        {
            InteropReferences interopReferences = CreateDiscoveryInteropReferences(module, discoveryState);
            InteropDefinitions interopDefinitions = new(
                interopReferences: interopReferences,
                windowsRuntimeSdkProjectionModule: discoveryState.WindowsRuntimeSdkProjectionModule!,
                windowsRuntimeSdkXamlProjectionModule: discoveryState.WindowsRuntimeSdkXamlProjectionModule,
                windowsRuntimeProjectionModule: discoveryState.WindowsRuntimeProjectionModule,
                windowsRuntimeComponentModule: discoveryState.WindowsRuntimeComponentModule,
                enableDefaultCustomPropertyProviderSupport: args.EnableDefaultCustomPropertyProviderSupport);

            foreach (GenericInstanceTypeSignature typeSignature in module.EnumerateGenericInstanceTypeSignatures(
                signatureComparer: discoveryState.SignatureComparer,
                shouldProcessModule: candidate => ShouldProcessModule(args, discoveryState, candidate),
                isMarshallingDisabledModule: discoveryState.IsMarshallingDisabledModule,
                treatWarningsAsErrors: args.TreatWarningsAsErrors,
                token: args.Token,
                dispatchIndex: discoveryState.DispatchIndex,
                dispatchContexts: discoveryState.GenericDispatchContexts,
                completeCrossModuleJoins: completeCrossModuleJoins))
            {
                args.Token.ThrowIfCancellationRequested();

                // Track the constructed generic type (if it's not applicable, it will be a no-op)
                InteropTypeDiscovery.TryTrackGenericTypeInstance(
                    typeSignature: typeSignature,
                    args: args,
                    discoveryState: discoveryState,
                    interopDefinitions: interopDefinitions,
                    interopReferences: interopReferences,
                    module: module);
            }
        }
        catch (Exception e)
        {
            WellKnownInteropExceptions.DiscoverGenericTypeInstantiationsError(module.Name, e).ThrowOrAttach(e);
        }
    }

    /// <summary>
    /// Discovers all SZ array types in a given assembly.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <param name="discoveryState">The discovery state for this invocation.</param>
    /// <param name="module">The module currently being analyzed.</param>
    /// <param name="completeCrossModuleJoins">Whether to join published contexts instead of scanning roots.</param>
    private static void DiscoverSzArrayTypes(
        InteropGeneratorArgs args,
        InteropGeneratorDiscoveryState discoveryState,
        ModuleDefinition module,
        bool completeCrossModuleJoins = false)
    {
        try
        {
            InteropReferences interopReferences = CreateDiscoveryInteropReferences(module, discoveryState);
            InteropDefinitions interopDefinitions = new(
                interopReferences: interopReferences,
                windowsRuntimeSdkProjectionModule: discoveryState.WindowsRuntimeSdkProjectionModule!,
                windowsRuntimeSdkXamlProjectionModule: discoveryState.WindowsRuntimeSdkXamlProjectionModule,
                windowsRuntimeProjectionModule: discoveryState.WindowsRuntimeProjectionModule,
                windowsRuntimeComponentModule: discoveryState.WindowsRuntimeComponentModule,
                enableDefaultCustomPropertyProviderSupport: args.EnableDefaultCustomPropertyProviderSupport);

            foreach (SzArrayTypeSignature typeSignature in module.EnumerateSzArrayTypeSignatures(
                signatureComparer: discoveryState.SignatureComparer,
                shouldProcessModule: candidate => ShouldProcessModule(args, discoveryState, candidate),
                isMarshallingDisabledModule: discoveryState.IsMarshallingDisabledModule,
                treatWarningsAsErrors: args.TreatWarningsAsErrors,
                token: args.Token,
                dispatchIndex: discoveryState.DispatchIndex,
                dispatchContexts: discoveryState.SzArrayDispatchContexts,
                completeCrossModuleJoins: completeCrossModuleJoins))
            {
                args.Token.ThrowIfCancellationRequested();

                // Track the SZ array type (both for Windows Runtime types and user-defined types)
                InteropTypeDiscovery.TryTrackSzArrayType(
                    typeSignature: typeSignature,
                    args: args,
                    discoveryState: discoveryState,
                    interopDefinitions: interopDefinitions,
                    interopReferences: interopReferences,
                    module: module);
            }
        }
        catch (Exception e)
        {
            WellKnownInteropExceptions.DiscoverSzArrayTypesError(module.Name, e).ThrowOrAttach(e);
        }
    }

    /// <summary>
    /// Discovers activation factory types from the component module (<c>WinRT.Component.dll</c>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Activation factory types are generated by the projection writer in component mode and live in <c>WinRT.Component.dll</c>.
    /// They implement <c>WindowsRuntime.InteropServices.IActivationFactory</c> (and potentially additional static/factory
    /// interfaces), and need CCW support so that the marshalling infrastructure can create COM callable wrappers for them.
    /// </para>
    /// <para>
    /// Since <c>WinRT.Component.dll</c> is not included in the main set of assemblies to process, these types would not be
    /// discovered by the normal <see cref="DiscoverExposedUserDefinedTypes"/> logic. This method fills that gap by scanning
    /// the component module for types that implement <c>IActivationFactory</c> and feeding them into the discovery pipeline.
    /// </para>
    /// </remarks>
    /// <param name="args">The arguments for this invocation.</param>
    /// <param name="discoveryState">The discovery state for this invocation.</param>
    private static void DiscoverComponentActivationFactoryTypes(
        InteropGeneratorArgs args,
        InteropGeneratorDiscoveryState discoveryState)
    {
        // Stop immediately if we don't have a loaded 'WinRT.Component.dll' module at all
        if (discoveryState.WindowsRuntimeComponentModule is not { } componentModule)
        {
            return;
        }

        try
        {
            InteropReferences interopReferences = CreateDiscoveryInteropReferences(componentModule, discoveryState);
            InteropDefinitions interopDefinitions = new(
                interopReferences: interopReferences,
                windowsRuntimeSdkProjectionModule: discoveryState.WindowsRuntimeSdkProjectionModule!,
                windowsRuntimeSdkXamlProjectionModule: discoveryState.WindowsRuntimeSdkXamlProjectionModule,
                windowsRuntimeProjectionModule: discoveryState.WindowsRuntimeProjectionModule,
                windowsRuntimeComponentModule: componentModule,
                enableDefaultCustomPropertyProviderSupport: args.EnableDefaultCustomPropertyProviderSupport);

            foreach (TypeDefinition type in componentModule.GetAllTypes())
            {
                args.Token.ThrowIfCancellationRequested();

                // Ignore types that don't implement 'IActivationFactory'
                if (!type.Implements(interopReferences.IActivationFactory, interopReferences.SignatureComparer))
                {
                    continue;
                }

                // Track the activation factory type as a user-defined type (functionally the same)
                InteropTypeDiscovery.TryTrackExposedUserDefinedType(
                    typeDefinition: type,
                    typeSignature: type.ToTypeSignature(),
                    args: args,
                    discoveryState: discoveryState,
                    interopDefinitions: interopDefinitions,
                    interopReferences: interopReferences,
                    module: componentModule);
            }
        }
        catch (Exception e)
        {
            WellKnownInteropExceptions.DiscoverActivationFactoryTypesError(componentModule.Name, e).ThrowOrAttach(e);
        }
    }

    /// <summary>
    /// Discovers the list types that <see cref="System.Collections.Specialized.NotifyCollectionChangedEventArgs"/> uses for its changed items.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <param name="discoveryState">The discovery state for this invocation.</param>
    /// <remarks>
    /// <para>
    /// The <c>NewItems</c> and <c>OldItems</c> of a
    /// <see cref="System.Collections.Specialized.NotifyCollectionChangedEventArgs"/> are internal list types,
    /// optimized for that scenario. Any collection raising a change notification (e.g. an
    /// <c>ObservableCollection&lt;T&gt;</c> bound from XAML) therefore marshals one of them across the ABI as
    /// <see cref="System.Collections.IList"/>, which requires a CCW exposing <c>IBindableVector</c>.
    /// </para>
    /// <para>
    /// These types cannot be discovered like any other: the generator only ever sees the framework
    /// <em>reference</em> assemblies, which contain public API surface only, so the types are not in its input at
    /// all. They are therefore registered here by name, with the interfaces they implement stated explicitly.
    /// </para>
    /// <para>
    /// The names are resolved when the type map is built, so they are a real compatibility contract: if one of
    /// these types is ever renamed or removed, Native AOT publishing fails with a type load error from ILC (under
    /// the JIT the entry simply never matches). That is a loud, early failure, which is the intended trade-off,
    /// but it does mean this list has to be revisited when adopting a new .NET version.
    /// </para>
    /// </remarks>
    private static void DiscoverCollectionChangedListTypes(
        InteropGeneratorArgs args,
        InteropGeneratorDiscoveryState discoveryState)
    {
        // Allow opting out of these types, should one of them ever be renamed or removed in a future .NET version
        if (!args.GenerateCollectionChangedListVtables)
        {
            return;
        }

        try
        {
            // Use the Windows SDK projection module as the context to create references from, as
            // it is always available (the same module all the other discovery steps here rely on).
            InteropReferences interopReferences = CreateDiscoveryInteropReferences(discoveryState.WindowsRuntimeSdkProjectionModule!, discoveryState);

            // Both types implement 'IList', 'ICollection' and 'IEnumerable'. Only the first and the last are
            // Windows Runtime types ('IBindableVector' and 'IBindableIterable'), so those are the vtable entries.
            TypeSignatureEquatableSet vtableTypes = new TypeSignatureEquatableSet.Builder(
                interopReferences.SignatureComparer,
                interopReferences.IList.ToReferenceTypeSignature(),
                interopReferences.IEnumerable.ToReferenceTypeSignature()).ToEquatableSet();

            foreach (TypeSignature typeSignature in interopReferences.CollectionChangedListTypes)
            {
                args.Token.ThrowIfCancellationRequested();

                discoveryState.TrackUserDefinedType(typeSignature, vtableTypes);
            }
        }
        catch (Exception e)
        {
            WellKnownInteropExceptions.DiscoverCollectionChangedListTypesError(e).ThrowOrAttach(e);
        }
    }

    /// <summary>
    /// Validates that no assemblies targeting CsWinRT 2.x are referenced.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <param name="discoveryState">The discovery state for this invocation.</param>
    private static void ValidateWinRTRuntimeDllVersion2References(InteropGeneratorArgs args, InteropGeneratorDiscoveryState discoveryState)
    {
        // Fast-path if no invalid module has been discovered
        if (!discoveryState.HasWinRTRuntimeDllVersion2References)
        {
            return;
        }

        // Skip the validation if the opt-out switch is set (mostly useful for testing)
        if (!args.ValidateWinRTRuntimeDllVersion2References)
        {
            return;
        }

        // Filter all invalid modules (i.e. that reference the 'WinRT.Runtime.dll' assembly version 2)
        IEnumerable<string> invalidModuleNames = discoveryState.Modules
            .Values
            .Where(static module => module.ReferencesWindowsRuntimeVersion2Assembly)
            .Select(static module => module.Name?.ToString() ?? "")
            .Order();

        throw WellKnownInteropExceptions.WinRTRuntimeDllVersion2References(invalidModuleNames);
    }

    /// <summary>
    /// Validates explicitly enabled and disabled assemblies, reporting missing, conflicting or redundant entries.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <param name="discoveryState">The discovery state for this invocation.</param>
    private static void ValidateMarshallingAssemblySelections(InteropGeneratorArgs args, InteropGeneratorDiscoveryState discoveryState)
    {
        if (args.MarshallingEnabledAssemblyNames.Length == 0 && args.MarshallingDisabledAssemblyNames.Length == 0)
        {
            return;
        }

        // All input modules are tracked, including those skipped from analysis. The private projection
        // modules are loaded separately and also need to be recognized by selection diagnostics.
        Dictionary<string, ModuleDefinition> modulesByAssemblyName = new(StringComparer.OrdinalIgnoreCase);

        // Add named modules to the validation lookup, ignoring unavailable optional modules
        void AddModule(ModuleDefinition? module)
        {
            if (module?.Assembly?.Name is { } assemblyName)
            {
                modulesByAssemblyName[assemblyName.Value] = module;
            }
        }

        foreach (ModuleDefinition module in discoveryState.Modules.Values)
        {
            AddModule(module);
        }

        AddModule(discoveryState.WindowsRuntimeSdkProjectionModule);
        AddModule(discoveryState.WindowsRuntimeSdkXamlProjectionModule);
        AddModule(discoveryState.WindowsRuntimeProjectionModule);
        AddModule(discoveryState.WindowsRuntimeComponentModule);

        foreach (string entry in args.MarshallingDisabledAssemblyNames)
        {
            if (!modulesByAssemblyName.ContainsKey(Path.GetFileNameWithoutExtension(entry)))
            {
                WellKnownInteropExceptions.MarshallingDisabledAssemblyNotFoundWarning(entry).LogOrThrow(args.TreatWarningsAsErrors);
            }
        }

        bool hasRedundantEnabledAssembliesInAllMode = false;

        // Iterate the original entries so diagnostics echo exactly what the user specified.
        foreach (string entry in args.MarshallingEnabledAssemblyNames)
        {
            string assemblyName = Path.GetFileNameWithoutExtension(entry);

            if (discoveryState.MarshallingDisabledAssemblyNames.Contains(assemblyName))
            {
                WellKnownInteropExceptions.MarshallingAssemblySelectionConflictWarning(entry).LogOrThrow(args.TreatWarningsAsErrors);
            }
            else if (args.MarshallingMode == CsWinRTMarshallingMode.All)
            {
                hasRedundantEnabledAssembliesInAllMode = true;
            }
            else if (!modulesByAssemblyName.TryGetValue(assemblyName, out ModuleDefinition? module))
            {
                WellKnownInteropExceptions.MarshallingEnabledAssemblyNotFoundWarning(entry).LogOrThrow(args.TreatWarningsAsErrors);
            }
            else if (module.IsWindowsRuntimeModule || module.ReferencesWindowsRuntimeAssembly)
            {
                // The entry resolves to an assembly that already targets Windows, so it's always analyzed anyway
                WellKnownInteropExceptions.MarshallingEnabledAssemblyTargetsWindowsMessage(entry).Log(ConsoleApp.Log);
            }
        }

        // In 'all' mode, assemblies already analyzed without opt-in need no additional selection
        if (hasRedundantEnabledAssembliesInAllMode)
        {
            WellKnownInteropExceptions.MarshallingEnabledAssembliesRedundantInAllModeMessage().Log(ConsoleApp.Log);
        }
    }

    /// <summary>
    /// Creates an <see cref="InteropReferences"/> instance that can be used for the discovery phase.
    /// </summary>
    /// <param name="module">The module currently being analyzed.</param>
    /// <param name="discoveryState">The discovery state for this invocation.</param>
    /// <returns>The <see cref="InteropReferences"/> instance to use for the discovery phase.</returns>
    private static InteropReferences CreateDiscoveryInteropReferences(ModuleDefinition module, InteropGeneratorDiscoveryState discoveryState)
    {
        // Create the interop references scoped to this module, which we need to lookup some references from
        // the 'WinRT.Runtime.dll' assembly. We haven't loaded it here just yet, so we can't use the real
        // module definition for it. Instead, we just create an empty one here. This is only used to create
        // type and member references to APIs defined in that module, so this is good enough for this scenario.
        // We also do the same for the Windows Runtime projection assembly, the exact version doesn't matter.
        Version windowsRuntimeVersion = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0, 0);
        AssemblyReference windowsRuntimeAssembly = new("WinRT.Runtime"u8, windowsRuntimeVersion)
        {
            // Set the public keys, as it's needed to ensure references compare as equals as expected
            PublicKeyOrToken = WellKnownPublicKeys.CsWinRT,
            HasPublicKey = true
        };

        // Validate that the module has a runtime context, which is required
        // for reference resolution (this should just always be the case).
        if (module.RuntimeContext is null)
        {
            throw WellKnownInteropExceptions.ModuleMissingRuntimeContext(module);
        }

        // We don't need to import the 'WinRT.Runtime.dll' module here, as we're reusing the same runtime context everywhere
        return new(
            runtimeContext: module.RuntimeContext,
            corLibTypeFactory: discoveryState.CorLibTypeFactory,
            windowsRuntimeModule: windowsRuntimeAssembly,
            windowsRuntimeComponentModule: discoveryState.WindowsRuntimeComponentModule,
            signatureComparer: discoveryState.SignatureComparer);
    }

    /// <summary>
    /// Gets the set of assemblies that need to be processed by the generator.
    /// </summary>
    /// <param name="args">The arguments for this invocation.</param>
    /// <returns>The set of assemblies that need to be processed by the generator.</returns>
    private static string[] GetAssembliesToProcess(InteropGeneratorArgs args)
    {
        // Local path assembly resolver just scoped to the full set of reference assemblies
        PathAssemblyResolver pathAssemblyResolver = new(args.ReferenceAssemblyPaths);

        HashSet<string> projectionFileNames = new(args.ReferenceAssemblyPaths.Length, StringComparer.OrdinalIgnoreCase);
        List<string> assembliesToProcess = new(args.ImplementationAssemblyPaths.Length);

        // Iterate through the reference assemblies first to filter them
        foreach (string path in args.ReferenceAssemblyPaths)
        {
            ModuleDefinition module = ModuleDefinition.FromFile(path, pathAssemblyResolver.ReaderParameters);

            // If the current assembly is a Windows Runtime reference assembly, we want to process it
            // All other reference assemblies are ignored: we want to inspect the actual implementation.
            if (module.Assembly is { IsWindowsRuntimeReferenceAssembly: true })
            {
                _ = projectionFileNames.Add(Path.GetFileName(path));

                assembliesToProcess.Add(path);
            }
        }

        // Iterate through all implementation assemblies, and track all of them except for
        // those that have a matching Windows Runtime projection assembly. For those, the
        // implementation assembly will just be the dummy implementation .dll generated by
        // the 'cswinrtimplgen' tool, which we don't need to process.
        foreach (string path in args.ImplementationAssemblyPaths)
        {
            if (!projectionFileNames.GetAlternateLookup<ReadOnlySpan<char>>().Contains(Path.GetFileName(path.AsSpan())))
            {
                assembliesToProcess.Add(path);
            }
        }

        return [.. assembliesToProcess];
    }
}

/// <summary>
/// Cached metadata names used when scanning for IID lookup references.
/// </summary>
file static class IidLookupNames
{
    /// <summary>The namespace of the IID lookup method's declaring type.</summary>
    public static readonly Utf8String TypeNamespace = "WindowsRuntime.InteropServices"u8;

    /// <summary>The name of the IID lookup method's declaring type.</summary>
    public static readonly Utf8String TypeName = "WindowsRuntimeMarshal"u8;

    /// <summary>The name of the IID lookup method.</summary>
    public static readonly Utf8String MethodName = "GetIid"u8;
}
