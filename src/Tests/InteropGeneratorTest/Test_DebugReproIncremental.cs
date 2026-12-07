// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using AsmResolver.DotNet;
using InteropGeneratorTest.Helpers;

namespace InteropGeneratorTest;

[TestClass]
public sealed class Test_DebugReproIncremental
{
    [TestMethod]
    public async Task BuiltInPropertiesRequireBothSwitchesAndInvalidateGeneratorCache()
    {
        using InteropGeneratorRunner runner = new();
        string output = await runner.GenerateAsync("switches");
        string responsePath = Path.Combine(Path.GetDirectoryName(output)!, "interop.rsp");
        string response = File.ReadAllText(responsePath).Replace(
            "--enable-incremental-generation False", "--enable-incremental-generation True", StringComparison.Ordinal);

        Assert.IsFalse(HasBuiltInDescriptor(runner, output), "Built-in property support must be disabled by default.");

        foreach ((bool defaults, bool builtIn) in new[] { (true, true), (true, false), (false, true), (false, false) })
        {
            File.WriteAllText(responsePath, response + Environment.NewLine +
                $"--enable-default-custom-property-provider-support {defaults}" + Environment.NewLine +
                $"--enable-built-in-mapped-type-custom-property-provider-support {builtIn}");

            (int exitCode, string log) = await InteropGeneratorRunner.InvokeGeneratorAsync(responsePath);
            Assert.AreEqual(0, exitCode, log);
            Assert.AreEqual(defaults && builtIn, HasBuiltInDescriptor(runner, output), log);

            (exitCode, log) = await InteropGeneratorRunner.InvokeGeneratorAsync(responsePath);
            Assert.AreEqual(0, exitCode, log);
            StringAssert.Contains(log, "Cached interop code");
        }
    }

    [TestMethod]
    public async Task BuiltInPropertySwitchInvalidatesMSBuildCache()
    {
        using InteropGeneratorRunner runner = new();
        string project = runner.CreateMSBuildProject();
        XDocument document = XDocument.Load(project);
        XNamespace ns = document.Root!.Name.Namespace;
        XElement builtIn = new(ns + "CsWinRTEnableBuiltInMappedTypeCustomPropertyProviderSupport", "false");
        document.Root.Element(ns + "PropertyGroup")!.Add(
            new XElement(ns + "CsWinRTEnableDefaultCustomPropertyProviderSupport", "true"), builtIn);
        document.Save(project);

        string output = await runner.RunMSBuildAsync(project, null);
        string cache = Path.Combine(Path.GetDirectoryName(output)!, "Discovery.cswinrtgen.cache");
        string disabledCache = File.ReadAllText(cache);
        Assert.IsFalse(HasBuiltInDescriptor(runner, output));

        builtIn.Value = "true";
        document.Save(project);
        _ = await runner.RunMSBuildAsync(project, null);
        Assert.AreNotEqual(disabledCache, File.ReadAllText(cache));
        Assert.IsTrue(HasBuiltInDescriptor(runner, output));

        DateTime writeTime = File.GetLastWriteTimeUtc(output);
        _ = await runner.RunMSBuildAsync(project, null);
        Assert.AreEqual(writeTime, File.GetLastWriteTimeUtc(output));
    }

    private static bool HasBuiltInDescriptor(InteropGeneratorRunner runner, string output)
    {
        (RuntimeContext _, ModuleDefinition module) = runner.LoadOutput(output);
        return module.TopLevelTypes.Any(type => type.Name == "<#CsWinRT>WindowsRuntimeCustomProperty");
    }

    [TestMethod]
    public async Task MissingInteropDebugReproIsRegenerated()
    {
        using InteropGeneratorRunner runner = new();
        string project = runner.CreateMSBuildProject();
        string output = await runner.RunMSBuildAsync(project, null);
        string cache = Path.Combine(Path.GetDirectoryName(output)!, "Discovery.cswinrtgen.cache");
        string plainCache = File.ReadAllText(cache);

        string directory = Directory.CreateDirectory(Path.Combine(runner.Root, "repro")).FullName;
        string relativeDirectory = Path.GetRelativePath(Path.GetDirectoryName(project)!, directory);
        _ = await runner.RunMSBuildAsync(project, null, debugReproDirectory: relativeDirectory);
        string enabledCache = File.ReadAllText(cache);
        string archive = Path.Combine(directory, "interop-debug-repro.zip");
        Assert.AreNotEqual(plainCache, enabledCache);
        Assert.IsTrue(File.Exists(archive));
        DateTime outputWriteTime = File.GetLastWriteTimeUtc(output);

        _ = await runner.RunMSBuildAsync(project, null, debugReproDirectory: relativeDirectory);
        Assert.AreEqual(outputWriteTime, File.GetLastWriteTimeUtc(output),
            "An unchanged debug repro must not rerun the generator.");

        File.Delete(archive);
        _ = await runner.RunMSBuildAsync(project, null, debugReproDirectory: relativeDirectory);
        Assert.IsTrue(File.Exists(archive), "Deleting the debug repro must rerun the interop target.");
        Assert.AreEqual(enabledCache, File.ReadAllText(cache));
    }
}
