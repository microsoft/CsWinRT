// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.IO;
using System.Reflection.PortableExecutable;
using ImplGeneratorTest.Helpers;

namespace ImplGeneratorTest;

/// <summary>
/// End-to-end tests for the native version resource of the generated forwarder.
/// </summary>
[TestClass]
public class Test_VersionResource
{
    private const string VersionAttributes = """
        [assembly: System.Reflection.AssemblyVersion("3.2.1.0")]
        [assembly: System.Reflection.AssemblyFileVersion("4.5.6.7")]
        [assembly: System.Reflection.AssemblyInformationalVersion("8.9.10-preview.1+abcdef")]
        [assembly: System.Reflection.AssemblyCompany("Test Company")]
        [assembly: System.Reflection.AssemblyProduct("Test Product")]
        [assembly: System.Reflection.AssemblyTitle("Test Projection")]
        [assembly: System.Reflection.AssemblyDescription("Test projection description")]
        [assembly: System.Reflection.AssemblyCopyright("Copyright (c) Test Company")]
        [assembly: System.Reflection.AssemblyTrademark("Test Trademark")]
        """;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ReferenceProjection_VersionAttributesProduceVersionResource(bool strongName)
    {
        ImplGeneratorRunner.Run(null, (inputPath, forwarderPath) =>
        {
            using FileStream stream = File.OpenRead(inputPath);
            using PEReader reader = new(stream);

            Assert.AreEqual(0, reader.PEHeaders.PEHeader!.ResourceTableDirectory.Size);

            FileVersionInfo forwarder = FileVersionInfo.GetVersionInfo(forwarderPath);

            Assert.AreEqual("4.5.6.7", forwarder.FileVersion);
            Assert.AreEqual("8.9.10-preview.1+abcdef", forwarder.ProductVersion);
            Assert.AreEqual((4, 5, 6, 7), (forwarder.FileMajorPart, forwarder.FileMinorPart, forwarder.FileBuildPart, forwarder.FilePrivatePart));
            Assert.AreEqual((8, 9, 10, 0), (forwarder.ProductMajorPart, forwarder.ProductMinorPart, forwarder.ProductBuildPart, forwarder.ProductPrivatePart));
            Assert.AreEqual("Test Company", forwarder.CompanyName);
            Assert.AreEqual("Test Product", forwarder.ProductName);
            Assert.AreEqual("Test Projection", forwarder.FileDescription);
            Assert.AreEqual("Test projection description", forwarder.Comments);
            Assert.AreEqual("Copyright (c) Test Company", forwarder.LegalCopyright);
            Assert.AreEqual("Test Trademark", forwarder.LegalTrademarks);
            Assert.AreEqual("TestInput.dll", forwarder.InternalName);
            Assert.AreEqual("TestInput.dll", forwarder.OriginalFilename);

            if (strongName)
            {
                Assert.IsTrue(ImplGeneratorRunner.IsStrongNamed(forwarderPath));
            }
        }, strongName: strongName, referenceAssembly: true, assemblyAttributes: VersionAttributes);
    }

    [TestMethod]
    public void ForwarderWithVersionResource_IsDeterministic()
    {
        (byte[] first, byte[] second) = ImplGeneratorRunner.RunTwice(
            referenceAssembly: true,
            assemblyAttributes: VersionAttributes);

        CollectionAssert.AreEqual(first, second, "Expected two runs of the generator to produce the same forwarder.");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("[assembly: System.Reflection.AssemblyVersion(\"3.2.1.0\")]")]
    [DataRow("[assembly: System.Reflection.AssemblyVersion(\"3.2.1.0\")][assembly: System.Reflection.AssemblyFileVersion(\"4.5.6.7\")]")]
    [DataRow("[assembly: System.Reflection.AssemblyFileVersion(\"4.5.6.7\")][assembly: System.Reflection.AssemblyInformationalVersion(\"release-build\")]")]
    [DataRow("[assembly: System.Reflection.AssemblyFileVersion(\"4.5\")][assembly: System.Reflection.AssemblyInformationalVersion(\"1.2.3.4+abcdef\")]")]
    [DataRow("[assembly: System.Reflection.AssemblyInformationalVersion(\"1.2.70000.4\")]")]
    [DataRow("[assembly: System.Reflection.AssemblyInformationalVersion(\"1.2.4294967297.4\")]")]
    public void ReferenceProjection_VersionResourceMatchesCompiler(string attributes)
    {
        FileVersionInfo expected = ImplGeneratorRunner.GetCompilerVersionInfo(attributes);

        ImplGeneratorRunner.Run(null, (_, forwarderPath) =>
        {
            AssertVersionInfoMatches(expected, FileVersionInfo.GetVersionInfo(forwarderPath));
        }, referenceAssembly: true, assemblyAttributes: attributes);
    }

    private static void AssertVersionInfoMatches(FileVersionInfo input, FileVersionInfo forwarder)
    {
        Assert.AreEqual(input.FileVersion, forwarder.FileVersion);
        Assert.AreEqual(input.ProductVersion, forwarder.ProductVersion);
        Assert.AreEqual(input.CompanyName, forwarder.CompanyName);
        Assert.AreEqual(input.ProductName, forwarder.ProductName);
        Assert.AreEqual(input.FileDescription, forwarder.FileDescription);
        Assert.AreEqual(input.Comments, forwarder.Comments);
        Assert.AreEqual(input.LegalCopyright, forwarder.LegalCopyright);
        Assert.AreEqual(input.LegalTrademarks, forwarder.LegalTrademarks);
        Assert.AreEqual(input.InternalName, forwarder.InternalName);
        Assert.AreEqual(input.OriginalFilename, forwarder.OriginalFilename);
        Assert.AreEqual(input.Language, forwarder.Language);
        Assert.AreEqual(
            (input.FileMajorPart, input.FileMinorPart, input.FileBuildPart, input.FilePrivatePart),
            (forwarder.FileMajorPart, forwarder.FileMinorPart, forwarder.FileBuildPart, forwarder.FilePrivatePart));
        Assert.AreEqual(
            (input.ProductMajorPart, input.ProductMinorPart, input.ProductBuildPart, input.ProductPrivatePart),
            (forwarder.ProductMajorPart, forwarder.ProductMinorPart, forwarder.ProductBuildPart, forwarder.ProductPrivatePart));
        Assert.AreEqual(
            (input.IsDebug, input.IsPatched, input.IsPreRelease, input.IsPrivateBuild, input.IsSpecialBuild, input.PrivateBuild, input.SpecialBuild),
            (forwarder.IsDebug, forwarder.IsPatched, forwarder.IsPreRelease, forwarder.IsPrivateBuild, forwarder.IsSpecialBuild, forwarder.PrivateBuild, forwarder.SpecialBuild));
    }
}
