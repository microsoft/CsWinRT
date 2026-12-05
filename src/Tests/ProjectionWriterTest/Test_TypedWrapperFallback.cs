// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.IO;
using System.Runtime.InteropServices;
using ProjectionWriterTest.Helpers;

namespace ProjectionWriterTest;

[TestClass]
public class Test_TypedWrapperFallback
{
    [TestMethod]
    public void IncompatibleCachedWrappers_CreateTypedWrappers()
    {
        using NativeProjectionFixture fixture = NativeProjectionFixture.Create(
            "TypedWrappers", "TypedWrapperTests", TypedWrapperMetadata.Create);
        (int exitCode, string log) = ProjectionWriterRunner.Run(
            Path.Combine(fixture.DirectoryPath, "TypedWrapperTests.dll"), "");
        Assert.AreEqual(0, exitCode, log);
        StringAssert.Contains(log, "Typed wrapper fallback passed.");
    }

    [TestMethod]
    [TestCategory("NativeAOT")]
#if !CSWINRT_GENERIC_MARSHALLERS_AOT
    [Ignore("Run in x64 Release, or build with CSWINRT_TEST_GENERIC_MARSHALLERS_AOT=1, to publish and run the same consumer with Native AOT.")]
#endif
    public void IncompatibleCachedWrappers_NativeAot()
    {
        using NativeProjectionFixture fixture = NativeProjectionFixture.Create(
            "TypedWrappers", "TypedWrapperTests", TypedWrapperMetadata.Create);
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
        StringAssert.Contains(log, "Typed wrapper fallback passed.");
    }
}
