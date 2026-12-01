// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.IO;
using System.Reflection;
using AsmResolver;
using AsmResolver.DotNet;
using AsmResolver.PE.Win32Resources;
using AsmResolver.PE.Win32Resources.Version;

namespace WindowsRuntime.ImplGenerator.Writers;

/// <summary>
/// Creates the native version resource of a forwarder from its reference projection.
/// </summary>
internal static class VersionResourceWriter
{
    /// <summary>
    /// Preserves the reference assembly's native version resource, or creates one from its metadata if absent.
    /// </summary>
    /// <param name="module">The input reference projection.</param>
    /// <returns>The native resource directory for the forwarder.</returns>
    public static ResourceDirectory Create(ModuleDefinition module)
    {
        ResourceDirectory directory = new(0u);

        if (module.NativeResourceDirectory?.TryGetDirectory(ResourceType.Version, out ResourceDirectory? versionDirectory) == true)
        {
            _ = module.NativeResourceDirectory.RemoveEntry(ResourceType.Version);
            directory.Entries.Add(versionDirectory);

            return directory;
        }

        // Reference-only compilation omits native resources, but later build steps can stamp them explicitly
        AssemblyDefinition assembly = module.Assembly!;
        string fileVersion = GetAttributeValue(assembly, typeof(AssemblyFileVersionAttribute)) ?? assembly.Version.ToString();
        string productVersion = GetAttributeValue(assembly, typeof(AssemblyInformationalVersionAttribute)) ?? fileVersion;
        string fileName = Path.GetFileName(module.Name!.Value);

        VersionInfoResource resource = new()
        {
            FixedVersionInfo = new FixedVersionInfo
            {
                FileVersion = ParseVersion(fileVersion),
                ProductVersion = ParseVersion(productVersion),
                FileFlagsMask = FileFlags.ValidBitMask,
                FileOS = FileOS.Windows32,
                FileType = FileType.Dll
            }
        };

        StringTable strings = new(languageIdentifier: 0, codePage: 1200)
        {
            [StringTable.CommentsKey] = GetAttributeValue(assembly, typeof(AssemblyDescriptionAttribute)) ?? "",
            [StringTable.CompanyNameKey] = GetAttributeValue(assembly, typeof(AssemblyCompanyAttribute)) ?? "",
            [StringTable.FileDescriptionKey] = GetAttributeValue(assembly, typeof(AssemblyTitleAttribute)) ?? " ",
            [StringTable.FileVersionKey] = fileVersion,
            [StringTable.InternalNameKey] = fileName,
            [StringTable.LegalCopyrightKey] = GetAttributeValue(assembly, typeof(AssemblyCopyrightAttribute)) ?? " ",
            [StringTable.LegalTrademarksKey] = GetAttributeValue(assembly, typeof(AssemblyTrademarkAttribute)) ?? "",
            [StringTable.OriginalFilenameKey] = fileName,
            [StringTable.ProductNameKey] = GetAttributeValue(assembly, typeof(AssemblyProductAttribute)) ?? "",
            [StringTable.ProductVersionKey] = productVersion
        };

        resource.AddEntry(new StringFileInfo { Tables = { strings } });
        resource.AddEntry(new VarFileInfo { Tables = { new VarTable { Values = { 0x04B00000 } } } });
        resource.InsertIntoDirectory(directory);

        return directory;
    }

    /// <summary>
    /// Gets the string value of an assembly attribute without loading the input assembly for execution.
    /// </summary>
    /// <param name="assembly">The assembly to inspect.</param>
    /// <param name="attributeType">The attribute type to look up.</param>
    /// <returns>The attribute value, or <see langword="null"/> if it is absent.</returns>
    private static string? GetAttributeValue(AssemblyDefinition assembly, Type attributeType)
    {
        foreach (CustomAttribute attribute in assembly.FindCustomAttributes(attributeType.Namespace, attributeType.Name))
        {
            if (attribute.Signature is { FixedArguments: [{ Element: var value }] })
            {
                return value switch
                {
                    Utf8String text => text.Value,
                    string text => text,
                    _ => null
                };
            }
        }

        return null;
    }

    /// <summary>
    /// Extracts the numeric version prefix for the fixed version information.
    /// </summary>
    /// <param name="text">The version string, which can include a prerelease or build suffix.</param>
    /// <returns>The four-part numeric version.</returns>
    private static Version ParseVersion(ReadOnlySpan<char> text)
    {
        Span<ushort> parts = [0, 0, 0, 0];
        int index = 0;

        foreach (Range range in text.Split('.'))
        {
            ReadOnlySpan<char> part = text[range];
            int suffix = part.IndexOfAnyExceptInRange('0', '9');

            // The compiler retains the low 16 bits when a component exceeds the fixed field size
            foreach (char digit in suffix < 0 ? part : part[..suffix])
            {
                parts[index] = unchecked((ushort)((parts[index] * 10) + digit - '0'));
            }

            index++;

            if (index == parts.Length || suffix >= 0)
            {
                break;
            }
        }

        return new Version(parts[0], parts[1], parts[2], parts[3]);
    }
}
