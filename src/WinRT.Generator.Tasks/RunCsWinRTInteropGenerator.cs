// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace Microsoft.NET.Build.Tasks;

/// <summary>
/// The custom MSBuild task that invokes the 'cswinrtinteropgen' tool.
/// </summary>
[MSBuildMultiThreadableTask]
public sealed class RunCsWinRTInteropGenerator : ToolTask
{
    /// <summary>
    /// The default marshalling mode, used when none is specified.
    /// </summary>
    private const string DefaultMarshallingMode = "minimal";

    /// <summary>
    /// The set of valid marshalling modes (compared case-insensitively).
    /// </summary>
    private static readonly string[] ValidMarshallingModes = ["all", "minimal", "strict"];

    /// <summary>
    /// Gets or sets the paths to assembly files that are reference assemblies, representing
    /// the entire surface area for compilation. These assemblies, specificaly the ones
    /// for Windows Runtime projections are the set of assemblies that will contribute
    /// to the interop .dll being generated.
    /// </summary>
    [Required]
    public ITaskItem[]? ReferenceAssemblyPaths { get; set; }

    /// <summary>
    /// Gets or sets the paths to implementation assembly files.
    /// These assemblies are the full set of assemblies
    /// that will contribute to the interop .dll being generated.
    /// </summary>
    [Required]
    public ITaskItem[]? ImplementationAssemblyPaths { get; set; }

    /// <summary>
    /// Gets or sets the path to the output assembly that was produced by the build (for the current project).
    /// </summary>
    /// <remarks>
    /// This property is an array, but it should only ever receive a single item.
    /// </remarks>
    [Required]
    public ITaskItem[]? OutputAssemblyPath { get; set; }

    /// <summary>
    /// Gets or sets the path to the WinRT Windows SDK projection assembly (i.e. <c>WinRT.Sdk.Projection.dll</c>).
    /// </summary>
    [Required]
    public ITaskItem? WinRTSdkProjectionAssemblyPath { get; set; }

    /// <summary>
    /// Gets or sets the path to the WinRT Windows SDK XAML projection assembly (i.e. <c>WinRT.Sdk.Xaml.Projection.dll</c>).
    /// </summary>
    public ITaskItem? WinRTSdkXamlProjectionAssemblyPath { get; set; }

    /// <summary>
    /// Gets or sets the path to the WinRT merged projection assembly (i.e. <c>WinRT.Projection.dll</c>).
    /// </summary>
    public ITaskItem? WinRTProjectionAssemblyPath { get; set; }

    /// <summary>
    /// Gets or sets the path to the WinRT merged component assembly generated for authoring scenarios (i.e. <c>WinRT.Component.dll</c>).
    /// </summary>
    public ITaskItem? WinRTComponentAssemblyPath { get; set; }

    /// <summary>
    /// Gets or sets the directory where the generated interop assembly will be placed.
    /// </summary>
    [Required]
    public string? InteropAssemblyDirectory { get; set; }

    /// <summary>
    /// Gets or sets the directory where the debug repro will be produced.
    /// </summary>
    /// <remarks>If not set, no debug repro will be produced.</remarks>
    public string? DebugReproDirectory { get; set; }

    /// <summary>
    /// Gets or sets the directory where the interop generator JSON log will be produced.
    /// </summary>
    /// <remarks>If not set, no log will be produced.</remarks>
    public string? LogDirectory { get; set; }

    /// <summary>
    /// Gets or sets the tools directory where the 'cswinrtinteropgen' tool is located.
    /// </summary>
    [Required]
    public string? CsWinRTToolsDirectory { get; set; }

    /// <summary>
    /// Gets or sets the architecture of 'cswinrtinteropgen' to use.
    /// </summary>
    /// <remarks>
    /// If not set, the architecture will be determined based on the current process architecture.
    /// </remarks>
    public string? CsWinRTToolsArchitecture { get; set; }

    /// <summary>
    /// Gets or sets whether to use <c>Windows.UI.Xaml</c> projections.
    /// </summary>
    /// <remarks>If not set, it will default to <see langword="false"/> (i.e. using <c>Microsoft.UI.Xaml</c> projections).</remarks>
    public bool UseWindowsUIXamlProjections { get; set; } = false;

