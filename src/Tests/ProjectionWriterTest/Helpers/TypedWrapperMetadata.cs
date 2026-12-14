// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.IO;
using System.Linq;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using AsmResolver.PE.DotNet.Metadata.Tables;

namespace ProjectionWriterTest.Helpers;

internal static class TypedWrapperMetadata
{
    public static string Create(string directory, string fileStem)
    {
        ModuleDefinition module = new(fileStem + ".winmd") { RuntimeVersion = "WindowsRuntime 1.4" };
        _ = new AssemblyDefinition(fileStem, new Version(255, 255, 255, 255))
        {
            Modules = { module },
            Attributes = AssemblyAttributes.ContentWindowsRuntime
        };
        AssemblyReference foundation = new("Windows.Foundation.FoundationContract", new Version(255, 255, 255, 255))
        {
            Attributes = AssemblyAttributes.ContentWindowsRuntime
        };

        CustomAttribute Attribute(string name, params CustomAttributeArgument[] arguments)
        {
            TypeReference type = new(module, foundation, "Windows.Foundation.Metadata", name);
            return new CustomAttribute(new MemberReference(type, ".ctor", MethodSignature.CreateInstance(
                module.CorLibTypeFactory.Void, arguments.Select(argument => argument.ArgumentType).ToArray())),
                new CustomAttributeSignature(arguments));
        }

        TypeDefinition Class(string name, int id, bool isSealed = true, string ns = "Contoso")
        {
            TypeDefinition iface = new(ns, "I" + name,
                TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Interface | TypeAttributes.WindowsRuntime);
            byte[] bytes = new Guid($"2741da10-1a17-4260-8d15-{id:000000000000}").ToByteArray();
            iface.CustomAttributes.Add(Attribute("GuidAttribute",
            [
                new(module.CorLibTypeFactory.UInt32, BitConverter.ToUInt32(bytes, 0)),
                new(module.CorLibTypeFactory.UInt16, BitConverter.ToUInt16(bytes, 4)),
                new(module.CorLibTypeFactory.UInt16, BitConverter.ToUInt16(bytes, 6)),
                .. bytes[8..].Select(value => new CustomAttributeArgument(module.CorLibTypeFactory.Byte, value))
            ]));
            module.TopLevelTypes.Add(iface);
            TypeDefinition type = new(ns, name,
                TypeAttributes.Public | TypeAttributes.WindowsRuntime | (isSealed ? TypeAttributes.Sealed : 0),
                module.CorLibTypeFactory.Object.Type);
            type.Interfaces.Add(new InterfaceImplementation(iface)
            {
                CustomAttributes = { Attribute("DefaultAttribute") }
            });
            module.TopLevelTypes.Add(type);
            return type;
        }

        void Property(TypeDefinition type, string name, TypeSignature result)
        {
            TypeDefinition iface = (TypeDefinition)type.Interfaces[0].Interface!;
            MethodDefinition getter = new("get_" + name,
                MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual |
                MethodAttributes.NewSlot | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                MethodSignature.CreateInstance(result));
            iface.Methods.Add(getter);
            PropertyDefinition property = new(name, PropertyAttributes.None, PropertySignature.CreateInstance(result));
            property.Semantics.Add(new MethodSemantics(getter, MethodSemanticsAttributes.Getter));
            iface.Properties.Add(property);
        }

        TypeDefinition baseView = Class("BaseView", 3, isSealed: false);
        TypeDefinition packet = Class("DataPackage", 1, ns: "Windows.ApplicationModel.DataTransfer");
        TypeDefinition view = Class("DataPackageView", 2, ns: "Windows.ApplicationModel.DataTransfer");
        foreach (TypeDefinition type in new[] { packet, view, baseView })
        {
            Property(type, "Value", module.CorLibTypeFactory.Int32);
        }
        TypeDefinition source = Class("WrapperSource", 4);
        Property(source, "Opaque", module.CorLibTypeFactory.Object);
        foreach (TypeDefinition type in new[] { packet, view, baseView })
        {
            Property(source, type.Name!, type.ToTypeSignature());
        }
        string path = Path.Combine(directory, fileStem + ".winmd");
        module.Write(path);
        return path;
    }
}
