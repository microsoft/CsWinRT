// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using AsmResolver.DotNet;
using Basic.Reference.Assemblies;
using InteropGeneratorTest.Helpers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

namespace InteropGeneratorTest;

[TestClass]
public sealed class Test_InteropTargetIncremental
{
    [TestMethod]
    [DataRow("body")]
    [DataRow("add")]
    [DataRow("remove")]
    [DataRow("replace")]
    public async Task ImplementationChange_RegeneratesInteropWithoutReferenceChanges(string change)
    {
        using InteropGeneratorRunner runner = new();
        string projectPath = runner.CreateMSBuildProject();
        string implementation = Path.Combine(runner.Root, "IncrementalLibrary.dll");
        string replacement = Path.Combine(Directory.CreateDirectory(Path.Combine(runner.Root, "replacement")).FullName, "IncrementalLibrary.dll");
        string reference = Path.Combine(runner.Root, "IncrementalLibrary.ref.dll");
        CompileLibrary(implementation, usesList: change is "remove" or "replace", reference);
        CompileLibrary(replacement, usesList: false);
        DateTime olderTimestamp = DateTime.UtcNow.AddDays(-1);
        File.SetLastWriteTimeUtc(replacement, olderTimestamp);
        UpdateReferences(projectPath, reference, change == "add" ? null : implementation);

        string output = await runner.RunMSBuildAsync(projectPath, null);
        AssertListSupport(runner, output, expected: change is "remove" or "replace");
        DateTime referenceTimestamp = File.GetLastWriteTimeUtc(reference);
        byte[] referenceBytes = File.ReadAllBytes(reference);

        if (change == "body")
        {
            CompileLibrary(implementation, usesList: true);
        }
        else
        {
            if (change == "add")
            {
                CompileLibrary(implementation, usesList: true);
                File.SetLastWriteTimeUtc(implementation, olderTimestamp);
            }

            UpdateReferences(projectPath, reference, change switch
            {
                "add" => implementation,
                "replace" => replacement,
                _ => null
            });
        }

        _ = await runner.RunMSBuildAsync(projectPath, null);
        AssertListSupport(runner, output, expected: change is "body" or "add");
        Assert.AreEqual(referenceTimestamp, File.GetLastWriteTimeUtc(reference));
        CollectionAssert.AreEqual(referenceBytes, File.ReadAllBytes(reference));

        DateTime outputTimestamp = File.GetLastWriteTimeUtc(output);
        string cache = Path.Combine(Path.GetDirectoryName(output)!, "Discovery.cswinrtinteropgen.inputs.cache");
        DateTime cacheTimestamp = File.GetLastWriteTimeUtc(cache);
        _ = await runner.RunMSBuildAsync(projectPath, null);
        Assert.AreEqual(outputTimestamp, File.GetLastWriteTimeUtc(output), "An unchanged build must skip interop generation.");
        Assert.AreEqual(cacheTimestamp, File.GetLastWriteTimeUtc(cache), "An unchanged input set must not rewrite its cache.");
    }

    [TestMethod]
    public async Task SwappedRuntimeChange_InvalidatesInterop()
    {
        using InteropGeneratorRunner runner = new();
        string projectPath = runner.CreateMSBuildProject();
        string runtime = Path.Combine(runner.Root, "WinRT.Runtime.dll");
        File.Copy(typeof(Windows.Foundation.IStringable).Assembly.Location, runtime);
        XDocument project = XDocument.Load(projectPath);
        XElement root = project.Root!;
        XNamespace ns = root.Name.Namespace;
        root.Add(new XElement(ns + "PropertyGroup",
            new XElement(ns + "CsWinRTSwapRuntimeReferenceAssembly", "true"),
            new XElement(ns + "CsWinRTRuntimeImplementationAssemblyPath", runtime)));
        project.Save(projectPath);

        string output = await runner.RunMSBuildAsync(projectPath, null);
        DateTime timestamp = File.GetLastWriteTimeUtc(output);
        _ = await runner.RunMSBuildAsync(projectPath, null);
        Assert.AreEqual(timestamp, File.GetLastWriteTimeUtc(output), "An unchanged runtime must not regenerate interop.");

        File.SetLastWriteTimeUtc(runtime, DateTime.UtcNow);
        _ = await runner.RunMSBuildAsync(projectPath, null);
        string log = File.ReadAllText(Path.Combine(Path.GetDirectoryName(projectPath)!, "build-3.log"));
        StringAssert.Contains(log, "Processing ");
    }

    private static void CompileLibrary(string path, bool usesList, string? referencePath = null)
    {
        string source = $$"""
            [WindowsRuntime.WindowsRuntimeType]
            public enum IncrementalPayload { Zero }
            public static class IncrementalLibrary
            {
                public static object Create() => {{(usesList ? "new System.Collections.Generic.List<IncrementalPayload>()" : "null")}};
            }
            """;
        CSharpCompilation compilation = CSharpCompilation.Create(
            "IncrementalLibrary",
            [CSharpSyntaxTree.ParseText(source)],
            [.. Net100.References.All, MetadataReference.CreateFromFile(typeof(Windows.Foundation.IStringable).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, deterministic: true));
        EmitResult result = compilation.Emit(path);
        Assert.IsTrue(result.Success, string.Join(Environment.NewLine, result.Diagnostics));

        if (referencePath is not null)
        {
            using FileStream referenceStream = File.Create(referencePath);
            result = compilation.Emit(referenceStream, options: new EmitOptions(metadataOnly: true, includePrivateMembers: false));
            Assert.IsTrue(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        }
    }

    private static void UpdateReferences(string projectPath, string reference, string? implementation)
    {
        XDocument project = XDocument.Load(projectPath);
        XElement root = project.Root!;
        XNamespace ns = root.Name.Namespace;
        root.Elements(ns + "ItemGroup").Where(group => (string?)group.Attribute("Label") == "IncrementalLibrary").Remove();
        root.Add(new XElement(ns + "ItemGroup",
            new XAttribute("Label", "IncrementalLibrary"),
            new XElement(ns + "ReferencePathWithRefAssemblies", new XAttribute("Include", reference)),
            implementation is null ? null : new XElement(ns + "ReferencePath", new XAttribute("Include", implementation))));
        project.Save(projectPath);
    }

    private static void AssertListSupport(InteropGeneratorRunner runner, string output, bool expected)
    {
        (_, ModuleDefinition module) = runner.LoadOutput(output);
        Assert.AreEqual(expected, module.GetAllTypes().Any(type =>
            type.FullName.Contains("IList", StringComparison.Ordinal) &&
            type.FullName.Contains("IncrementalPayload", StringComparison.Ordinal)));
    }
}