    /// <summary>
    /// Gets or sets whether to emit default custom property provider entries for generated managed CCWs.
    /// </summary>
    /// <remarks>If not set, it will default to <see langword="true"/>.</remarks>
    public bool EnableDefaultCustomPropertyProviderSupport { get; set; } = true;

    /// <summary>
    /// Gets or sets whether to emit built-in CLR property descriptors when default custom property provider support is also enabled.
    /// </summary>
    /// <remarks>If not set, it will default to <see langword="false"/>.</remarks>
    public bool EnableBuiltInMappedTypeCustomPropertyProviderSupport { get; set; }

    /// <summary>
    /// Gets or sets the marshalling mode, controlling which assemblies are analyzed to discover
    /// user-defined/CCW/generic types (one of <c>"all"</c>, <c>"minimal"</c>, or <c>"strict"</c>).
    /// </summary>
    /// <remarks>If not set, it will default to <c>"minimal"</c> (i.e. analyzing every assembly except those from the BCL).</remarks>
    public string MarshallingMode { get; set; } = DefaultMarshallingMode;

    /// <summary>
    /// Gets or sets whether .NET Standard assemblies participate in interop discovery, including explicit opt-ins.
    /// </summary>
    /// <remarks>If not set, it will default to <see langword="true"/>.</remarks>
    public bool AnalyzeNetStandardAssemblies { get; set; } = true;

    /// <summary>
    /// Gets or sets the names of assemblies explicitly opted in for analysis, regardless of the marshalling mode.
    /// </summary>
    /// <remarks>Each item is an assembly name (the <c>.dll</c> extension and any directory are ignored).</remarks>
    public ITaskItem[]? MarshallingEnabledAssemblies { get; set; }

    /// <summary>
    /// Gets or sets the names of assemblies explicitly excluded from analysis, regardless of the marshalling mode.
    /// </summary>
    /// <remarks>Each item is an assembly name (the <c>.dll</c> extension and any directory are ignored).</remarks>
    public ITaskItem[]? MarshallingDisabledAssemblies { get; set; }

    /// <summary>
    /// Gets or sets whether to automatically generate the vtables for the list types used by 'NotifyCollectionChangedEventArgs'.
    /// </summary>
    /// <remarks>If not set, it will default to <see langword="true"/>.</remarks>
    public bool GenerateCollectionChangedListVtables { get; set; } = true;

    /// <summary>
    /// Gets whether to validate the assembly version of <c>WinRT.Runtime.dll</c>, to ensure it matches the generator.
    /// </summary>
    public bool ValidateWinRTRuntimeAssemblyVersion { get; set; } = true;

    /// <summary>
    /// Gets whether to validate that any references to <c>WinRT.Runtime.dll</c> version 2 are present across any assemblies.
    /// </summary>
    public bool ValidateWinRTRuntimeDllVersion2References { get; set; } = true;

    /// <summary>
    /// Gets whether to reuse a verified interop assembly when discovery and its emission dependencies are unchanged.
    /// </summary>
    public bool EnableIncrementalGeneration { get; set; } = true;

    /// <summary>
    /// Gets whether to treat warnings coming from 'cswinrtinteropgen' as errors (regardless of the global 'TreatWarningsAsErrors' setting).
    /// </summary>
    public bool TreatWarningsAsErrors { get; set; } = false;

    /// <summary>
    /// Gets or sets the maximum number of parallel tasks to use for execution.
    /// </summary>
    /// <remarks>If not set, the default will match the number of available processor cores.</remarks>
    public int MaxDegreesOfParallelism { get; set; } = -1;

    /// <summary>
    /// Gets or sets whether the interop generator uses Server GC. Empty selects automatically.
    /// </summary>
    public string? EnableServerGC { get; set; }

    /// <summary>
    /// Gets or sets additional arguments to pass to the tool.
    /// </summary>
    public ITaskItem[]? AdditionalArguments { get; set; }

    /// <inheritdoc/>
    protected override string ToolName => "cswinrtinteropgen.exe";

    /// <summary>
    /// Gets the effective item spec for the output assembly.
    /// </summary>
    private string EffectiveOutputAssemblyItemSpec => OutputAssemblyPath![0].ItemSpec;

