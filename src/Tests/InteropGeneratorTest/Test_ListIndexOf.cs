// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using AsmResolver.PE.DotNet.Cil;
using InteropGeneratorTest.Helpers;

namespace InteropGeneratorTest;

[TestClass]
public sealed class Test_ListIndexOf
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Collections.ObjectModel;
        using System.Runtime.InteropServices;
        using WindowsRuntime.InteropServices;
        using WindowsRuntime.InteropServices.Marshalling;

        [assembly: TypeMapAssemblyTarget<WindowsRuntimeComWrappersTypeMapGroup>("WinRT.Interop")]
        [assembly: TypeMapAssemblyTarget<WindowsRuntimeComWrappersTypeMapGroup>("WinRT.Runtime")]
        [assembly: TypeMapAssemblyTarget<WindowsRuntimeMetadataTypeMapGroup>("WinRT.Interop")]
        [assembly: TypeMapAssemblyTarget<WindowsRuntimeMetadataTypeMapGroup>("WinRT.Runtime")]

        namespace SearchInput;

        public sealed class StandardList : List<string> { }
        public sealed class OtherStandardList : List<string> { }
        public class GenericList<T> : List<T> { }
        public sealed class ReintroducedList : GenericList<string>, IList<string> { }
        public sealed class ReintroducedReadOnlyList : GenericList<string>, IReadOnlyList<string> { }

        // Hiding 'IndexOf' without redeclaring 'IList<string>' leaves interface dispatch on 'List<string>'
        public sealed class HiddenSearch : List<string>
        {
            public new int IndexOf(string value) => throw new Exception("Hidden method must not replace the interface map");
        }
        public sealed class StandardObservable : ObservableCollection<string> { }

        // Redeclaring the interface makes the new 'IndexOf' its implementation, so optimization must be disabled
        public sealed class ImplicitSearch : List<string>, IList<string>
        {
            public new int IndexOf(string value) => value == "BETA" ? 1 : -1;
        }
        public interface IStringList : IList<string> { }
        public sealed class DerivedInterfaceSearch : List<string>, IStringList
        {
            int IList<string>.IndexOf(string value) => value == "BETA" ? 1 : -1;
        }

        public sealed class CustomSearch : List<string>, IList<string>
        {
            public int Calls;
            int IList<string>.IndexOf(string value)
            {
                Calls++;
                return value == "BETA" ? 1 : -1;
            }
        }
        public sealed class CustomObservable : ObservableCollection<string>, IList<string>
        {
            public int Calls;
            int IList<string>.IndexOf(string value)
            {
                Calls++;
                return value == "BETA" ? 1 : -1;
            }
        }

        // Custom 'IList<string>' accessors do not change the inherited 'List<string>.IndexOf' implementation
        public sealed class CustomIndexer : List<string>, IList<string>
        {
            string IList<string>.this[int index]
            {
                get => throw new Exception("IndexOf must not read the custom indexer");
                set => base[index] = value;
            }
        }
        public sealed class CustomCount : List<string>, ICollection<string>
        {
            int ICollection<string>.Count => 0;
        }

        // These views expose a different sequence, so their searches must use the interface count and indexer
        public class CustomReadOnlyIndexer : List<string>, IReadOnlyList<string>
        {
            string IReadOnlyList<string>.this[int index] => base[Count - index - 1];
        }
        public sealed class CustomReadOnlyCount : List<string>, IReadOnlyCollection<string>
        {
            int IReadOnlyCollection<string>.Count => 1;
        }
        public sealed class HiddenReadOnlyIndexer : List<string>
        {
            public new string this[int index] => throw new Exception("Hidden indexer must not replace the interface map");
        }
        public class VirtualReadOnlyIndexer : List<string>, IReadOnlyList<string>
        {
            public new virtual string this[int index] => base[index];
        }
        public sealed class OverriddenReadOnlyIndexer : VirtualReadOnlyIndexer
        {
            public override string this[int index] => base[Count - index - 1];
        }
        public sealed class CustomBothSearch : CustomReadOnlyIndexer, IList<string>
        {
            int IList<string>.IndexOf(string value) => value == "BETA" ? 1 : -1;
        }
        public sealed class ObjectSearch : List<object>, IList<object>
        {
            public int Calls;
            int IList<object>.IndexOf(object value)
            {
                Calls++;
                return value is null ? 1 : -1;
            }
        }

        public static unsafe class Program
        {
            public static void Main()
            {
                Verify(new[] { "alpha", "beta" }, "beta", true);
                Verify(new List<string> { "alpha", "beta" }, "beta", true);
                Verify(new ObservableCollection<string> { "alpha", "beta" }, "beta", false);
                Verify(new StandardList { "alpha", "beta" }, "beta", true);
                Verify(new OtherStandardList { "alpha", "beta" }, "beta", true);
                Verify(new GenericList<string> { "alpha", "beta" }, "beta", true);
                Verify(new ReintroducedList { "alpha", "beta" }, "beta", true);
                Verify(new HiddenSearch { "alpha", "beta" }, "beta", true);
                Verify(new StandardObservable { "alpha", "beta" }, "beta", false);
                Verify(new CustomIndexer { "alpha", "beta" }, "beta", true);
                Verify(new CustomCount { "alpha", "beta" }, "beta", true);
                Verify(new CustomReadOnlyIndexer { "alpha", "beta" }, "beta", true);
                Verify(new CustomReadOnlyCount { "alpha", "beta" }, "beta", true);
                Verify(new ImplicitSearch { "alpha", "beta" }, "BETA", false);
                Verify(new DerivedInterfaceSearch { "alpha", "beta" }, "BETA", false);
                Verify(Array.Empty<string>(), "beta", true, -1);
                Verify(new List<string>(), "beta", true, -1);

                Verify(new[] { "alpha", "" }, "", true, 1);
                Verify(new List<string> { "alpha", "" }, "", true, 1);
                Verify(new ObservableCollection<string> { "alpha", "" }, "", false, 1);
                VerifySharedSlots(new[] { "alpha", "beta" });
                VerifySharedSlots(new List<string> { "alpha", "beta" });

                // Direct collections and their wrappers must reach the custom 'IList<string>.IndexOf'
                var custom = new CustomSearch { "alpha", "beta" };
                Verify(custom, "BETA", false);
                if (custom.Calls == 0) throw new Exception("Custom search was bypassed");
                Verify(new Collection<string>(custom), "BETA", false);
                Verify(new ReadOnlyCollection<string>(custom), "BETA", false);
                var observable = new CustomObservable { "alpha", "beta" };
                Verify(observable, "BETA", false);
                if (observable.Calls == 0) throw new Exception("Custom observable search was bypassed");

                nint arrayViewSearch = VerifyReadOnly(new[] { "alpha", "beta" }, "beta");
                nint listViewSearch = VerifyReadOnly(new List<string> { "alpha", "beta" }, "beta");
                if (arrayViewSearch == listViewSearch) throw new Exception("Typed storage callbacks must remain distinct");
                foreach (IReadOnlyList<string> list in new IReadOnlyList<string>[]
                {
                    new StandardList { "alpha", "beta" },
                    new OtherStandardList { "alpha", "beta" },
                    new GenericList<string> { "alpha", "beta" },
                    new ReintroducedReadOnlyList { "alpha", "beta" },
                    new HiddenSearch { "alpha", "beta" },
                    new HiddenReadOnlyIndexer { "alpha", "beta" },
                    new CustomIndexer { "alpha", "beta" },
                    new CustomCount { "alpha", "beta" },
                    custom
                })
                {
                    if (VerifyReadOnly(list, "beta") != listViewSearch)
                        throw new Exception("Standard read-only accessors did not share the storage callback for " + list.GetType());
                }

                // A custom 'IList<string>.IndexOf' does not change the sequence exposed through 'IReadOnlyList<string>'
                int mutableCalls = custom.Calls;
                VerifyReadOnly(custom, "BETA", -1);
                if (custom.Calls != mutableCalls) throw new Exception("Read-only search invoked the mutable custom IndexOf");

                nint generalViewSearch = VerifyReadOnly(new ObservableCollection<string> { "alpha", "beta" }, "beta");
                if (generalViewSearch == listViewSearch) throw new Exception("Observable view must retain interface indexing");
                foreach (IReadOnlyList<string> list in new IReadOnlyList<string>[]
                {
                    new CustomReadOnlyIndexer { "alpha", "beta" },
                    new OverriddenReadOnlyIndexer { "alpha", "beta" },
                    new CustomBothSearch { "alpha", "beta" }
                })
                {
                    if (VerifyReadOnly(list, "alpha") != generalViewSearch)
                        throw new Exception("Custom read-only view bypassed its indexer");
                }
                if (VerifyReadOnly(new CustomReadOnlyCount { "alpha", "beta" }, "beta", -1) != generalViewSearch)
                    throw new Exception("Custom read-only view bypassed its count");
                VerifyReadOnly(new VirtualReadOnlyIndexer { "alpha", "beta" }, "beta");
                VerifyReadOnly(new ReadOnlyCollection<string>(custom), "beta");
                VerifyReadOnly(Array.Empty<string>(), "beta", -1);
                VerifyReadOnly(new List<string>(), "beta", -1);
                VerifyReadOnly(new[] { "alpha", "" }, "", 1);
                VerifyReadOnly(new List<string> { "alpha", "" }, "", 1);
                VerifyReadOnly(new ObservableCollection<string> { "alpha", "" }, "", 1);

                // The non-string callback must also delegate to the collection's own 'IndexOf'
                Guid objectVector = new("B32BDCA4-5E52-5B27-BC5D-D66A1A268C2A");
                var objects = new ObjectSearch { "alpha", "beta" };
                void* unknown = WindowsRuntimeMarshal.ConvertToUnmanaged(objects);
                nint vector = 0;
                try
                {
                    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)unknown, in objectVector, out vector));
                    uint index = 0;
                    byte found = 0;
                    Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<nint, void*, uint*, byte*, int>)(*(void***)vector)[9])(
                        vector, null, &index, &found));
                    if (found == 0 || index != 1 || objects.Calls != 1)
                        throw new Exception("Object IndexOf did not dispatch to the collection");
                }
                finally
                {
                    if (vector != 0) Marshal.Release(vector);
                    Marshal.Release((nint)unknown);
                }
                Console.WriteLine("Generated IndexOf callbacks passed");
            }

            private static void VerifySharedSlots(IList<string> list)
            {
                void* unknown = WindowsRuntimeMarshal.ConvertToUnmanaged(list);
                try
                {
                    foreach (Guid iid in new Guid[]
                    {
                        new("98B9ACC1-4B56-532E-AC73-03D5291CCA90"),
                        new("2F13C006-A03A-5F69-B090-75A43E33423E")
                    })
                    {
                        nint collection = 0;
                        try
                        {
                            Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)unknown, in iid, out collection));
                            void** vtable = *(void***)collection;
                            uint size = 0;
                            Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<nint, uint*, int>)vtable[7])(
                                collection, &size));
                            if (size != 2) throw new Exception("Shared Size callback returned the wrong count");

                            void* item = null;
                            try
                            {
                                Marshal.ThrowExceptionForHR(((delegate* unmanaged[MemberFunction]<nint, uint, void**, int>)vtable[6])(
                                    collection, 1, &item));
                                if (HStringMarshaller.ConvertToManaged(item) != "beta")
                                    throw new Exception("Shared GetAt callback returned the wrong element");
                            }
                            finally
                            {
                                HStringMarshaller.Free(item);
                            }
                        }
                        finally
                        {
                            if (collection != 0) Marshal.Release(collection);
                        }
                    }
                }
                finally
                {
                    Marshal.Release((nint)unknown);
                }
            }

            private static nint VerifyReadOnly(IReadOnlyList<string> list, string value, int expectedIndex = 1)
            {
                Guid stringVectorView = new("2F13C006-A03A-5F69-B090-75A43E33423E");
                void* unknown = WindowsRuntimeMarshal.ConvertToUnmanaged(list);
                void* text = HStringMarshaller.ConvertToUnmanaged(value);
                nint view = 0;
                try
                {
                    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)unknown, in stringVectorView, out view));
                    var search = (delegate* unmanaged[MemberFunction]<nint, void*, uint*, byte*, int>)(*(void***)view)[8];
                    uint index = 0;
                    byte found = 0;
                    for (int i = 0; i < 100; i++)
                        Marshal.ThrowExceptionForHR(search(view, text, &index, &found));

                    long before = GC.GetAllocatedBytesForCurrentThread();
                    for (int i = 0; i < 100; i++)
                        Marshal.ThrowExceptionForHR(search(view, text, &index, &found));
                    if (GC.GetAllocatedBytesForCurrentThread() != before)
                        throw new Exception("Read-only string search allocated for " + list.GetType());
                    if ((found != 0) != (expectedIndex >= 0) || index != (expectedIndex >= 0 ? (uint)expectedIndex : 0u))
                        throw new Exception("Wrong read-only result for " + list.GetType());
                    return (nint)search;
                }
                finally
                {
                    HStringMarshaller.Free(text);
                    if (view != 0) Marshal.Release(view);
                    Marshal.Release((nint)unknown);
                }
            }

            private static void Verify(IList<string> list, string value, bool allocationFree, int expectedIndex = 1)
            {
                Guid stringVector = new("98B9ACC1-4B56-532E-AC73-03D5291CCA90");
                void* unknown = WindowsRuntimeMarshal.ConvertToUnmanaged(list);
                void* text = HStringMarshaller.ConvertToUnmanaged(value);
                nint vector = 0;
                try
                {
                    Marshal.ThrowExceptionForHR(Marshal.QueryInterface((nint)unknown, in stringVector, out vector));
                    var search = (delegate* unmanaged[MemberFunction]<nint, void*, uint*, byte*, int>)(*(void***)vector)[9];
                    uint index = 0;
                    byte found = 0;
                    for (int i = 0; i < 100; i++)
                        Marshal.ThrowExceptionForHR(search(vector, text, &index, &found));

                    long before = GC.GetAllocatedBytesForCurrentThread();
                    for (int i = 0; i < 100; i++)
                        Marshal.ThrowExceptionForHR(search(vector, text, &index, &found));
                    long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

                    if ((found != 0) != (expectedIndex >= 0) || index != (expectedIndex >= 0 ? (uint)expectedIndex : 0u))
                        throw new Exception("Wrong result for " + list.GetType());
                    if (allocationFree && allocated != 0)
                        throw new Exception("Search allocated " + allocated + " bytes for " + list.GetType());

                    void* missing = HStringMarshaller.ConvertToUnmanaged("missing");
                    try
                    {
                        Marshal.ThrowExceptionForHR(search(vector, missing, &index, &found));
                        if (found != 0 || index != 0) throw new Exception("Wrong missing-item result");
                    }
                    finally
                    {
                        HStringMarshaller.Free(missing);
                    }
                }
                finally
                {
                    HStringMarshaller.Free(text);
                    if (vector != 0) Marshal.Release(vector);
                    Marshal.Release((nint)unknown);
                }
            }
        }
        """;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ConcreteInterfaceMappings_SelectSharedSearchCallbacks(bool useFrameworkImplementations)
    {
        using InteropGeneratorRunner runner = new(
            useFrameworkImplementations: useFrameworkImplementations,
            applicationSource: Source);
        string output = await runner.GenerateAsync("search");
        (RuntimeContext context, ModuleDefinition module) = runner.LoadOutput(output);
        Dictionary<string, string> marshallers = GetMarshallers(module, context);

        Assert.AreEqual(marshallers["SearchInput.StandardList"], marshallers["SearchInput.OtherStandardList"]);
        Assert.AreNotEqual(marshallers["SearchInput.StandardList"], marshallers["SearchInput.CustomSearch"],
            "Equal interface sets with different search policies must not share interface entries.");
        Assert.AreEqual(marshallers["SearchInput.StandardList"], marshallers["SearchInput.CustomIndexer"],
            "The backing-span search must not depend on a reimplemented interface indexer.");
        Assert.AreEqual(marshallers["SearchInput.StandardList"], marshallers["SearchInput.CustomCount"],
            "The backing-span search must not depend on a reimplemented interface count.");
        Assert.AreEqual(marshallers["SearchInput.StandardObservable"], marshallers["SearchInput.CustomObservable"],
            "Observable collections must use the general callback, regardless of inherited search implementations.");
        Assert.AreEqual(marshallers["SearchInput.CustomReadOnlyIndexer"], marshallers["SearchInput.CustomReadOnlyCount"],
            "Custom read-only accessors with standard mutable search must share the same fallback policy.");

        // Equal interface sets still need distinct marshallers for each combination of vector and vector-view implementations
        Assert.AreEqual(4, new[]
        {
            marshallers["SearchInput.StandardList"],
            marshallers["SearchInput.CustomSearch"],
            marshallers["SearchInput.CustomReadOnlyIndexer"],
            marshallers["SearchInput.CustomBothSearch"]
        }.Distinct().Count(), "Mutable and read-only search policies must be independent grouping keys.");

        foreach (string kind in new[] { "OptimizedArray", "OptimizedList" })
        {
            TypeDefinition[] optimizedTypes = [.. module.TopLevelTypes.Where(type =>
                type.Name?.ToString().EndsWith(kind + "SearchImpl", StringComparison.Ordinal) is true)];
            Assert.HasCount(2, optimizedTypes, "Both vector and vector-view callbacks must be optimized.");
            foreach (TypeDefinition optimized in optimizedTypes)
            {
                MethodDefinition optimizedSearch = optimized.Methods.Single(method => method.Name == "IndexOf");
                IMethodDescriptor adapter = optimizedSearch.CilMethodBody!.Instructions
                    .Select(instruction => instruction.Operand)
                    .OfType<IMethodDescriptor>()
                    .Single(method => method.DeclaringType?.Name == "IListAdapterExtensions");
                string expectedReceiver = kind == "OptimizedArray" ? "System.String[]" : "System.Collections.Generic.List`1<System.String>";
                Assert.AreEqual(expectedReceiver, adapter.Signature!.ParameterTypes[0].FullName);
                Assert.IsTrue(optimizedSearch.CilMethodBody.LocalVariables.Any(local =>
                    local.VariableType.FullName == expectedReceiver),
                    "The optimized callback must use the typed storage receiver.");
                Assert.IsFalse(optimizedSearch.CilMethodBody.Instructions.Any(instruction =>
                    instruction.Operand is IMethodDescriptor method && method.Name == "GetType"));
                Assert.AreEqual(1, optimized.Methods.Count(method => method.CustomAttributes.Any(attribute =>
                    attribute.Constructor?.DeclaringType?.Name == "UnmanagedCallersOnlyAttribute")),
                    "Each optimized vtable must share all callbacks except IndexOf.");
            }
        }

        ModuleDefinition runtime = context.LoadAssembly(typeof(Windows.Foundation.IStringable).Assembly.Location).Modules[0];
        TypeDefinition extensions = runtime.GetAllTypes().Single(type => type.FullName == "WindowsRuntime.InteropServices.IListAdapterExtensions");
        MethodDefinition[] spanAdapters = [.. extensions.Methods.Where(method => method.Name == "IndexOf")];
        Assert.HasCount(2, spanAdapters);
        foreach (MethodDefinition adapter in spanAdapters)
        {
            Assert.IsTrue(adapter.CilMethodBody!.Instructions.Any(instruction =>
                instruction.Operand is IMethodDescriptor method && method.Name == "IndexOfSpan"),
                "Both typed adapters must use the shared element-span search.");
        }

        StringAssert.Contains(await runner.RunApplicationAsync(output), "Generated IndexOf callbacks passed");
    }

    [TestMethod]
    public async Task SearchPolicies_AreDeterministicAcrossInputOrderAndParallelism()
    {
        using InteropGeneratorRunner runner = new(applicationSource: Source);
        byte[] expected = File.ReadAllBytes(await runner.GenerateAsync("serial"));
        byte[] actual = File.ReadAllBytes(await runner.GenerateAsync("parallel", reverseInputs: true, parallelism: 2));
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public async Task GeneratedSearchCallbacks_WorkWithNativeAot()
    {
        if (Environment.GetEnvironmentVariable("CSWINRT_TEST_LIST_INDEXOF_AOT") != "1")
        {
            Assert.Inconclusive("Set CSWINRT_TEST_LIST_INDEXOF_AOT=1 with the Visual C++ tools available to publish and run the consumer.");
        }

        using InteropGeneratorRunner runner = new(useFrameworkImplementations: true, applicationSource: Source);
        string output = await runner.GenerateAsync("aot-search");
        StringAssert.Contains(await runner.RunApplicationAsync(output, nativeAotSource: Source), "Generated IndexOf callbacks passed");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ChangingInterfaceMapping_InvalidatesCachedSearchPolicy(bool readOnly)
    {
        using InteropGeneratorRunner runner = new(applicationSource: Source);
        string output = await runner.GenerateAsync("cached");
        string response = Path.Combine(Path.GetDirectoryName(output)!, "interop.rsp");
        File.WriteAllText(response, File.ReadAllText(response).Replace(
            "--enable-incremental-generation False", "--enable-incremental-generation True", StringComparison.Ordinal));
        (int exitCode, string log) = await InteropGeneratorRunner.InvokeGeneratorAsync(response);
        Assert.AreEqual(0, exitCode, log);

        string application = Path.Combine(runner.Root, "Application.dll");
        ModuleDefinition input = ModuleDefinition.FromFile(application);
        string changedType = readOnly ? "SearchInput.CustomReadOnlyIndexer" : "SearchInput.CustomSearch";

        // Restore the inherited implementation without changing the declared interfaces; the cached vtable choice must change
        input.GetAllTypes().Single(type => type.FullName == changedType).MethodImplementations.Clear();
        using (MemoryStream image = new())
        {
            input.Write(image);
            File.WriteAllBytes(application, image.ToArray());
        }

        (exitCode, log) = await InteropGeneratorRunner.InvokeGeneratorAsync(response);
        Assert.AreEqual(0, exitCode, log);
        (RuntimeContext context, ModuleDefinition module) = runner.LoadOutput(output);
        Dictionary<string, string> marshallers = GetMarshallers(module, context);
        Assert.AreEqual(marshallers["SearchInput.StandardList"], marshallers[changedType],
            "Removing the interface remap must regenerate the CCW with the standard-search group.");
    }

    private static Dictionary<string, string> GetMarshallers(ModuleDefinition module, RuntimeContext context)
    {
        Dictionary<string, string> result = [];
        foreach (CustomAttribute attribute in module.Assembly!.CustomAttributes)
        {
            if (attribute.Constructor?.DeclaringType is not TypeSpecification { Signature: GenericInstanceTypeSignature generic } ||
                generic.GenericType.Name != "TypeMapAssociationAttribute`1" ||
                generic.TypeArguments[0].Name != "WindowsRuntimeComWrappersTypeMapGroup" ||
                attribute.Signature?.FixedArguments[0].Element is not TypeSignature source ||
                !source.FullName.StartsWith("SearchInput.", StringComparison.Ordinal))
            {
                continue;
            }

            TypeDefinition proxy = ((TypeSignature)attribute.Signature.FixedArguments[1].Element!).Resolve(context);
            result[source.FullName] = proxy.CustomAttributes.Single(item =>
                item.Constructor?.DeclaringType?.Name?.ToString().EndsWith("ComWrappersMarshallerAttribute", StringComparison.Ordinal) is true)
                .Constructor!.DeclaringType!.FullName;
        }
        return result;
    }
}
