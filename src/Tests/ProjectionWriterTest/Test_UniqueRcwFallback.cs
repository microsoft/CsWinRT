// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ProjectionWriterTest.Helpers;

namespace ProjectionWriterTest;

[TestClass]
public class Test_UniqueRcwFallback
{
    [TestMethod]
    public void DataPackageClasses_UseUniqueWrappersForIncompatibleCacheEntries()
    {
        using NativeProjectionFixture fixture = NativeProjectionFixture.Create(
            "TypedWrappers", "TypedWrapperTests", TypedWrapperMetadata.Create,
            includeNamespaces: "Contoso,Windows.ApplicationModel.DataTransfer");
        (int exitCode, string log) = ProjectionWriterRunner.Run(
            Path.Combine(fixture.DirectoryPath, "TypedWrapperTests.dll"), "");
        Assert.AreEqual(0, exitCode, log);
        StringAssert.Contains(log, "Unique RCW fallback passed.");
    }

    [TestMethod]
    public void UniqueRcwFallback_IsLimitedToDataPackageClasses()
    {
        string[] sources = ProjectionWriterRunner.GenerateSources(referenceProjection: false, inputPaths: "sdk",
            includeNamespaces: "Windows.ApplicationModel.DataTransfer.DataPackage,Windows.Globalization.Calendar");
        var marshallers = sources.SelectMany(source => CSharpSyntaxTree.ParseText(source).GetRoot()
            .DescendantNodes().OfType<ClassDeclarationSyntax>())
            .Where(type => type.Identifier.ValueText is "DataPackageMarshaller" or "DataPackageViewMarshaller" or
                "DataPackagePropertySetMarshaller" or "DataPackagePropertySetViewMarshaller" or "CalendarMarshaller")
            .ToDictionary(type => type.Identifier.ValueText);
        foreach (string name in new[] { "DataPackage", "DataPackageView", "DataPackagePropertySet", "DataPackagePropertySetView", "Calendar" })
        {
            MethodDeclarationSyntax method = marshallers[name + "Marshaller"].Members.OfType<MethodDeclarationSyntax>()
                .Single(method => method.Identifier.ValueText == "ConvertToManaged");
            GenericNameSyntax call = method.DescendantNodes().OfType<GenericNameSyntax>()
                .Single(call => call.Identifier.ValueText == "ConvertToManaged");
            Assert.AreEqual(name is "DataPackage" or "DataPackageView" ? 2 : 1, call.TypeArgumentList.Arguments.Count, name);
        }
    }

    [TestMethod]
    [TestCategory("NativeAOT")]
#if !CSWINRT_GENERIC_MARSHALLERS_AOT
    [Ignore("Run in x64 Release, or build with CSWINRT_TEST_GENERIC_MARSHALLERS_AOT=1, to publish and run the same consumer with Native AOT.")]
#endif
    public void DataPackageClasses_NativeAot()
    {
        using NativeProjectionFixture fixture = NativeProjectionFixture.Create(
            "TypedWrappers", "TypedWrapperTests", TypedWrapperMetadata.Create,
            includeNamespaces: "Contoso,Windows.ApplicationModel.DataTransfer");
        string directory = fixture.DirectoryPath;
        string aotDirectory = Directory.CreateDirectory(Path.Combine(directory, "aot")).FullName;
        File.WriteAllText(Path.Combine(aotDirectory, "Directory.Build.props"), "<Project />");
        File.WriteAllText(Path.Combine(aotDirectory, "Directory.Build.targets"), "<Project />");
        File.WriteAllText(Path.Combine(aotDirectory, "TypedWrapperTests.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net10.0</TargetFramework>
                <LangVersion>14.0</LangVersion>
                <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
                <PublishAot>true</PublishAot>
                <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
                <GenerateTargetFrameworkAttribute>false</GenerateTargetFrameworkAttribute>
                <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
              </PropertyGroup>
              <ItemGroup>
                <Compile Include="..\TypedWrapperTests.cs" />
                <Reference Include="WinRT.Runtime" HintPath="..\WinRT.Runtime.dll" />
                <Reference Include="WinRT.Projection" HintPath="..\WinRT.Projection.dll" />
                <Reference Include="WinRT.Sdk.Projection" HintPath="..\WinRT.Sdk.Projection.dll" />
                <Reference Include="WinRT.Interop" HintPath="..\WinRT.Interop.dll" />
              </ItemGroup>
            </Project>
            """);
        string rid = $"win-{RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()}";
        (int publishExitCode, string publishLog) = NativeProjectionFixture.Run("dotnet",
            ["publish", Path.Combine(aotDirectory, "TypedWrapperTests.csproj"), "-c", "Release", "-r", rid,
                "-o", Path.Combine(aotDirectory, "publish")]);
        Assert.AreEqual(0, publishExitCode, publishLog);
        (int exitCode, string log) = NativeProjectionFixture.Run(
            Path.Combine(aotDirectory, "publish", "TypedWrapperTests.exe"), []);
        Assert.AreEqual(0, exitCode, log);
        StringAssert.Contains(log, "Unique RCW fallback passed.");
    }
}
