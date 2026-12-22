// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ProjectionWriterTest.Helpers;

namespace ProjectionWriterTest;

[TestClass]
public sealed class Test_MemberModifiers
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void RuntimeClassMembers_HideInheritedMembersExplicitly(bool referenceProjection)
    {
        string[] sources = ProjectionWriterRunner.GenerateSources(referenceProjection, "sdk",
            "Windows.UI.Xaml.Automation.Peers,Windows.UI.Xaml.Controls.Maps");
        ClassDeclarationSyntax[] classes = sources.SelectMany(static source =>
            CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()).ToArray();

        ClassDeclarationSyntax peer = classes.Single(static type => type.Identifier.ValueText == "PivotItemDataAutomationPeer");
        MethodDeclarationSyntax realize = peer.Members.OfType<MethodDeclarationSyntax>()
            .Single(static method => method.Identifier.ValueText == "Realize");
        Assert.IsTrue(realize.Modifiers.Any(SyntaxKind.NewKeyword));

        ClassDeclarationSyntax map = classes.Single(static type => type.Identifier.ValueText == "MapControl");
        foreach (string name in new[] { "Style", "StyleProperty" })
        {
            PropertyDeclarationSyntax property = map.Members.OfType<PropertyDeclarationSyntax>()
                .Single(property => property.Identifier.ValueText == name);
            Assert.IsTrue(property.Modifiers.Any(SyntaxKind.NewKeyword), name);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SetterOnlyProperty_DoesNotHideAnExcludedExclusiveInterface(bool referenceProjection)
    {
        string[] sources = ProjectionWriterRunner.GenerateSources(referenceProjection, "sdk", "Windows.ApplicationModel.Chat", idicExclusiveTo: true);
        InterfaceDeclarationSyntax iface = sources.SelectMany(static source =>
            CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().OfType<InterfaceDeclarationSyntax>())
            .Single(static type => type.Identifier.ValueText == "IChatMessage2"
                && type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().First().Name.ToString() == "Windows.ApplicationModel.Chat");
        PropertyDeclarationSyntax property = iface.Members.OfType<PropertyDeclarationSyntax>()
            .Single(static property => property.Identifier.ValueText == "From");

        Assert.IsFalse(property.Modifiers.Any(SyntaxKind.NewKeyword));
        Assert.IsTrue(property.AccessorList!.Accessors.Any(SyntaxKind.GetAccessorDeclaration));
        Assert.IsTrue(property.AccessorList.Accessors.Any(SyntaxKind.SetAccessorDeclaration));
    }
}
