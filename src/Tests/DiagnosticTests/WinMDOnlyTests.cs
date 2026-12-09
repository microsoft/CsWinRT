using Microsoft.CodeAnalysis;
using NUnit.Framework;
using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace DiagnosticTests
{
    public sealed partial class UnitTesting
    {
        [TestCase(true, false)]
        [TestCase(true, true)]
        [TestCase(false, false)]
        [TestCase(false, true)]
        public void WinMDOnlyDoesNotGenerateActivationSources(bool isComponent, bool exportsEnabled)
        {
            string outputDirectory = Path.Combine(Path.GetTempPath(), "CsWinRT", Path.GetRandomFileName());

            try
            {
                var options = Options;
                var config = (ConfigOptions)options.GlobalOptions;
                config.Values["build_property.CsWinRTComponent"] = isComponent.ToString();
                config.Values["build_property.CsWinRTGenerateWinMDOnly"] = "true";
                config.Values["build_property.CsWinRTAotExportsEnabled"] = exportsEnabled.ToString();
                config.Values["build_property.CsWinRTGenerateManagedDllGetActivationFactory"] = "true";
                config.Values["build_property.CsWinRTMergeReferencedActivationFactories"] = "true";
                config.Values["build_property.CsWinRTGeneratedFilesDir"] = outputDirectory;
                config.Values["build_property.CsWinRTEnableLogging"] = "true";
                config.Values["build_property.CsWinRTExe"] = typeof(object).Assembly.Location;

                Compilation compilation = CreateCompilation("""
                    namespace DiagnosticTests
                    {
                        public interface IContract
                        {
                            void Run();
                        }
                    }

                    namespace Windows.Foundation.Metadata
                    {
                        internal sealed class GuidAttribute : System.Attribute
                        {
                            public GuidAttribute(uint a, ushort b, ushort c,
                                byte d, byte e, byte f, byte g, byte h, byte i, byte j, byte k) { }
                        }

                        internal sealed class VersionAttribute : System.Attribute
                        {
                            public VersionAttribute(uint version) { }
                        }
                    }
                    """);

                Compilation updatedCompilation = RunGenerators(
                    compilation, out var diagnostics, out var result, options, new Generator.SourceGenerator());

                Assert.That(result.Results[0].Exception, Is.Null);
                Assert.That(diagnostics, Is.Empty);
                string winmdPath = Path.Combine(outputDirectory, "DiagnosticTests.winmd");
                Assert.That(File.Exists(winmdPath), Is.True, File.ReadAllText(Path.Combine(outputDirectory, "log.txt")));
                Assert.That(result.GeneratedTrees, Is.Empty);
                Assert.That(updatedCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);

                using var stream = File.OpenRead(winmdPath);
                using var peReader = new PEReader(stream);
                MetadataReader metadata = peReader.GetMetadataReader(MetadataReaderOptions.None);
                Assert.That(metadata.TypeDefinitions.Select(handle =>
                {
                    TypeDefinition type = metadata.GetTypeDefinition(handle);
                    return metadata.GetString(type.Namespace) + "." + metadata.GetString(type.Name);
                }), Does.Contain("DiagnosticTests.IContract"));
            }
            finally
            {
                if (Directory.Exists(outputDirectory))
                {
                    Directory.Delete(outputDirectory, recursive: true);
                }
            }
        }
    }
}