    /// <inheritdoc/>
#if NET10_0_OR_GREATER
    [MemberNotNullWhen(true, nameof(ReferenceAssemblyPaths))]
    [MemberNotNullWhen(true, nameof(OutputAssemblyPath))]
    [MemberNotNullWhen(true, nameof(InteropAssemblyDirectory))]
    [MemberNotNullWhen(true, nameof(CsWinRTToolsDirectory))]
#endif
    protected override bool ValidateParameters()
    {
        if (!base.ValidateParameters())
        {
            return false;
        }

        if (ReferenceAssemblyPaths is not { Length: > 0 })
        {
            Log.LogWarning("Invalid 'ReferenceAssemblyPaths' input(s).");

            return false;
        }

        if (ImplementationAssemblyPaths is not { Length: > 0 })
        {
            Log.LogWarning("Invalid 'ImplementationAssemblyPaths' input(s).");

            return false;
        }

        if (OutputAssemblyPath is not { Length: 1 })
        {
            Log.LogWarning("Invalid 'OutputAssemblyPath' input.");

            return false;
        }

        if (WinRTSdkProjectionAssemblyPath is null)
        {
            Log.LogWarning("Invalid 'WinRTSdkProjectionAssemblyPath' input.");

            return false;
        }

        if (InteropAssemblyDirectory is null || !Directory.Exists(TaskEnvironment.TryGetAbsolutePath(InteropAssemblyDirectory)))
        {
            Log.LogWarning("Generated assembly directory '{0}' is invalid or does not exist.", InteropAssemblyDirectory);

            return false;
        }

        if (DebugReproDirectory is not null && !Directory.Exists(TaskEnvironment.TryGetAbsolutePath(DebugReproDirectory)))
        {
            Log.LogWarning("Debug repro directory '{0}' is invalid or does not exist.", DebugReproDirectory);

            return false;
        }

        if (LogDirectory is not null && !Directory.Exists(TaskEnvironment.TryGetAbsolutePath(LogDirectory)))
        {
            Log.LogError("Interop generator log directory '{0}' is invalid or does not exist.", LogDirectory);

            return false;
        }

        if (CsWinRTToolsDirectory is null || !Directory.Exists(TaskEnvironment.TryGetAbsolutePath(CsWinRTToolsDirectory)))
        {
            Log.LogWarning("Tools directory '{0}' is invalid or does not exist.", CsWinRTToolsDirectory);

            return false;
        }

        if (CsWinRTToolsArchitecture is not null &&
            !CsWinRTToolsArchitecture.Equals("x86", StringComparison.OrdinalIgnoreCase) &&
            !CsWinRTToolsArchitecture.Equals("x64", StringComparison.OrdinalIgnoreCase) &&
            !CsWinRTToolsArchitecture.Equals("arm64", StringComparison.OrdinalIgnoreCase) &&
            !CsWinRTToolsArchitecture.Equals("AnyCPU", StringComparison.OrdinalIgnoreCase))
        {
            Log.LogWarning("Tools architecture '{0}' is invalid (it must be 'x86', 'x64', 'arm64', or 'AnyCPU').", CsWinRTToolsArchitecture);

            return false;
        }

        // The degrees of parallelism matches the semantics of the 'MaxDegreesOfParallelism' property of 'Parallel.For'. That is, it must either be exactly '-1', which is a special
        // value meaning "use as many parallel threads as the runtime deems appropriate", or it must be set to a positive integer, to explicitly control the number of threads.
        // See: https://learn.microsoft.com/dotnet/api/system.threading.tasks.paralleloptions.maxdegreeofparallelism#system-threading-tasks-paralleloptions-maxdegreeofparallelism.
        if (MaxDegreesOfParallelism is not (-1 or > 0))
        {
            Log.LogWarning("Invalid 'MaxDegreesOfParallelism' value. It must be '-1' or greater than '0' (but was '{0}').", MaxDegreesOfParallelism);

            return false;
        }

        // The marshalling mode must be one of the well-known values (compared case-insensitively).
        if (!IsValidMarshallingMode(MarshallingMode))
        {
            Log.LogWarning("Invalid 'MarshallingMode' value '{0}'. It must be one of 'all', 'minimal', or 'strict'.", MarshallingMode);

            return false;
        }

        // The GC mode must be empty for automatic selection or a valid boolean override
        if (!string.IsNullOrEmpty(EnableServerGC) && !bool.TryParse(EnableServerGC, out _))
        {
            Log.LogError("Invalid 'CsWinRTEnableInteropGeneratorServerGC' value '{0}'. It must be empty (automatic), 'true', or 'false'.", EnableServerGC);

            return false;
        }

        return true;
    }

