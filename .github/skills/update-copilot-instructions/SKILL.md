---
name: update-copilot-instructions
description: Update the Copilot instructions for the CsWinRT project (`.github/copilot-instructions.md` and the path-specific `.github/instructions/*.instructions.md` files). Use when the user wants to refresh, sync, verify, or update the copilot instructions, or when they mention that the instructions are outdated or need updating.
---

# Update CsWinRT Copilot instructions

The instruction files are context for every agent request, so their value comes from being **correct** and **short**:

- `.github/copilot-instructions.md` is loaded with every request. Keep only what most tasks need: overview, build/test/validate commands and known failure modes, architecture and the reasons behind it, the reference assembly strategies, conventions, and boundaries. Keep it under ~110 lines; each rule lives in exactly one file (main, a path-specific file, or a skill), and the others link to it.
- `.github/instructions/*.instructions.md` are loaded only when a file matching their `applyTo` glob is involved (runtime, source generator, CLI build tools, MSBuild integration). Put rules here that only matter when editing that area.
- `.github/skills/*/SKILL.md` own task workflows (testing, interop generator, analyzers, feature switches, PRs). Link to them; don't copy their content. The `testing` and `interop-generator` skills have their own `update-*` skills.

A statement belongs in these files only if it is verified against the repo today and is useful to an agent: costly to rediscover, the motivation for a non-obvious design ("why"), or a "don't do this" that prevents a tempting workaround. Anything an agent can learn in seconds from the tree, a project file or a source-of-truth file (directory listings, per-project settings, property tables already in `docs/usage.md`, full diagnostic catalogs, type mapping tables) does not belong: point to the source instead.

## Workflow

### Step 1: inventory the claims

Read all instruction files in full. List every factual claim: paths, project/assembly/type names, MSBuild property names and defaults, target names, commands and their arguments, IDs and counts, and anything phrased as "currently".

### Step 2: verify each claim against its source of truth

| Claim type | Where to verify |
|------------|-----------------|
| Build/test commands, prerequisites, CI behavior | `src/build.cmd`, `src/build-tasks.cmd`, `src/get_testwinrt.cmd`, `.github/workflows/product.yml`, `build/AzurePipelineTemplates/CsWinRT-*-Steps.yml`, `build/scripts/*.ps1`, `CONTRIBUTING.md` |
| Known failure modes | `src/Directory.Build.props`/`.targets` (`CsWinRTGenTasksAssembly`, `Cs*EffectiveToolsDirectory`, `PublishBuildTool`, `CsWinRTCheckDependencies`, `GenerateTestProjection`), `_CsWinRTValidateMSBuildVersion` in `nuget/Microsoft.Windows.CsWinRT.targets`, `BuildDependency` entries in `src/cswinrt.slnx`, the `.slnf` files |
| Architecture section | `nuget/*.targets` (target names, `AfterTargets`, conditions, generated assembly names, precompiled SDK projection lookup), `nuget/Microsoft.Windows.CsWinRT.nuspec` (package layout), the SDK list in `src/build.cmd` |
| Shipped and non-obvious projects | `src/cswinrt.product.slnf`, each project's `AssemblyName` |
| Reference assembly | `src/WinRT.Runtime/WinRT.Runtime.csproj`, `BannedSymbols.txt`, `Properties/WindowsRuntimeConstants.cs`, `git grep -n "DiagnosticId = WindowsRuntimeConstants" -- src/WinRT.Runtime`, `docs/diagnostics/` |
| Conventions | `src/Directory.Build.props`/`.targets`, `.editorconfig`, `src/Directory.Packages.props` |
| Boundaries | the files and properties each one names still exist, and their rationale comments still hold; mapping tables via `git grep -l '"IClosable"' -- src` |
| IDs and counts | `src/WinRT.SourceGenerator/AnalyzerReleases.*.md`, each tool's `Errors/WellKnown*Exceptions.cs` |
| Path-specific files | every claim against the files it names; every `applyTo` glob still matches existing folders |

Re-run at least one cheap command from the build/test section (e.g. `dotnet test --project src\Tests\WinMDGeneratorTest\WinMDGeneratorTest.csproj -c Release -p:Platform=x64`) to confirm the documented commands still work. Do not trust the existing text or memory: check the code.

### Step 3: fix, cut, then add

1. Fix wrong claims; delete claims you cannot verify.
2. Cut anything that fails the "belongs" test above, or that duplicates another instruction file or a skill (keep each fact in one place and link to it).
3. Add only new things that would trip up an agent: a new shipped project or tool, a new build precondition or failure mode, a new `CSWINRT3xxx` public-but-hidden case, a new boundary. Prefer adding to a path-specific file when the fact only matters for one area.

### Step 4: fix references

Run `git grep -n -e "copilot-instructions" -e "instructions.md" -- .github docs` and make sure every reference to these files still resolves. Refer to sections by heading name, never by number.

### Step 5: summarize

Report size before/after (lines, words), each wrong claim fixed, what was cut and why, and anything you could not verify.

## Style rules

- Use sentence case for all headings, and don't capitalize words after `:` unless they are proper nouns.
- Use `.dll` (lowercase), and write "Windows Runtime" (not "WinRT") in prose; "WinRT" is fine in type/project/tool names.
- Do not manually wrap Markdown prose: one paragraph or bullet per source line.
- Prefer short imperative bullets over narrative paragraphs; give the reason in the same bullet when it isn't obvious.
- Don't use `@`-includes, persona or verbosity directives, or "go read this external site" directives.

## What not to change

- Don't remove the motivation sections ("Why reference projections?", "Why the interop generator?", "Reference assembly and the two strategies for implementation-only API") or the boundaries unless they are wrong: they encode decisions that can't be rediscovered from the code. Tighten their wording instead.
- Don't re-grow per-project inventories, directory trees, project-settings lists, MSBuild property tables, full diagnostic lists, or a pipeline diagram (the "Architecture" bullets replace it).
- Don't rename the headings referenced from other files (step 4) without updating those references.
