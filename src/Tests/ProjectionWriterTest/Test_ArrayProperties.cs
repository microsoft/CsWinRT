// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using System.IO;
using System.Linq;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Signatures;
using AsmResolver.PE.DotNet.Metadata.Tables;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ProjectionWriterTest.Helpers;
using WindowsRuntime;
using WindowsRuntime.ProjectionWriter;

namespace ProjectionWriterTest;

[TestClass]
public class Test_ArrayProperties
{
    private static readonly Lazy<string> RuntimeFixture = new(CreateRuntimeFixture);

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void ArrayProperties_CompileWithOwnedSetterArrays(bool referenceProjection, bool exclusiveTo)
    {
        string directory = Directory.CreateTempSubdirectory("ProjectionArrayPropertyTest_").FullName;

        try
        {
            string output = GenerateSources(directory, referenceProjection, exclusiveTo);
            string source = File.ReadAllText(Path.Combine(output, "Contoso.cs"));
            _ = ProjectionWriterRunner.CompileSources(
                Directory.GetFiles(output, "*.cs").Select(File.ReadAllText),
                Path.Combine(directory, "Projection.dll"),
                referenceProjection);

            if (referenceProjection)
            {
                StringAssert.Contains(source, "int[] Values");
                StringAssert.Contains(source, "string[] Names");
                return;
            }

            ClassDeclarationSyntax impl = CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
                .OfType<ClassDeclarationSyntax>().Single(type => type.Identifier.ValueText == "IWidget2Impl");
            StringAssert.Contains(source, "class IWidget2Marshaller");
            MethodDeclarationSyntax[] setters = impl.Members.OfType<MethodDeclarationSyntax>()
                .Where(method => method.Identifier.ValueText.StartsWith("Do_Abi_put_", StringComparison.Ordinal)
                    && !method.Identifier.ValueText.StartsWith("Do_Abi_put_Label_", StringComparison.Ordinal)).ToArray();
            Assert.HasCount(8, setters);

            foreach (MethodDeclarationSyntax setter in setters)
            {
                TryStatementSyntax body = setter.Body!.Statements.OfType<TryStatementSyntax>().Single();
                Assert.HasCount(1, body.Catches);
                Assert.IsNull(body.Finally);
                Assert.IsFalse(setter.ToString().Contains("ArrayPool", StringComparison.Ordinal), setter.ToString());
                Assert.IsFalse(setter.ToString().Contains("InlineArray16", StringComparison.Ordinal), setter.ToString());
                Assert.IsFalse(setter.ToString().Contains("CopyToManaged", StringComparison.Ordinal), setter.ToString());
                Assert.IsTrue(body.Block.Statements.OfType<LocalFunctionStatementSyntax>().Any(
                    function => function.ReturnType is ArrayTypeSyntax
                        && function.Identifier.ValueText.StartsWith("ConvertToManaged_", StringComparison.Ordinal)), setter.ToString());
                AssignmentExpressionSyntax assignment = body.Block.Statements.OfType<ExpressionStatementSyntax>()
                    .Select(statement => statement.Expression).OfType<AssignmentExpressionSyntax>().Single();
                string parameterName = setter.ParameterList.Parameters[^1].Identifier.ValueText;
                Assert.AreEqual($"__{parameterName}", assignment.Right.ToString());
            }

            MethodDeclarationSyntax namesMethod = impl.Members.OfType<MethodDeclarationSyntax>()
                .Single(method => method.Identifier.ValueText.StartsWith("Do_Abi_AcceptNames_", StringComparison.Ordinal));
            StringAssert.Contains(namesMethod.ToString(), "Span<string>");
            StringAssert.Contains(namesMethod.ToString(), "CopyToManaged_value");
            StringAssert.Contains(namesMethod.ToString(), "ArrayPool<string>.Shared.Return");

            ClassDeclarationSyntax methods = CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
                .OfType<ClassDeclarationSyntax>().Single(type => type.Identifier.ValueText == "IWidget2Methods");
            MethodDeclarationSyntax passStamps = methods.Members.OfType<MethodDeclarationSyntax>()
                .Single(method => method.Identifier.ValueText == "AcceptStamps");
            Assert.IsFalse(passStamps.ToString().Contains("__value_span.Clear()", StringComparison.Ordinal), passStamps.ToString());
            StringAssert.Contains(passStamps.ToString(), "CopyToUnmanaged_value");
            MethodDeclarationSyntax fillStamps = methods.Members.OfType<MethodDeclarationSyntax>()
                .Single(method => method.Identifier.ValueText == "FillBoth");
            StringAssert.Contains(fillStamps.ToString(), "__stamps_span.Clear()");
            MethodDeclarationSyntax passObjects = methods.Members.OfType<MethodDeclarationSyntax>()
                .Single(method => method.Identifier.ValueText == "AcceptObjects");
            StringAssert.Contains(passObjects.ToString(), "__value_span.Clear()");
            MethodDeclarationSyntax passStrings = methods.Members.OfType<MethodDeclarationSyntax>()
                .Single(method => method.Identifier.ValueText == "AcceptNames");
            StringAssert.Contains(passStrings.ToString(), "__value_pinnedHandleSpan.Clear()");

            MethodDeclarationSyntax fillPayloads = impl.Members.OfType<MethodDeclarationSyntax>()
                .Single(method => method.Identifier.ValueText.StartsWith("Do_Abi_FillPayloadsAndTypes_", StringComparison.Ordinal));
            LocalFunctionStatementSyntax disposer = fillPayloads.DescendantNodes().OfType<LocalFunctionStatementSyntax>()
                .Single(function => function.AttributeLists.SelectMany(list => list.Attributes).Any(attribute =>
                    attribute.ArgumentList?.Arguments.Any(argument =>
                        argument.NameEquals?.Name.Identifier.ValueText == "Name" &&
                        argument.Expression is LiteralExpressionSyntax { Token.ValueText: "Dispose" }) == true));
            InvocationExpressionSyntax disposeCall = fillPayloads.DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Single(call => call.Expression is IdentifierNameSyntax name && name.Identifier.ValueText == disposer.Identifier.ValueText);
            InvocationExpressionSyntax clearCall = disposeCall.Ancestors().OfType<BlockSyntax>().First().Statements
                .OfType<ExpressionStatementSyntax>().Select(statement => statement.Expression).OfType<InvocationExpressionSyntax>()
                .First(call => call.SpanStart > disposeCall.SpanStart &&
                    call.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Clear" });
            Assert.IsTrue(disposeCall.SpanStart < clearCall.SpanStart,
                "Resource-bearing struct elements must be disposed before their native storage is cleared.");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("PrimitiveThenString", false)]
    [DataRow("StringThenPrimitive", false)]
    [DataRow("TwoStrings", true)]
    [DataRow("NestedPayload", true)]
    [DataRow("Payload", true)]
    public void StructConvertToUnmanaged_OnlyEmitsNecessaryCleanup(string name, bool needsCleanup)
    {
        string directory = Directory.CreateTempSubdirectory("ProjectionStructCleanupTest_").FullName;
        try
        {
            string output = GenerateSources(directory, referenceProjection: false, exclusiveTo: true);
            string source = File.ReadAllText(Path.Combine(output, "Contoso.cs"));
            _ = ProjectionWriterRunner.CompileSources(
                Directory.GetFiles(output, "*.cs").Select(File.ReadAllText),
                Path.Combine(directory, "Projection.dll"));
            ClassDeclarationSyntax marshaller = CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
                .OfType<ClassDeclarationSyntax>().Single(type => type.Identifier.ValueText == $"{name}Marshaller");
            MethodDeclarationSyntax conversion = marshaller.Members.OfType<MethodDeclarationSyntax>()
                .Single(method => method.Identifier.ValueText == "ConvertToUnmanaged");
            BlockSyntax body = conversion.Body!;
            TryStatementSyntax? cleanup = body.Statements.OfType<TryStatementSyntax>().SingleOrDefault();
            Assert.AreEqual(needsCleanup, cleanup is not null, conversion.ToString());
            BlockSyntax assignments = cleanup?.Block ?? body;
            string[] fields = assignments.Statements.OfType<ExpressionStatementSyntax>()
                .Select(statement => statement.Expression).OfType<AssignmentExpressionSyntax>()
                .Select(assignment => assignment.Left).OfType<MemberAccessExpressionSyntax>()
                .Select(member => member.Name.Identifier.ValueText).ToArray();
            TypeDefinition definition = ModuleDefinition.FromFile(Path.Combine(directory, "Contoso.winmd"))
                .TopLevelTypes.Single(type => type.Name == name);
            CollectionAssert.AreEqual(definition.Fields.Where(field => !field.IsStatic)
                .Select(field => field.Name!.Value).ToArray(), fields);
            if (cleanup is not null)
            {
                Assert.HasCount(1, cleanup.Catches);
                Assert.IsTrue(cleanup.Catches[0].Block.Statements.Last() is ThrowStatementSyntax { Expression: null });
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Known reference shapes use literal clearing flags; other layouts may use a correct literal or the runtime intrinsic.
    /// </summary>
    [TestMethod]
    [DataRow("AcceptObjects", "true", true)]
    [DataRow("AcceptNames", "true", true)]
    [DataRow("AcceptWidgets", "true", true)]
    [DataRow("AcceptInterfaces", "true", true)]
    [DataRow("FillTypes", "true", true)]
    [DataRow("AcceptNullable", null, false)]
    [DataRow("AcceptPairs", null, true)]
    [DataRow("AcceptDates", null, false)]
    [DataRow("AcceptPayloads", null, true)]
    [DataRow("AcceptStamps", null, false)]
    public void ManagedPoolReturns_UseKnownReferenceFlagsOrSafeFallbacks(string name, string? expectedLiteral, bool containsReferences)
    {
        string directory = Directory.CreateTempSubdirectory("ProjectionArrayPoolFlagsTest_").FullName;
        try
        {
            string output = GenerateSources(directory, referenceProjection: false, exclusiveTo: true);
            string source = File.ReadAllText(Path.Combine(output, "Contoso.cs"));
            MethodDeclarationSyntax callback = CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
                .OfType<MethodDeclarationSyntax>().Single(method =>
                    method.Identifier.ValueText.StartsWith($"Do_Abi_{name}_", StringComparison.Ordinal));
            ArgumentSyntax argument = callback.DescendantNodes().OfType<ArgumentSyntax>().Single(argument =>
                argument.NameColon?.Name.Identifier.ValueText == "clearArray");
            if (expectedLiteral is not null)
            {
                Assert.AreEqual(expectedLiteral, argument.Expression.ToString(), callback.ToString());
            }
            else if (argument.Expression.IsKind(SyntaxKind.TrueLiteralExpression) ||
                argument.Expression.IsKind(SyntaxKind.FalseLiteralExpression))
            {
                Assert.AreEqual(containsReferences, argument.Expression.IsKind(SyntaxKind.TrueLiteralExpression), callback.ToString());
            }
            else
            {
                StringAssert.StartsWith(argument.Expression.ToString(), "RuntimeHelpers.IsReferenceOrContainsReferences<");
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(15)]
    [DataRow(16)]
    [DataRow(17)]
    [DataRow(33)]
    public void NativeSetters_RetainExactlySizedOwnedArrays(int length)
    {
        RunRuntimeFixture(length.ToString());
    }

    [TestMethod]
    public void NativeSetters_TranslateConversionFailuresWithoutCallingSetter()
    {
        RunRuntimeFixture("conversion-failure");
    }

    [TestMethod]
    public void NativeSetters_PreserveRetainedArrayWhenSetterThrows()
    {
        RunRuntimeFixture("setter-failure");
    }

    [TestMethod]
    public void NativeAccessors_PreserveGettersScalarSettersAndSpanParameters()
    {
        RunRuntimeFixture("other-members");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(15)]
    [DataRow(16)]
    [DataRow(17)]
    [DataRow(33)]
    [DataRow(64)]
    public void NativeArrayMethods_PreserveExactSpanLengths(int length)
    {
        RunRuntimeFixture($"methods:{length}");
    }

    [TestMethod]
    [DataRow(17)]
    [DataRow(33)]
    public void NativeArrayMethods_DoNotRetainMarshalledObjects(int length)
    {
        RunRuntimeFixture($"retention:{length}");
    }

    [TestMethod]
    [DataRow(17)]
    [DataRow(33)]
    public void RcwFillArrays_FailureDoesNotReleaseStalePoolContents(int length)
    {
        RunRuntimeFixture($"fill-failure:{length}");
    }

    [TestMethod]
    [DataRow(17)]
    [DataRow(33)]
    public void RcwPassArrays_FailureDoesNotReleaseStalePoolContents(int length)
    {
        RunRuntimeFixture($"pass-failure:{length}");
    }

    [TestMethod]
    [DataRow(17)]
    [DataRow(33)]
    public void RcwMappedArrays_ReturnTemporaryStorage(int length)
    {
        RunRuntimeFixture($"mapped-rental:{length}");
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        if (RuntimeFixture.IsValueCreated)
        {
            Directory.Delete(RuntimeFixture.Value, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("nullable", 0)]
    [DataRow("nullable", 1)]
    [DataRow("nullable", 16)]
    [DataRow("nullable", 17)]
    [DataRow("nullable", 33)]
    [DataRow("pairs", 0)]
    [DataRow("pairs", 1)]
    [DataRow("pairs", 16)]
    [DataRow("pairs", 17)]
    [DataRow("pairs", 33)]
    [DataRow("types", 0)]
    [DataRow("types", 1)]
    [DataRow("types", 16)]
    [DataRow("types", 17)]
    [DataRow("types", 33)]
    public void RcwArrayMethods_RoundTripMappedReferenceAndTypeElements(string elementType, int length)
    {
        RunRuntimeFixture($"array-abi:{elementType}:{length}");
    }

    [TestMethod]
    [DataRow("type")]
    [DataRow("array")]
    [DataRow("return")]
    [DataRow("managed")]
    [DataRow("success")]
    public void NativeOutputs_RollBackScalarAndAllocatedArrayResources(string failure)
    {
        RunRuntimeFixture($"output-rollback:{failure}");
    }

    [TestMethod]
    [DataRow("single", false)]
    [DataRow("trailing-blittable", false)]
    [DataRow("leading-blittable", true)]
    [DataRow("two-owned", true)]
    [DataRow("mapped-out", true)]
    [DataRow("return", true)]
    [DataRow("receive-array", true)]
    [DataRow("resource-free-fill", true)]
    [DataRow("blittable-fill", false)]
    public void ScalarOutputRollback_FollowsOutputConversionOrder(string scenario, bool needsCleanup)
    {
        string directory = Directory.CreateTempSubdirectory("ProjectionScalarCleanupTest_").FullName;
        try
        {
            string metadata = ArrayPropertyMetadata.Create(directory, exclusiveTo: true);
            ModuleDefinition module = ModuleDefinition.FromFile(metadata);
            TypeDefinition iface = module.TopLevelTypes.Single(type => type.FullName == "Contoso.IWidget2");
            MethodDefinition method = iface.Methods.Single(method => method.Name == "GetName");
            TypeSignature? additional = scenario switch
            {
                "trailing-blittable" or "leading-blittable" => new ByReferenceTypeSignature(module.CorLibTypeFactory.Int32),
                "two-owned" => new ByReferenceTypeSignature(module.CorLibTypeFactory.String),
                "mapped-out" => new ByReferenceTypeSignature(module.TopLevelTypes.Single(
                    type => type.FullName == "Windows.Foundation.DateTime").ToTypeSignature(true)),
                "receive-array" => new ByReferenceTypeSignature(new SzArrayTypeSignature(module.CorLibTypeFactory.Int32)),
                "resource-free-fill" => new SzArrayTypeSignature(module.TopLevelTypes.Single(
                    type => type.FullName == "Contoso.Stamp").ToTypeSignature(true)),
                "blittable-fill" => new SzArrayTypeSignature(module.CorLibTypeFactory.Int32),
                _ => null
            };
            if (additional is not null)
            {
                if (scenario == "leading-blittable")
                {
                    method.Signature!.ParameterTypes.Insert(0, additional);
                }
                else
                {
                    method.Signature!.ParameterTypes.Add(additional);
                }
            }
            if (scenario == "return")
            {
                method.Signature!.ReturnType = iface.Methods.Single(candidate => candidate.Name == "GetOutputs").Signature!.ReturnType;
            }
            method.ParameterDefinitions.Clear();
            for (int i = 0; i < method.Signature!.ParameterTypes.Count; i++)
            {
                method.ParameterDefinitions.Add(new ParameterDefinition((ushort)(i + 1), $"value{i}", ParameterAttributes.Out));
            }
            module.Write(metadata);
            string output = Path.Combine(directory, "generated");
            ProjectionWriter.Run(new ProjectionWriterOptions
            {
                InputPaths = [metadata],
                OutputFolder = output,
                OutputAssemblyName = "Projection",
                Include = ["Contoso"],
                PublicExclusiveToTypes = ["Contoso.IWidget2"],
                IdicExclusiveToTypes = ["Contoso.IWidget2"]
            });
            _ = ProjectionWriterRunner.CompileSources(
                Directory.GetFiles(output, "*.cs").Select(File.ReadAllText), Path.Combine(directory, "Projection.dll"));
            string source = File.ReadAllText(Path.Combine(output, "Contoso.cs"));
            MethodDeclarationSyntax callback = CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
                .OfType<MethodDeclarationSyntax>().Single(candidate =>
                    candidate.Identifier.ValueText.StartsWith("Do_Abi_GetName_", StringComparison.Ordinal));
            CatchClauseSyntax[] catches = callback.DescendantNodes().OfType<CatchClauseSyntax>().ToArray();
            Assert.HasCount(1, catches.Where(clause => clause.Declaration is not null).ToArray());
            CatchClauseSyntax? cleanup = catches.SingleOrDefault(clause => clause.Declaration is null);
            Assert.AreEqual(needsCleanup, cleanup is not null, callback.ToString());
            if (cleanup is not null)
            {
                Assert.IsTrue(cleanup.Block.Statements.Last() is ThrowStatementSyntax { Expression: null });
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void ReceiveArray_NullOutputPointers_ReturnEPointer()
    {
        RunRuntimeFixture("null-receive-array-outputs");
    }

    [TestMethod]
    [DataRow("string", "success")]
    [DataRow("string", "managed")]
    [DataRow("type", "success")]
    [DataRow("type", "managed")]
    [DataRow("type", "conversion")]
    public void NativeScalarOutputs_PreserveValuesAndFailureInitialization(string shape, string failure)
    {
        RunRuntimeFixture($"scalar-output:{shape}:{failure}");
    }

    /// <summary>
    /// The allocating marshaller handles its own failures, so a final receive array needs no duplicate rollback.
    /// </summary>
    [TestMethod]
    [DataRow("Nullable")]
    [DataRow("Pairs")]
    [DataRow("Types")]
    public void FinalReceiveArray_OmitsRedundantRollback(string name)
    {
        string directory = Directory.CreateTempSubdirectory("ProjectionFinalArrayTest_").FullName;
        try
        {
            string output = GenerateSources(directory, referenceProjection: false, exclusiveTo: true);
            string source = File.ReadAllText(Path.Combine(output, "Contoso.cs"));
            MethodDeclarationSyntax callback = CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
                .OfType<MethodDeclarationSyntax>().Single(method =>
                    method.Identifier.ValueText.StartsWith($"Do_Abi_Receive{name}_", StringComparison.Ordinal));
            Assert.IsTrue(callback.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(call =>
                call.Expression is IdentifierNameSyntax { Identifier.ValueText: "ConvertToUnmanaged_value" }), callback.ToString());
            Assert.IsFalse(callback.ToString().Contains("Free_value", StringComparison.Ordinal), callback.ToString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("void", false)]
    [DataRow("blittable-return", false)]
    [DataRow("scalar-after-array", false)]
    [DataRow("return", true)]
    [DataRow("blittable-fill", false)]
    [DataRow("fill", true)]
    [DataRow("resource-free-fill", true)]
    public void ReceiveArrayRollback_FollowsOutputConversionOrder(string scenario, bool requiresFinalArrayCleanup)
    {
        string directory = Directory.CreateTempSubdirectory("ProjectionArrayCleanupOrderTest_").FullName;
        try
        {
            string metadata = ArrayPropertyMetadata.Create(directory, exclusiveTo: true);
            ModuleDefinition module = ModuleDefinition.FromFile(metadata);
            TypeDefinition iface = module.TopLevelTypes.Single(type => type.FullName == "Contoso.IWidget2");
            MethodDefinition method = iface.Methods.Single(method => method.Name == "GetFinalOutputs");
            if (scenario == "void")
            {
                method.Signature!.ReturnType = module.CorLibTypeFactory.Void;
            }
            else if (scenario == "return")
            {
                method.Signature!.ReturnType = iface.Methods.Single(method => method.Name == "GetOutputs").Signature!.ReturnType;
            }
            else if (scenario is "blittable-fill" or "fill" or "resource-free-fill" or "scalar-after-array")
            {
                TypeSignature element = scenario switch
                {
                    "fill" or "scalar-after-array" => module.CorLibTypeFactory.Object,
                    "resource-free-fill" => module.TopLevelTypes.Single(type => type.FullName == "Contoso.Stamp").ToTypeSignature(true),
                    _ => module.CorLibTypeFactory.Int32
                };
                TypeSignature parameterType = scenario == "scalar-after-array"
                    ? new ByReferenceTypeSignature(element)
                    : new SzArrayTypeSignature(element);
                method.Signature!.ParameterTypes.Add(parameterType);
                method.ParameterDefinitions.Add(new ParameterDefinition(
                    (ushort)method.Signature.ParameterTypes.Count, "last", ParameterAttributes.Out));
            }
            module.Write(metadata);
            string output = Path.Combine(directory, "generated");
            ProjectionWriter.Run(new ProjectionWriterOptions
            {
                InputPaths = [metadata],
                OutputFolder = output,
                OutputAssemblyName = "Projection",
                Include = ["Contoso"],
                PublicExclusiveToTypes = ["Contoso.IWidget2"],
                IdicExclusiveToTypes = ["Contoso.IWidget2"]
            });
            _ = ProjectionWriterRunner.CompileSources(
                Directory.GetFiles(output, "*.cs").Select(File.ReadAllText), Path.Combine(directory, "Projection.dll"));
            string source = File.ReadAllText(Path.Combine(output, "Contoso.cs"));
            MethodDeclarationSyntax callback = CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
                .OfType<MethodDeclarationSyntax>().Single(method =>
                    method.Identifier.ValueText.StartsWith("Do_Abi_GetFinalOutputs_", StringComparison.Ordinal));
            string body = callback.ToString();
            StringAssert.Contains(body, "Free_numbers");
            StringAssert.Contains(body, "WindowsRuntimeUnknownMarshaller.Free(*iface)");
            Assert.AreEqual(requiresFinalArrayCleanup, body.Contains("Free_types", StringComparison.Ordinal), body);
            if (scenario == "scalar-after-array")
            {
                AssignmentExpressionSyntax scalarConversion = callback.DescendantNodes().OfType<AssignmentExpressionSyntax>()
                    .Single(assignment => assignment.Left.ToString() == "*last" && assignment.Right is InvocationExpressionSyntax);
                InvocationExpressionSyntax receiveConversion = callback.DescendantNodes().OfType<InvocationExpressionSyntax>()
                    .Single(call => call.Expression is IdentifierNameSyntax { Identifier.ValueText: "ConvertToUnmanaged_types" });
                Assert.IsTrue(scalarConversion.SpanStart < receiveConversion.SpanStart,
                    "A potentially throwing scalar conversion must precede receive arrays even when declared after them.");
                StringAssert.Contains(body, "WindowsRuntimeUnknownMarshaller.Free(*last)");
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("array")]
    [DataRow("managed")]
    [DataRow("success")]
    public void NativeFinalReceiveArray_RollsBackEarlierOutputs(string failure)
    {
        RunRuntimeFixture($"final-output-rollback:{failure}");
    }

    [TestMethod]
    [DataRow(0, "return")]
    [DataRow(2, "copy")]
    [DataRow(17, "copy")]
    [DataRow(17, "copy-first")]
    [DataRow(33, "copy-last")]
    [DataRow(2, "return")]
    [DataRow(17, "return")]
    [DataRow(2, "managed")]
    [DataRow(17, "managed")]
    [DataRow(2, "null")]
    [DataRow(0, "success")]
    [DataRow(2, "success")]
    [DataRow(17, "success")]
    public void NativeFillOutputs_RollBackOnlyOwnedContents(int length, string failure)
    {
        RunRuntimeFixture($"fill-rollback:{length}:{failure}");
    }

    [TestMethod]
    [DataRow(2)]
    [DataRow(17)]
    public void NativePartialFillOutputs_DoNotMarshalStaleTemporaryElements(int length)
    {
        RunRuntimeFixture($"fill-rollback:{length}:partial");
    }

    [TestMethod]
    public void SharedArrayClear_UsesAbiElementSizeAndPreservesGuards()
    {
        RunRuntimeFixture("shared-clear");
    }

    [TestMethod]
    [DataRow(2)]
    [DataRow(17)]
    public void NativeStructFillRollback_ClearsCompleteAbiBuffers(int length)
    {
        RunRuntimeFixture($"struct-fill-rollback:{length}");
    }

    [TestMethod]
    [DataRow(2)]
    [DataRow(17)]
    public void RcwResourceFreeStructArrays_DoNotRequireDisposal(int length)
    {
        RunRuntimeFixture($"resource-free:{length}");
    }

    private static string GenerateSources(string directory, bool referenceProjection, bool exclusiveTo)
    {
        string metadata = ArrayPropertyMetadata.Create(directory, exclusiveTo);
        string output = Path.Combine(directory, referenceProjection ? "reference" : "generated");
        ProjectionWriter.Run(new ProjectionWriterOptions
        {
            InputPaths = [metadata],
            OutputFolder = output,
            OutputAssemblyName = "Projection",
            Include = ["Contoso"],
            PublicExclusiveToTypes = ["Contoso.IWidget2"],
            IdicExclusiveToTypes = ["Contoso.IWidget2"],
            ReferenceProjection = referenceProjection
        });
        return output;
    }

    private static string CreateRuntimeFixture()
    {
        string directory = Directory.CreateTempSubdirectory("ProjectionArrayPropertyRuntimeTest_").FullName;

        try
        {
            string output = GenerateSources(directory, referenceProjection: false, exclusiveTo: true);
            string projection = ProjectionWriterRunner.CompileSources(
                Directory.GetFiles(output, "*.cs").Select(File.ReadAllText),
                Path.Combine(directory, "WinRT.Sdk.Projection.dll"));
            string referenceOutput = Path.Combine(directory, "sdk-reference");
            Directory.CreateDirectory(referenceOutput);
            string referenceMetadata = ArrayPropertyMetadata.Create(referenceOutput, exclusiveTo: true, includeArrayProperties: false);
            ProjectionWriter.Run(new ProjectionWriterOptions
            {
                InputPaths = [referenceMetadata],
                OutputFolder = referenceOutput,
                OutputAssemblyName = "Projection",
                // Only the class hierarchy needs a reference projection; the ABI harness targets the implementation.
                Include = ["Contoso"],
                ReferenceProjection = true
            });
            string sdkReference = ProjectionWriterRunner.CompileSources(
                Directory.GetFiles(referenceOutput, "*.cs").Select(File.ReadAllText),
                Path.Combine(referenceOutput, "Microsoft.Windows.SDK.NET.dll"),
                referenceProjection: true);
            using Stream resource = typeof(Test_ArrayProperties).Assembly.GetManifestResourceStream(
                "ProjectionWriterTest.Resources.ArrayPropertySetterTests.cs")!;
            using StreamReader reader = new(resource);
            string app = ProjectionWriterRunner.CompileSources(
                [reader.ReadToEnd()],
                Path.Combine(directory, "ArrayPropertySetterTests.dll"),
                outputKind: OutputKind.ConsoleApplication,
                additionalReferences: [projection]);
            string[] references = [projection, .. ProjectionWriterRunner.GetRuntimeReferencePaths()];
            string responseFile = Path.Combine(directory, "interop.rsp");
            File.WriteAllLines(responseFile,
            [
                $"--reference-assembly-paths {sdkReference},{string.Join(",", references)}",
                $"--implementation-assembly-paths {app},{string.Join(",", references)}",
                $"--output-assembly-path {app}",
                $"--winrt-sdk-projection-assembly-path {projection}",
                $"--generated-assembly-directory {directory}",
                "--use-windows-ui-xaml-projections false",
                "--validate-winrt-runtime-assembly-version true",
                "--validate-winrt-runtime-dll-version-2-references true",
                "--enable-incremental-generation false",
                "--treat-warnings-as-errors true",
                "--max-degrees-of-parallelism 1"
            ]);
            (int exitCode, string log) = ProjectionWriterRunner.Run(
                ProjectionWriterRunner.GetRequiredFilePath("InteropGeneratorAssemblyPath"), $"@{responseFile}");
            Assert.AreEqual(0, exitCode, log);
            Assert.IsTrue(File.Exists(Path.Combine(directory, "WinRT.Interop.dll")));
            ModuleDefinition interopModule = ModuleDefinition.FromFile(Path.Combine(directory, "WinRT.Interop.dll"));
            foreach (string name in new[] { "ABI.System.<int>ArrayMarshaller", "ABI.Contoso.<<Contoso>Stamp>ArrayMarshaller" })
            {
                TypeDefinition marshaller = interopModule.GetAllTypes().Single(type => type.FullName == name);
                Assert.IsFalse(marshaller.Methods.Any(method => method.Name == "Dispose"));
                Assert.IsTrue(marshaller.Methods.Any(method => method.Name == "Free"));
            }
            TypeDefinition objects = interopModule.GetAllTypes().Single(type => type.FullName == "ABI.System.<object>ArrayMarshaller");
            Assert.IsTrue(objects.Methods.Any(method => method.Name == "Dispose"));
            TypeDefinition payloads = interopModule.GetAllTypes().Single(type => type.FullName == "ABI.Contoso.<<Contoso>Payload>ArrayMarshaller");
            Assert.IsTrue(payloads.Methods.Any(method => method.Name == "Dispose"),
                "An HRESULT field must not hide resource-bearing fields later in the struct.");
            File.Copy(typeof(WindowsRuntimeObject).Assembly.Location, Path.Combine(directory, "WinRT.Runtime.dll"));
            File.WriteAllText(Path.Combine(directory, "ArrayPropertySetterTests.runtimeconfig.json"), """
                {"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}
                """);
            return directory;
        }
        catch
        {
            Directory.Delete(directory, recursive: true);
            throw;
        }
    }

    private static void RunRuntimeFixture(string scenario)
    {
        (int exitCode, string log) = ProjectionWriterRunner.Run(
            Path.Combine(RuntimeFixture.Value, "ArrayPropertySetterTests.dll"), scenario);
        Assert.AreEqual(0, exitCode, $"Native array property scenario '{scenario}' failed:\n{log}");
    }
}
