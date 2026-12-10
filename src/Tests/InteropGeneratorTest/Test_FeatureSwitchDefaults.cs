// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace InteropGeneratorTest;

[TestClass]
public sealed class Test_FeatureSwitchDefaults
{
    [TestMethod]
    [DataRow("", "", "", "", "Exe", "false")]
    [DataRow("", "", "", "", "Library", "false")]
    [DataRow("false", "false", "false", "", "Exe", "false")]
    [DataRow("true", "", "", "", "Exe", "true")]
    [DataRow("", "true", "", "", "Exe", "true")]
    [DataRow("", "", "", "true", "Exe", "true")]
    [DataRow("true", "", "", "false", "Exe", "false")]
    [DataRow("", "true", "", "false", "Exe", "false")]
    [DataRow("", "", "true", "false", "Library", "false")]
    [DataRow("true", "true", "true", "false", "Library", "false")]
    public Task DefaultCustomPropertyProvider_PreservesOverridesAndRuntimeConfiguration(
        string useWinUI,
        string useUwp,
        string component,
        string explicitValue,
        string outputType,
        string expected)
    {
        return AssertProjectDefaultAsync(
            "CsWinRTEnableDefaultCustomPropertyProviderSupport", "CSWINRT_ENABLE_DEFAULT_CUSTOM_PROPERTY_PROVIDER_SUPPORT",
            useWinUI, useUwp, component, explicitValue, outputType, expected);
    }

    [TestMethod]
    [DataRow("", "", "", "", "Exe", "false")]
    [DataRow("", "", "", "", "Library", "false")]
    [DataRow("false", "false", "false", "", "Exe", "false")]
    [DataRow("true", "", "", "", "Exe", "true")]
    [DataRow("", "true", "", "", "Exe", "true")]
    [DataRow("", "", "", "true", "Exe", "true")]
    [DataRow("true", "", "", "false", "Exe", "false")]
    [DataRow("", "true", "", "false", "Exe", "false")]
    [DataRow("", "", "true", "true", "Library", "true")]
    [DataRow("true", "true", "true", "false", "Library", "false")]
    public Task OpaqueRcwMarshalling_PreservesOverridesAndRuntimeConfiguration(
        string useWinUI,
        string useUwp,
        string component,
        string explicitValue,
        string outputType,
        string expected)
    {
        return AssertProjectDefaultAsync(
            "CsWinRTEnableOpaqueRcwMarshalling", "CSWINRT_ENABLE_OPAQUE_RCW_MARSHALLING",
            useWinUI, useUwp, component, explicitValue, outputType, expected);
    }

    private static async Task AssertProjectDefaultAsync(
        string propertyName,
        string runtimeSwitch,
        string useWinUI,
        string useUwp,
        string component,
        string explicitValue,
        string outputType,
        string expected)
    {
        string directory = Directory.CreateTempSubdirectory("FeatureSwitchDefault_").FullName;

        try
        {
            string generatorTargets = typeof(Test_FeatureSwitchDefaults).Assembly
                .GetCustomAttributes<AssemblyMetadataAttribute>().Single(attribute => attribute.Key == "CsWinRTTargetsPath").Value!;
            string targets = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(generatorTargets))!, "Microsoft.Windows.CsWinRT.targets");
            string projectPath = Path.Combine(directory, "Defaults.proj");
            XDocument project = new(new XElement("Project",
                new XElement("PropertyGroup",
                    new XElement("TargetFramework", "net10.0"),
                    new XElement("OutputType", outputType),
                    new XElement("UseWinUI", useWinUI),
                    new XElement("UseUwp", useUwp),
                    new XElement("UseUwpTools", "false"),
                    new XElement("CsWinRTComponent", component),
                    new XElement(propertyName, explicitValue)),
                new XElement("Import", new XAttribute("Project", targets))));
            project.Save(projectPath);

            ProcessStartInfo startInfo = new("dotnet")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            foreach (string argument in new[]
            {
                "msbuild", projectPath, "-nologo", "-v:quiet",
                "-getProperty:" + propertyName,
                "-getItem:RuntimeHostConfigurationOption"
            })
            {
                startInfo.ArgumentList.Add(argument);
            }

            using Process process = Process.Start(startInfo)!;
            Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
            Task<string> errorTask = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            string output = await outputTask;
            string error = await errorTask;

            Assert.AreEqual(0, process.ExitCode, output + error);
            using JsonDocument result = JsonDocument.Parse(output);
            Assert.AreEqual(expected, result.RootElement.GetProperty("Properties")
                .GetProperty(propertyName).GetString());
            JsonElement option = result.RootElement.GetProperty("Items").GetProperty("RuntimeHostConfigurationOption")
                .EnumerateArray().Single(item => item.GetProperty("Identity").GetString() == runtimeSwitch);
            Assert.AreEqual(expected, option.GetProperty("Value").GetString());
            Assert.AreEqual("true", option.GetProperty("Trim").GetString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
