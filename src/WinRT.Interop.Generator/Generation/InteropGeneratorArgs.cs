// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.ComponentModel;
using System.Threading;
using WindowsRuntime.Generator;
using WindowsRuntime.Generator.Attributes;

namespace WindowsRuntime.InteropGenerator.Generation;

/// <summary>
/// Input parameters for <see cref="InteropGenerator"/>.
/// </summary>
internal sealed class InteropGeneratorArgs : IGeneratorArgs
{
    /// <summary>Gets the input reference .dll paths.</summary>
    [CommandLineArgumentName("--reference-assembly-paths")]
    public required string[] ReferenceAssemblyPaths { get; init; }

    /// <summary>Gets the input implementation .dll paths.</summary>
    [CommandLineArgumentName("--implementation-assembly-paths")]
    public required string[] ImplementationAssemblyPaths { get; init; }

    /// <summary>Gets the path of the assembly that was built.</summary>
    [CommandLineArgumentName("--output-assembly-path")]
    public required string OutputAssemblyPath { get; init; }

    /// <summary>Gets the path of the <c>WinRT.Sdk.Projection.dll</c> assembly.</summary>
    [CommandLineArgumentName("--winrt-sdk-projection-assembly-path")]
    public required string WinRTSdkProjectionAssemblyPath { get; init; }

    /// <summary>Gets the path of the <c>WinRT.Sdk.Xaml.Projection.dll</c> assembly, if available.</summary>
    [CommandLineArgumentName("--winrt-sdk-xaml-projection-assembly-path")]
    public string? WinRTSdkXamlProjectionAssemblyPath { get; init; }

    /// <summary>Gets the path of the <c>WinRT.Projection.dll</c> assembly.</summary>
    [CommandLineArgumentName("--winrt-projection-assembly-path")]
    public string? WinRTProjectionAssemblyPath { get; init; }

    /// <summary>Gets the path of the <c>WinRT.Component.dll</c> assembly, if available.</summary>
    [CommandLineArgumentName("--winrt-component-assembly-path")]
    public string? WinRTComponentAssemblyPath { get; init; }

    /// <summary>Gets the directory to use to place the generated assembly.</summary>
    [CommandLineArgumentName("--generated-assembly-directory")]
    public required string GeneratedAssemblyDirectory { get; init; }

    /// <summary>Gets whether to use <c>Windows.UI.Xaml</c> projections.</summary>
    [CommandLineArgumentName("--use-windows-ui-xaml-projections")]
    public required bool UseWindowsUIXamlProjections { get; init; }

    /// <summary>Gets whether to emit default custom property provider entries for generated managed CCWs.</summary>
    /// <remarks>Defaults to <see langword="true"/> when not specified in the response file.</remarks>
    [CommandLineArgumentName("--enable-default-custom-property-provider-support")]
    [DefaultValue(true)]
    public bool EnableDefaultCustomPropertyProviderSupport { get; init; }

    /// <summary>Gets whether to emit built-in CLR property descriptors when default custom property provider support is also enabled.</summary>
    /// <remarks>Defaults to <see langword="false"/> when not specified in the response file.</remarks>
    [CommandLineArgumentName("--enable-built-in-mapped-type-custom-property-provider-support")]
    [DefaultValue(false)]
    public bool EnableBuiltInMappedTypeCustomPropertyProviderSupport { get; init; }

    /// <summary>Gets the marshalling mode, controlling which assemblies are analyzed to discover user-defined/CCW/generic types.</summary>
    /// <remarks>Defaults to <see cref="CsWinRTMarshallingMode.Minimal"/> when not specified in the response file.</remarks>
    [CommandLineArgumentName("--marshalling-mode")]
    [DefaultValue(CsWinRTMarshallingMode.Minimal)]
    public CsWinRTMarshallingMode MarshallingMode { get; init; }