    /// <inheritdoc/>
    protected override ProcessStartInfo GetProcessStartInfo(string pathToTool, string commandLineCommands, string responseFileSwitch)
    {
        ProcessStartInfo startInfo = base.GetProcessStartInfo(pathToTool, commandLineCommands, responseFileSwitch);

        // 'ToolTask' uses the tool path as is, so a relative 'ToolPath' would be resolved against the current directory of the MSBuild process
        startInfo.ResolveFileName(TaskEnvironment);

        // Set the child's GC mode: explicit property first, existing environment next, otherwise automatic selection
        if (!string.IsNullOrEmpty(EnableServerGC))
        {
            startInfo.EnvironmentVariables["DOTNET_gcServer"] = bool.Parse(EnableServerGC) ? "1" : "0";
        }
        else if (!startInfo.EnvironmentVariables.ContainsKey("DOTNET_gcServer") ||
                 string.IsNullOrEmpty(startInfo.EnvironmentVariables["DOTNET_gcServer"]))
        {
            bool enabled = InteropGeneratorGCPolicy.ShouldUseServerGC();

            startInfo.EnvironmentVariables["DOTNET_gcServer"] = enabled ? "1" : "0";
        }

        Log.LogMessage(MessageImportance.Low, "Interop generator DOTNET_gcServer={0}.", startInfo.EnvironmentVariables["DOTNET_gcServer"]);

        return startInfo;
    }

