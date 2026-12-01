// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using AsmResolver;
using AsmResolver.PE;
using AsmResolver.PE.Builder;
using AsmResolver.PE.Win32Resources;
using AsmResolver.PE.Win32Resources.Version;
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
    public void ReferenceProjection_VersionAttributesProduceVersionResource()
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
        }, referenceAssembly: true, assemblyAttributes: VersionAttributes);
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
    public void StampedReferenceProjection_PreservesNativeVersions()
    {
        const string nativeVersion = "102.3.4.35";
        const string attributes = """
            [assembly: System.Reflection.AssemblyVersion("2.0.0.0")]
            [assembly: System.Reflection.AssemblyFileVersion("3.4.5.6")]
            [assembly: System.Reflection.AssemblyInformationalVersion("2.3.4-dev.experimentalz")]
            """;
        byte[] originalInput = [];

        ImplGeneratorRunner.Run(null, (inputPath, forwarderPath) =>
        {
            FileVersionInfo input = FileVersionInfo.GetVersionInfo(inputPath);
            FileVersionInfo forwarder = FileVersionInfo.GetVersionInfo(forwarderPath);

            Assert.AreEqual(nativeVersion, input.FileVersion);
            Assert.AreEqual(nativeVersion, forwarder.FileVersion);
            Assert.AreEqual(nativeVersion, input.ProductVersion);
            Assert.AreEqual(nativeVersion, forwarder.ProductVersion);
            AssertVersionInfoMatches(input, forwarder);
            Assert.AreEqual(new Version(2, 0, 0, 0), AssemblyName.GetAssemblyName(forwarderPath).Version);
            Assert.AreEqual("3.4.5.6", GetAssemblyStringAttribute(forwarderPath, nameof(AssemblyFileVersionAttribute)));
            Assert.AreEqual("2.3.4-dev.experimentalz", GetAssemblyStringAttribute(forwarderPath, nameof(AssemblyInformationalVersionAttribute)));

            ResourceDirectory expected = PEImage.FromFile(inputPath).Resources!.GetDirectory(ResourceType.Version).GetDirectory(1);
            ResourceDirectory actual = PEImage.FromFile(forwarderPath).Resources!.GetDirectory(ResourceType.Version).GetDirectory(1);

            Assert.AreEqual(2, actual.Entries.Count);

            foreach (ResourceData language in expected.Entries)
            {
                CollectionAssert.AreEqual(
                    language.CreateReader().ReadToEnd(),
                    actual.GetData(language.Id).CreateReader().ReadToEnd(),
                    $"Version resource language {language.Id} must be preserved byte-for-byte.");
            }

            CollectionAssert.AreEqual(originalInput, File.ReadAllBytes(inputPath), "The reference DLL must not be modified.");
        }, referenceAssembly: true, assemblyAttributes: attributes, prepareInput: inputPath =>
        {
            StampVersionResource(inputPath, nativeVersion);
            originalInput = File.ReadAllBytes(inputPath);
        });
    }

    [TestMethod]
    public void StampedReferenceProjection_ForwarderIsDeterministic()
    {
        (byte[] first, byte[] second) = ImplGeneratorRunner.RunTwice(
            referenceAssembly: true,
            assemblyAttributes: VersionAttributes,
            prepareInput: static path => StampVersionResource(path, "102.3.4.35"));

        CollectionAssert.AreEqual(first, second);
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

    private static void StampVersionResource(string path, string version)
    {
        PEImage image = PEImage.FromFile(path);
        ResourceDirectory resources = image.Resources ??= new ResourceDirectory(0u);

        foreach (ushort language in new ushort[] { 0, 1036 })
        {
            VersionInfoResource resource = new(language)
            {
                FixedVersionInfo = new FixedVersionInfo
                {
                    FileVersion = Version.Parse(version),
                    ProductVersion = Version.Parse(version),
                    FileFlagsMask = FileFlags.ValidBitMask,
                    FileFlags = FileFlags.Patched,
                    FileOS = FileOS.Windows32,
                    FileType = FileType.Dll
                }
            };
            StringTable strings = new(language, 1200)
            {
                [StringTable.FileVersionKey] = version,
                [StringTable.ProductVersionKey] = version,
                [StringTable.CompanyNameKey] = "Stamped Company",
                ["CustomVersionField"] = $"Custom value for language {language}"
            };

            resource.AddEntry(new StringFileInfo { Tables = { strings } });
            resource.AddEntry(new VarFileInfo { Tables = { new VarTable { Values = { 0x04B00000u | language } } } });
            resource.InsertIntoDirectory(resources);
        }

        image.ToPEFile(new ManagedPEFileBuilder()).Write(path);
    }

    private static string? GetAssemblyStringAttribute(string path, string attributeName)
    {
        using FileStream stream = File.OpenRead(path);
        using PEReader pe = new(stream);
        MetadataReader reader = pe.GetMetadataReader();

        foreach (CustomAttributeHandle handle in reader.GetAssemblyDefinition().GetCustomAttributes())
        {
            System.Reflection.Metadata.CustomAttribute attribute = reader.GetCustomAttribute(handle);
            MemberReference constructor = reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
            TypeReference type = reader.GetTypeReference((TypeReferenceHandle)constructor.Parent);

            if (reader.GetString(type.Namespace) == "System.Reflection" &&
                reader.GetString(type.Name) == attributeName)
            {
                BlobReader value = reader.GetBlobReader(attribute.Value);
                Assert.AreEqual((ushort)1, value.ReadUInt16());

                return value.ReadSerializedString();
            }
        }

        return null;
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