    /// <summary>Gets whether .NET Standard assemblies participate in interop discovery, including explicit opt-ins.</summary>
    /// <remarks>Defaults to <see langword="true"/> when not specified in the response file.</remarks>
    [CommandLineArgumentName("--analyze-net-standard-assemblies")]
    [DefaultValue(true)]
    public bool AnalyzeNetStandardAssemblies { get; init; } = true;

    /// <summary>Gets the names of assemblies explicitly opted in for analysis, regardless of the marshalling mode.</summary>
    /// <remarks>
    /// Each entry is an assembly name (the <c>.dll</c> extension and any directory are ignored). This lets users
    /// analyze specific assemblies without switching to a broader marshalling mode. Defaults to an empty array.
    /// </remarks>
    [CommandLineArgumentName("--marshalling-enabled-assembly-names")]
    public string[] MarshallingEnabledAssemblyNames { get; init; } = [];

    /// <summary>Gets the names of assemblies explicitly excluded from discovery, regardless of the marshalling mode.</summary>
    /// <remarks>
    /// Each entry is an assembly name (the <c>.dll</c> extension and any directory are ignored).
    /// Exclusions take precedence over explicit opt-ins. Defaults to an empty array.
    /// </remarks>
    [CommandLineArgumentName("--marshalling-disabled-assembly-names")]
    public string[] MarshallingDisabledAssemblyNames { get; init; } = [];

    /// <summary>Gets whether to automatically generate the vtables for the list types used by <c>NotifyCollectionChangedEventArgs</c>.</summary>
    /// <remarks>Defaults to <see langword="true"/> when not specified in the response file.</remarks>
    [CommandLineArgumentName("--generate-collection-changed-list-vtables")]
    [DefaultValue(true)]
    public bool GenerateCollectionChangedListVtables { get; init; }

    /// <summary>Gets whether to validate the assembly version of <c>WinRT.Runtime.dll</c>, to ensure it matches the generator.</summary>
    [CommandLineArgumentName("--validate-winrt-runtime-assembly-version")]
    public required bool ValidateWinRTRuntimeAssemblyVersion { get; init; }

    /// <summary>Gets whether to validate that any references to <c>WinRT.Runtime.dll</c> version 2 are present across any assemblies.</summary>
    [CommandLineArgumentName("--validate-winrt-runtime-dll-version-2-references")]
    public required bool ValidateWinRTRuntimeDllVersion2References { get; init; }

    /// <summary>Gets whether to reuse a verified interop assembly when discovery and its emission dependencies are unchanged.</summary>
    [CommandLineArgumentName("--enable-incremental-generation")]
    public required bool EnableIncrementalGeneration { get; init; }

    /// <summary>Gets whether to treat warnings coming from 'cswinrtinteropgen' as errors (regardless of the global 'TreatWarningsAsErrors' setting).</summary>
    [CommandLineArgumentName("--treat-warnings-as-errors")]
    public required bool TreatWarningsAsErrors { get; init; }

    /// <summary>Gets the maximum number of parallel tasks to use for execution.</summary>
    [CommandLineArgumentName("--max-degrees-of-parallelism")]
    public required int MaxDegreesOfParallelism { get; init; }

    /// <inheritdoc/>
    public required CancellationToken Token { get; init; }

    /// <inheritdoc/>
    [CommandLineArgumentName("--debug-repro-directory")]
    public string? DebugReproDirectory { get; init; }

    /// <summary>Gets the directory in which to write a JSON report of the generated interop code, if requested.</summary>
    [CommandLineArgumentName("--log-directory")]
    public string? LogDirectory { get; init; }

    /// <summary>
    /// Gets the effective worker limit, resolving the default to the processor count.
    /// </summary>
    /// <returns>The configured limit, or <see cref="Environment.ProcessorCount"/> when it is -1.</returns>
    public int GetEffectiveMaxDegreesOfParallelism()
    {
        return MaxDegreesOfParallelism == -1 ? Environment.ProcessorCount : MaxDegreesOfParallelism;
    }
}