    /// <summary>
    /// Checks whether a given marshalling mode value is valid (i.e. one of the well-known values).
    /// </summary>
    /// <param name="marshallingMode">The marshalling mode value to check.</param>
    /// <returns>Whether <paramref name="marshallingMode"/> is a valid marshalling mode.</returns>
    private static bool IsValidMarshallingMode(string marshallingMode)
    {
        foreach (string validMode in ValidMarshallingModes)
        {
            if (validMode.Equals(marshallingMode, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    [SuppressMessage("Style", "IDE0072", Justification = "We always use 'x86' as a fallback for all other CPU architectures.")]
    protected override string GenerateFullPathToTool()
    {
        string? effectiveArchitecture = CsWinRTToolsArchitecture;
        string toolsDirectory = TaskEnvironment.TryGetAbsolutePath(CsWinRTToolsDirectory)!;

        // Special case for when 'AnyCPU' is specified (mostly for testing scenarios).
        // We just reuse the exact input directory and assume the architecture matches.
        // This makes it easy to run the task against a local build of 'cswinrtinteropgen'.
        if (effectiveArchitecture?.Equals("AnyCPU", StringComparison.OrdinalIgnoreCase) is true)
        {
            return Path.Combine(toolsDirectory, ToolName);
        }

        // If the architecture is not specified, determine it based on the current process architecture
        effectiveArchitecture ??= RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            _ => "x64"
        };

        // The tool is inside an architecture-specific subfolder, as it's a native binary
        string architectureDirectory = $"win-{effectiveArchitecture}";

        return Path.Combine(toolsDirectory, architectureDirectory, ToolName);
    }

    /// <inheritdoc/>
    protected override string GenerateResponseFileCommands()
    {
        StringBuilder args = new();

        IEnumerable<string> referenceAssemblyPaths = ReferenceAssemblyPaths!.Select(static path => path.ItemSpec);
        string referenceAssemblyPathsArg = string.Join(",", referenceAssemblyPaths);

        IEnumerable<string> implementationAssemblyPaths = ImplementationAssemblyPaths!.Select(static path => path.ItemSpec);
        string implementationAssemblyPathsArg = string.Join(",", implementationAssemblyPaths);

        AppendResponseFileCommand(args, "--reference-assembly-paths", referenceAssemblyPathsArg);
        AppendResponseFileCommand(args, "--implementation-assembly-paths", implementationAssemblyPathsArg);
        AppendResponseFileCommand(args, "--output-assembly-path", EffectiveOutputAssemblyItemSpec);
        AppendResponseFileCommand(args, "--winrt-sdk-projection-assembly-path", WinRTSdkProjectionAssemblyPath!.ItemSpec);
        AppendResponseFileOptionalCommand(args, "--winrt-sdk-xaml-projection-assembly-path", WinRTSdkXamlProjectionAssemblyPath?.ItemSpec);
        AppendResponseFileOptionalCommand(args, "--winrt-projection-assembly-path", WinRTProjectionAssemblyPath?.ItemSpec);
        AppendResponseFileOptionalCommand(args, "--winrt-component-assembly-path", WinRTComponentAssemblyPath?.ItemSpec);
        AppendResponseFileCommand(args, "--generated-assembly-directory", InteropAssemblyDirectory!);
        AppendResponseFileOptionalCommand(args, "--debug-repro-directory", DebugReproDirectory);
        AppendResponseFileOptionalCommand(args, "--log-directory", LogDirectory);
        AppendResponseFileCommand(args, "--use-windows-ui-xaml-projections", UseWindowsUIXamlProjections.ToString());
        AppendResponseFileCommand(args, "--enable-default-custom-property-provider-support", EnableDefaultCustomPropertyProviderSupport.ToString());
        AppendResponseFileCommand(args, "--enable-built-in-mapped-type-custom-property-provider-support", EnableBuiltInMappedTypeCustomPropertyProviderSupport.ToString());
        AppendResponseFileCommand(args, "--marshalling-mode", MarshallingMode);
        AppendResponseFileCommand(args, "--analyze-net-standard-assemblies", AnalyzeNetStandardAssemblies.ToString());
        AppendResponseFileOptionalCommand(args, "--marshalling-enabled-assembly-names", MarshallingEnabledAssemblies);
        AppendResponseFileOptionalCommand(args, "--marshalling-disabled-assembly-names", MarshallingDisabledAssemblies);
        AppendResponseFileCommand(args, "--generate-collection-changed-list-vtables", GenerateCollectionChangedListVtables.ToString());
        AppendResponseFileCommand(args, "--validate-winrt-runtime-assembly-version", ValidateWinRTRuntimeAssemblyVersion.ToString());
        AppendResponseFileCommand(args, "--validate-winrt-runtime-dll-version-2-references", ValidateWinRTRuntimeDllVersion2References.ToString());
        AppendResponseFileCommand(args, "--enable-incremental-generation", EnableIncrementalGeneration.ToString());
        AppendResponseFileCommand(args, "--treat-warnings-as-errors", TreatWarningsAsErrors.ToString());
        AppendResponseFileCommand(args, "--max-degrees-of-parallelism", MaxDegreesOfParallelism.ToString());

        // Add any additional arguments that are not statically known
        foreach (ITaskItem additionalArgument in AdditionalArguments ?? [])
        {
            _ = args.AppendLine(additionalArgument.ItemSpec);
        }

        return args.ToString();
    }

    /// <summary>
    /// Appends a command line argument to the response file arguments, with the right format.
    /// </summary>
    /// <param name="args">The command line arguments being built.</param>
    /// <param name="commandName">The command name to append.</param>
    /// <param name="commandValue">The command value to append.</param>
    private static void AppendResponseFileCommand(StringBuilder args, string commandName, string commandValue)
    {
        _ = args.Append($"{commandName} ").AppendLine(commandValue);
    }

    /// <summary>
    /// Appends an optional command line argument to the response file arguments, with the right format.
    /// </summary>
    /// <param name="args">The command line arguments being built.</param>
    /// <param name="commandName">The command name to append.</param>
    /// <param name="commandValue">The optional command value to append.</param>
    /// <remarks>This method will not append the command if <paramref name="commandValue"/> is <see langword="null"/>.</remarks>
    private static void AppendResponseFileOptionalCommand(StringBuilder args, string commandName, string? commandValue)
    {
        if (commandValue is not null)
        {
            AppendResponseFileCommand(args, commandName, commandValue);
        }
    }

    /// <summary>
    /// Appends an optional command line argument, with a comma-separated list of item specs as its value, to the response file arguments.
    /// </summary>
    /// <param name="args">The command line arguments being built.</param>
    /// <param name="commandName">The command name to append.</param>
    /// <param name="commandItems">The optional items whose item specs to append as a comma-separated list.</param>
    /// <remarks>This method will not append the command if <paramref name="commandItems"/> is <see langword="null"/> or empty.</remarks>
    private static void AppendResponseFileOptionalCommand(StringBuilder args, string commandName, ITaskItem[]? commandItems)
    {
        if (commandItems is { Length: > 0 })
        {
            AppendResponseFileCommand(args, commandName, string.Join(",", commandItems.Select(static item => item.ItemSpec)));
        }
    }
}