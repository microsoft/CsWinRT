// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using InteropGeneratorTest.Helpers;

namespace InteropGeneratorTest;

[TestClass]
public sealed class Test_RuntimeClassNames
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ProjectedBaseNames_PreserveOverridesAndInterfaceFallback(bool referenceProjection)
    {
        using InteropGeneratorRunner runner = new(
            sdkProjectionSource: $$"""
                using Windows.Foundation;
                using WindowsRuntime;

                {{(referenceProjection ? "[assembly: WindowsRuntime.InteropServices.WindowsRuntimeReferenceAssembly]" : "")}}

                namespace Projected;
                {{(referenceProjection ? "" : "[WindowsRuntimeType]")}}
                public class Base : IStringable
                {
                    public override string ToString() => "";
                }
                {{(referenceProjection ? "" : "[WindowsRuntimeType]")}}
                public class Derived : Base;
                {{(referenceProjection ? "" : "[WindowsRuntimeType]")}}
                public class NameOnlyBase;
                """,
            applicationSource: """
                using Windows.Foundation;
                using WindowsRuntime;

                namespace Naming;
                public class Direct : Projected.Base;
                public class NameOnly : Projected.NameOnlyBase;
                public class NameOnlyIntermediate<T> : Projected.NameOnlyBase;
                public class NameOnlyIndirect : NameOnlyIntermediate<int>;
                public class Intermediate<T> : Projected.Derived;
                public class Indirect : Intermediate<int>;
                public class AdditionalInterface : Projected.Derived, System.IDisposable
                {
                    public void Dispose() { }
                }
                [WindowsRuntimeClassName("Custom.Name")]
                public class ExplicitName : Projected.Derived;
                public class MappedBase : System.Uri, IStringable
                {
                    public MappedBase() : base("https://example.test/") { }
                }
                public static class Program
                {
                    public static void Main()
                    {
                        _ = new Direct();
                        _ = new NameOnly();
                        _ = new NameOnlyIndirect();
                        _ = new Indirect();
                        _ = new AdditionalInterface();
                        _ = new ExplicitName();
                        _ = new MappedBase();
                    }
                }
                """);

        (RuntimeContext context, ModuleDefinition module) = runner.LoadOutput(await runner.GenerateAsync("names"));
        Dictionary<string, TypeDefinition> proxies = [];

        foreach (CustomAttribute attribute in module.Assembly!.CustomAttributes)
        {
            if (attribute.Constructor?.DeclaringType is not TypeSpecification { Signature: GenericInstanceTypeSignature generic } ||
                generic.GenericType.Name != "TypeMapAssociationAttribute`1" ||
                !generic.TypeArguments[0].FullName.EndsWith("WindowsRuntimeComWrappersTypeMapGroup", StringComparison.Ordinal))
            {
                continue;
            }

            TypeSignature source = (TypeSignature)attribute.Signature!.FixedArguments[0].Element!;

            if (source.FullName.StartsWith("Naming.", StringComparison.Ordinal))
            {
                TypeSignature target = (TypeSignature)attribute.Signature.FixedArguments[1].Element!;
                proxies.Add(source.FullName, target.Resolve(context));
            }
        }

        Assert.AreEqual("Projected.Base", GetName(proxies["Naming.Direct"]));
        Assert.AreEqual("Projected.NameOnlyBase", GetName(proxies["Naming.NameOnly"]));
        Assert.AreEqual("Projected.NameOnlyBase", GetName(proxies["Naming.NameOnlyIndirect"]));
        Assert.AreEqual("ABI.System.ObjectComWrappersMarshallerAttribute",
            proxies["Naming.NameOnly"].CustomAttributes.Single(attribute =>
                attribute.Constructor?.DeclaringType?.Name == "ObjectComWrappersMarshallerAttribute").Constructor!.DeclaringType!.FullName);
        Assert.AreEqual("Projected.Derived", GetName(proxies["Naming.Indirect"]));
        Assert.AreEqual("Projected.Derived", GetName(proxies["Naming.AdditionalInterface"]));
        Assert.AreEqual("Windows.Foundation.IStringable", GetName(proxies["Naming.MappedBase"]));

        TypeDefinition explicitProxy = proxies["Naming.ExplicitName"];
        Assert.IsNull(GetName(explicitProxy));
        CustomAttribute mappedType = explicitProxy.CustomAttributes.Single(attribute =>
            attribute.Constructor?.DeclaringType?.Name == "WindowsRuntimeMappedTypeAttribute");
        Assert.AreEqual("Naming.ExplicitName", ((TypeSignature)mappedType.Signature!.FixedArguments[0].Element!).FullName);
    }

    private static string? GetName(TypeDefinition proxy)
    {
        return proxy.CustomAttributes.SingleOrDefault(attribute =>
            attribute.Constructor?.DeclaringType?.Name == "WindowsRuntimeClassNameAttribute")
            ?.Signature!.FixedArguments[0].Element?.ToString();
    }
}
