// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace InteropGeneratorTest;

[TestClass]
public sealed class Test_HostProbing
{
    [TestMethod]
    public async Task NativeProbing_RespectsHostDirectoryAndCandidatePrecedence()
    {
        string executable = typeof(Test_HostProbing).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "HostProbeTestsPath").Value!;

        if (!File.Exists(executable))
        {
            bool required = bool.Parse(typeof(Test_HostProbing).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Single(attribute => attribute.Key == "HostProbeTestsRequired").Value!);
            Assert.IsFalse(required, $"The required native host probe fixture was not built: {executable}");
            Assert.Inconclusive("Build InteropGeneratorTest with Visual Studio MSBuild.exe to enable native host probing tests, then run with --no-build.");
        }

        string directory = Directory.CreateTempSubdirectory("HostProbing_").FullName;

        try
        {
            ProcessStartInfo start = new(Path.GetFullPath(executable))
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            start.ArgumentList.Add(directory);

            using Process process = Process.Start(start)!;
            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            Task<string> stderr = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();

            Assert.AreEqual(0, process.ExitCode, await stdout + await stderr);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
