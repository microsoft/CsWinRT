# CsWinRT 3.0 — Copilot instructions

Trust these instructions and only search the repo when they are incomplete or turn out to be wrong (if so, fix them with the `update-copilot-instructions` skill). Path-specific rules for the runtime, the source generator, the CLI build tools and the MSBuild integration live in `.github/instructions/*.instructions.md`; task workflows live in `.github/skills/` (notably `testing`, `interop-generator`, `diagnostic-analyzer`, `feature-switch`, `pull-request`).

## Overview

- CsWinRT (C#/WinRT) is the Windows Runtime interop stack for C#. This branch (`staging/3.0`) is CsWinRT 3.0: a ground-up redesign for .NET 10 and C# 14, with trimming and Native AOT as hard requirements (all vtables and COM interface entries are meant to be pre-initialized by ILC into readonly data). It is intentionally incompatible with CsWinRT 2.x.
- A Windows TFM with revision `1` (e.g. `net10.0-windows10.0.26100.1`) selects CsWinRT 3.0, revision `0` selects 2.x. For revision `1` the .NET SDK defines `CSWINRT3_0` for conditional compilation and warns `NETSDK1229` (suppressed in `src/Directory.Build.props`).
- The solution is `src/cswinrt.slnx`. `src/Tests/SmokeTests` is outside it: it is built against the packed NuGet package by `run-smoke-tests.ps1`, and its own `Directory.Build.*` shadow the repo's. `src/Perf`, most of `src/Samples`, and the docs marked as not updated for 3.0 (`docs/hosting.md`, `docs/versioning.md`) are not a reference for 3.0 behavior. Design and user-facing behavior: `docs/cswinrt3.0-spec.md`, `docs/usage.md` (incl. the MSBuild property table), `docs/authoring.md`, `docs/aot-trimming.md`.

## Build, test, and validate

### Prerequisites

- Windows, Visual Studio 2026 with the C++ build tools for each target architecture (`VC.Tools.x86.x64`, plus `VC.Tools.ARM64` for arm64). Native AOT publishing (the CLI tools, AOT tests) finds them through `vswhere.exe` in its standard install folder, so it doesn't need a developer prompt.
- MSBuild 18.7 or later: the tasks use its multithreading APIs, and `_CsWinRTValidateMSBuildVersion` (`nuget/Microsoft.Windows.CsWinRT.targets`) fails older builds, in-repo ones included.
- .NET 10 SDK. CI pins `10.0.402` (`.github/workflows/product.yml` rewrites `global.json`; `src\build.cmd` uses the same version). The checked-in `global.json` only pins `MSTest.Sdk` and selects the Microsoft.Testing.Platform runner. x86/arm64 builds of `WinRT.Host` need the matching-architecture SDK under `%DOTNET_ROOT%\<arch>` (nethost, see `product.yml`).
- `src\TestWinRT` must exist for every project that imports `src/Directory.Build.targets` (`CsWinRTCheckDependencies`; `SmokeTests` bypass it). It is a plain clone, not a submodule: `src\get_testwinrt.cmd` clones microsoft/TestWinRT, then runs `git checkout -f master` and `git reset --hard` to a pinned commit. The default `src\build.cmd` mode calls it, so save any local TestWinRT changes first.
- PowerShell 7 (`pwsh`) for the smoke tests.

### Commands

Run from the repo root. Commands use `cmd.exe` syntax (Developer Command Prompt); in PowerShell use `$env:NAME='value'` instead of `set`, quote `"/p:..."` arguments containing `;`, and use `$PWD` instead of `%CD%`.

- Full dev build: `src\build.cmd [x64|x86|arm64|all] [Release|Debug]` (default `x64 Release`) from a VS 2026 Developer Command Prompt (it aborts unless `msbuild` 18.x is on `PATH`). It builds `src\cswinrt.slnx` with `PublishBuildTool=true;BuildToolArch=<platform>`, builds the `WinRT.Runtime` reference assembly, packs into `src\_build\<platform>\<config>\cswinrt\bin\`, then runs the smoke tests (x64 only; `set cswinrt_run_smoke_tests=false` skips them). It does not run unit or functional tests.
- Product build, as PR CI does: `set cswinrt_skip_package=true`, then `src\build.cmd x64 Release 3.0.0.0 3.0.0-local.0 3.0.0.0 product`. Release only; it sets up the VS environment itself, builds `src\cswinrt.product.slnf`, stages `artifacts\product` and writes binlogs to `artifacts\logs`. The `productpackage` mode packs it and needs `nuget.exe` on `PATH`.
- `UnitTest`, as CI does: `pwsh build\scripts\Test-CsWinRTUnitTest.ps1 -Runtime jit -PackageVersion 3.0.0-local.0` (or `-Runtime aot`); x64 Release, results in `artifacts\test-results`.
- Generator tests (`WinMDGeneratorTest`, `ImplGeneratorTest`, `ProjectionWriterTest`, `InteropGeneratorTest`) build their tool through a `ProjectReference` and work standalone: `dotnet test --project src\Tests\<Name>\<Name>.csproj -c Release -p:Platform=x64`. In Release x64, `ProjectionWriterTest` also runs Native AOT publishes (`-p:CSWINRT_TEST_GENERIC_MARSHALLERS_AOT=0` skips them).
- Other MSTest projects (`SourceGeneratorTest`, `UnitTest`, ...): after a Release x64 solution build, the same command plus `--no-build` (as `build/AzurePipelineTemplates/CsWinRT-Test-Steps.yml` does).
- One functional (trimming/AOT) test: build the Release x64 solution first (the tests reach the CLI tools only through solution `BuildDependency` entries), then restore, publish and run; success is exit code `100`. Restore separately, because passing `TargetFramework` to restore leaks into project references:
  - `msbuild /t:restore /p:Platform=x64;Configuration=Release;RuntimeIdentifier=win-x64;GenerateTestProjection=true;SolutionDir=%CD%\src\ src\Tests\FunctionalTests\<Name>\<Name>.csproj`
  - the same with `/t:publish` and `TargetFramework=net10.0;PublishBuildTool=true;BuildToolArch=x64` added
  - `src\Tests\FunctionalTests\<Name>\bin\Release\net10.0\win-x64\publish\<Name>.exe` (CI also runs `NativeExposedType.exe --rcw-first`, see `CsWinRT-FunctionalTest-Steps.yml`)
- Visual Studio inner loop: `src\get_testwinrt.cmd`, `src\build-tasks.cmd [Debug|Release] [x64]` (default `Debug`; build the configuration you will use), then open `src\cswinrt.dev.slnf`, which excludes `WinRT.Generator.Tasks`. Re-run `build-tasks.cmd` after editing the tasks.
- `WinRT.Runtime` reference assembly: `dotnet build src\WinRT.Runtime\WinRT.Runtime.csproj -c Release -p:CsWinRTBuildReferenceAssembly=true -p:BaseOutputPath=<scratch dir>\` (a separate `BaseOutputPath`, as CI uses, keeps it from overwriting the implementation in `bin\`).

Which tests cover what (details in the `testing` skill): runtime, projection and marshalling changes → `UnitTest` and `FunctionalTests` (Native AOT); source generator and analyzers → `SourceGeneratorTest`; a CLI tool → its `*GeneratorTest`/`ProjectionWriterTest`; the package, `nuget/` targets or the reference assembly → `SmokeTests` (via `src\build.cmd`).

CI: PRs run `.github/workflows/product.yml` (Release product build for x86/x64/arm64, pack, `UnitTest` on JIT and Native AOT; no precompiled SDK projections and no smoke tests). The Azure Pipelines templates under `build/AzurePipelineTemplates/` build the full `src/cswinrt.slnx` and run the other suites. Before finishing, build in Release: warnings are errors only in Release for most projects (`src/Directory.Build.props`), so a clean Debug build proves nothing.

### Known failure modes

- `This solution requires the TestWinRT repo` → run `src\get_testwinrt.cmd`.
- `Visual Studio 2026 MSBuild is required` → use a VS 2026 Developer Command Prompt (or the `product` mode).
- `MSB3027` (file locked) on `WinRT.Generator.Tasks.dll` → a long-lived MSBuild process loaded the tasks via `UsingTask`; the error names it. Visual Studio and `MSBuild.exe` load `bin\<Config>\net472\`, `dotnet` loads `bin\<Config>\net10.0\` (`src/Directory.Build.props`). Close the owning Visual Studio instance or run `dotnet build-server shutdown` for `dotnet` nodes, use `-nr:false` to avoid it next time, then rebuild the tasks for the configuration you build (`src\build-tasks.cmd Release`). Don't work around it by changing how the tasks are loaded.
- Tools behave like an old version → the tasks run the tools from `Cs*EffectiveToolsDirectory` (`src/Directory.Build.props`): `src\WinRT.<Tool>\bin\<Config>\net10.0\`, or its `win-<BuildToolArch>\` subfolder when `BuildToolArch` is set. That subfolder is only refreshed by a build with `PublishBuildTool=true` (which sets the tool's `RuntimeIdentifier`); builds that pass only `BuildToolArch` (as several `build.cmd` modes do) consume what was published before. After editing a tool, rebuild it with `PublishBuildTool=true` before consuming it with `BuildToolArch`.
- Standalone builds of `src\Projections\*` or of tests that use in-repo projections fail or use stale tools → they don't reference the CLI tools or `WinRT.Internal` (at most `WinRT.Generator.Tasks`): that ordering exists only as `BuildDependency` entries in `src/cswinrt.slnx`. Build the solution first.
- Projection changes have no effect in Debug → `src\Projections` only regenerate sources when `GenerateTestProjection=true`, which defaults to `true` only in Release.

## Architecture

- Library build (a projection shipped as a NuGet package): `cswinrtprojectionrefgen` (`src/WinRT.Projection.Ref.Generator`, run by the `CsWinRTGenerateProjection` target) turns `.winmd` files into C# sources, `csc` compiles them into the reference projection (`ref/<tfm>`), and `cswinrtimplgen` (`src/WinRT.Impl.Generator`) emits the forwarder (`lib/<tfm>`); the `.winmd` files ship under `metadata/`.
- App build (`_CsWinRTGenerateAssemblies` in `nuget/Microsoft.Windows.CsWinRT.CsWinRTGen.targets`, after `Compile`, on every build, not only publish): the app compiles against reference projections and deploys the forwarders. `cswinrtprojectiongen` (`src/WinRT.Projection.Generator`) generates the implementations: `WinRT.Sdk.Projection.dll` (Windows SDK), `WinRT.Sdk.Xaml.Projection.dll` (only with `CsWinRTUseWindowsUIXamlProjections=true`), `WinRT.Projection.dll` (all other metadata) and `WinRT.Component.dll` (referenced C# components). Then `cswinrtinteropgen` (`src/WinRT.Interop.Generator`) analyzes all of them plus the app and emits `WinRT.Interop.dll` with all marshalling code, as IL.
- Both projection tools run the `src/WinRT.Projection.Writer` library in-process. `cswinrtwinmdgen` (`src/WinRT.WinMD.Generator`) writes the `.winmd` of C# components (`CsWinRTComponent=true`) after `CoreCompile`. All tools share `src/WinRT.Generator.Core` and are launched by the MSBuild tasks in `src/WinRT.Generator.Tasks`.
- Official packages carry precompiled SDK projections under `impl/net10/<SDK build>/` (built by `src/WinRT.Sdk.Projection` for the SDK builds listed in `src\build.cmd`, when `cswinrt_generate_sdk_projection=true`); one matching the build number of the app's target platform version is copied instead of generated.
- Non-obvious projects: `src/WinRT.Internal` produces `WindowsRuntime.Internal.winmd` (Windows SDK COM interop interfaces such as `IPrintManagerInterop`, projected as `internal`); `src/Authoring/WinRT.Host` (C++) and `WinRT.Host.Shim` host managed components for native callers; `src/WinRT.SourceGenerator` builds `WinRT.SourceGenerator.dll` (generators and `CSWINRT2xxx` analyzers). `src/Projections`, `src/Tests`, `src/Benchmarks` and `src/TestWinRT` are not shipped.

## Why reference projections?

- CsWinRT 2.x baked projection implementations into every library's .dll, so an app could only benefit from CsWinRT improvements once every library it used re-shipped with the new version, and CsWinRT had to keep supporting every historical internal API shape (changing them crashed existing projections at runtime), which blocked meaningful optimizations.
- In 3.0, libraries ship a reference projection (the Windows Runtime API surface, no implementation logic) and a forwarder with the same name, version and public key (only type forwards). The app build generates the real implementation with the app's CsWinRT version.
- So apps upgrade CsWinRT independently of libraries, libraries don't re-ship for CsWinRT changes, and CsWinRT can change projection internals in any release. That is why the pipeline needs the impl generator and the projection generator: don't "simplify" it into shipping implementations in library packages.

## Why the interop generator?

- To pre-initialize all vtables and COM interface data at publish time, CsWinRT must know every type that can cross the Windows Runtime boundary and generate its marshalling code ahead of time. A source generator only sees one project at a time, which causes:
  1. Duplicated marshalling code when several assemblies use the same generic instantiation (e.g. `IList<string>`), a known size problem in 2.x.
  2. Type map conflicts: the .NET 10 interop type map APIs reject duplicate keys, so two assemblies registering the same instantiation would fail at publish time.
- `cswinrtinteropgen` runs after all assemblies are compiled and sees the whole app, producing one deduplicated `WinRT.Interop.dll`.
- It emits IL rather than C# because it must reach non-public types in other assemblies via `[IgnoresAccessChecksTo]` (not expressible in C#), so user types get marshalling support without being `partial`; and because this analysis in a source generator would be incomplete and very expensive (the IDE cost of the 2.x generator is what `docs/cswinrt3.0-spec.md` set out to remove).

## Reference assembly and the two strategies for implementation-only API

- `WinRT.Runtime` is built twice: the implementation (`lib/net10.0`) and, with `CsWinRTBuildReferenceAssembly=true`, a stripped reference assembly (`ref/net10.0`). User code, source generator output and reference projections compile against the reference assembly; `cswinrtprojectiongen` and `cswinrtinteropgen` compile against the implementation (`CsWinRTSwapRuntimeReferenceAssembly` in `CsWinRTGen.targets`). Only version-matched generated code may touch implementation details, which is what lets CsWinRT change them freely.
- In-repo builds reference the implementation (via `ProjectReference`, or a `HintPath` in `WinRT.Sdk.Projection`; `CsWinRTSwapRuntimeReferenceAssembly=false` in `src/Directory.Build.props`), so normal repo builds and tests cannot catch a broken reference surface. Only the reference build and `SmokeTests` do: run them when changing runtime API surface or code generated against it.
- Strategy 1, strip (default): keep the API out of the reference assembly. Use it for anything only reached at runtime or from code compiled against the implementation.
- Strategy 2, public but hidden (exception): when generated code compiled against the reference assembly names the type, stripping it breaks that compilation (`CS0234`/`CS0246`). Keep it there and, only in the reference build, mark it `[Obsolete]` with a `CSWINRT3xxx` diagnostic ID plus `[EditorBrowsable(Never)]`; the generated code suppresses the diagnostic. Mechanics and the current cases: `.github/instructions/runtime.instructions.md`.

## Conventions

- Shared defaults from `src/Directory.Build.props`/`.targets` (projects may override them, e.g. `WinRT.Internal` disables nullable, `WinRT.Generator.Tasks` keeps runtime marshalling): C# 14, unsafe code allowed, and for `net10.0` projects `DisableRuntimeMarshalling` plus `[module: SkipLocalsInit]` when unsafe code is allowed. Interop signatures must therefore be blittable, and `stackalloc` buffers are not zeroed.
- Product projects (names starting with `WinRT.`) enforce code style in build (`AnalysisLevelStyle=latest-all` and `.editorconfig`: MIT file header, file-scoped namespaces, no unnecessary `this.`) and generate XML docs, so every publicly visible member needs XML documentation.
- Package versions live in `src/Directory.Packages.props` (central package management). Use `VersionOverride` only for deliberate pins, as the source generator (Roslyn) and the tasks (MSBuild) do.
- `nuget.config` clears all sources and uses only the `CsWinRTDependencies` feed: don't add sources (e.g. nuget.org) to fix a restore.
- Namespaces: `WindowsRuntime.*` (e.g. `WindowsRuntime.InteropServices`); ABI and marshalling types live under `ABI.<original namespace>`.
- Single-line implementation comments inside functions do not end with a period.
- Markdown: one paragraph per source line (no manual wrapping), sentence-case headings, "Windows Runtime" (not "WinRT") in prose except in type/project/tool names, `.dll` in lowercase.

## Boundaries

- Never hand-edit generated files: the `*.g.cs` next to each `.tt` template (edit the `.tt`, regenerate with Visual Studio's T4 `TextTemplatingFileGenerator`, commit both), `Generated Files/` under projection projects, or `CsWinRTProjectionSources/` from the projection generator. Fix the generator instead.
- Never disable `TreatWarningsAsErrors`/`CodeAnalysisTreatWarningsAsErrors` or add `NoWarn`/`WarningsNotAsErrors` just to get a build green. `RS0030` (an implementation-only symbol leaking into the reference assembly) is always an error.
- Don't make the source generator heavier: it runs on every IDE keystroke. Whole-program analysis, heavy code generation and file output belong in a post-build CLI tool (this is why the interop and WinMD generators are tools).
- Don't rename `WinRT.Runtime.dll` (other components, e.g. the UWP XAML compiler, depend on the exact name) or `WinRT.SourceGenerator.dll` (back-compat).
- Don't add `WinRT.Generator.Tasks` to `src/cswinrt.dev.slnf`, and don't replace `WinRT.Internal`'s `<Exec>` of `cswinrtwinmdgen.exe` with the MSBuild task: both exist to avoid `MSB3027` locks.
- Don't renumber or reuse diagnostic/error IDs: shipped analyzer IDs are tracked in `AnalyzerReleases.Shipped.md`, and the `CSWINRT3xxx` IDs are linked from `docs/diagnostics/` and `https://aka.ms/cswinrt/errors/<id>`. Append new ones.
- Custom type mappings (BCL type ↔ Windows Runtime type) are duplicated across `src/WinRT.Generator.Core/Helpers/WindowsRuntimeTypeMappings.cs`, `src/WinRT.Interop.Generator/Helpers/TypeMapping.cs`, `src/WinRT.Projection.Writer/Helpers/MappedTypes.cs` and mapped-member handling such as `src/WinRT.WinMD.Generator/Writers/WinMDWriter.CustomMappedMembers.cs`; change them together (grep an existing mapping such as `IClosable` to find every place).
- Don't take the `src/Projections` or `src/Tests` projects as models for product code: they relax or tighten warnings for their own reasons and are not shipped.
