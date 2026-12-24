using FlowOnRails.AspNetCore.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace FlowOnRails.AspNetCore.Generators.Tests;

public partial class GeneratorTests
{
    [Theory]
    [InlineData("HttpProblem(399)", "ProblemBuilder<E>", "399")]
    [InlineData("HttpProblem(status: Invalid)", "ProblemBuilder<E>", "Invalid")]
    [InlineData("GenericProblem(600)", "GenericProblemBuilder", "600")]
    [InlineData("GenericProblem(status: Invalid)", "GenericProblemBuilder", "Invalid")]
    public void InvalidStatus_PointsToTheAttributeArgument(
        string attribute, string builderType, string expectedExpression)
    {
        var source = Imports + $$"""
            public record E : Error;
            public static partial class Problems
            {
                private const int Invalid = 399;
                [{{attribute}}]
                private static void Configure({{builderType}} problem) { }
            }
            """;
        var result = Generate(source);
        var diagnostic = Assert.Single(result.GeneratorDiagnostics, item => item.Id == "FORHTTP004");

        Assert.Equal(expectedExpression,
            diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan));
    }

    [Fact]
    public void UnchangedDiagnosticModels_KeepValueEqualityAndUseTheCurrentSourceTree()
    {
        var source = Imports + """
            public record E : Error { public string title => "value"; }
            public static partial class Problems {
                [HttpProblem(400), AutomaticExtensions]
                private static void Configure(ProblemBuilder<E> p) => p.Title("Before");
            }
            """;
        var compilation = CreateCompilation(source);
        var options = (CSharpParseOptions)compilation.SyntaxTrees.Single().Options;
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new ProblemGenerator().AsSourceGenerator()],
            parseOptions: options, driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps: true));
        driver = driver.RunGenerators(compilation);
        Assert.Single(driver.GetRunResult().Diagnostics, diagnostic => diagnostic.Id == "FORHTTP007");

        var tree = CSharpSyntaxTree.ParseText(source.Replace("Before", "After!", StringComparison.Ordinal), options, "Source0.cs");
        var changed = compilation.ReplaceSyntaxTree(compilation.SyntaxTrees.Single(), tree);
        driver = driver.RunGenerators(changed);
        var run = driver.GetRunResult();

        Assert.All(run.Results.Single().TrackedSteps["CatalogDiagnostics"].SelectMany(step => step.Outputs),
            output => Assert.True(output.Reason is IncrementalStepRunReason.Unchanged or IncrementalStepRunReason.Cached));
        var diagnostic = Assert.Single(run.Diagnostics, item => item.Id == "FORHTTP007");
        Assert.Same(tree, diagnostic.Location.SourceTree);
        Assert.Equal("title", tree.GetText().ToString(diagnostic.Location.SourceSpan));
        Assert.Equal("Source0.cs", diagnostic.Location.GetLineSpan().Path);
    }

    [Fact]
    public void DiagnosticLocations_MoveWithSourceAndDisappearWhenTheErrorIsFixed()
    {
        var source = Imports + """
            public record E : Error;
            public static partial class Problems {
                [HttpProblem(399)] private static void Configure(ProblemBuilder<E> p) { }
            }
            """;
        var compilation = CreateCompilation(source);
        var options = (CSharpParseOptions)compilation.SyntaxTrees.Single().Options;
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new ProblemGenerator().AsSourceGenerator()], parseOptions: options);
        driver = driver.RunGenerators(compilation);
        var before = Assert.Single(driver.GetRunResult().Diagnostics, diagnostic => diagnostic.Id == "FORHTTP004");
        Assert.Equal("399", before.Location.SourceTree!.GetText().ToString(before.Location.SourceSpan));
        var movedTree = CSharpSyntaxTree.ParseText("\n\n" + source, options, "Source0.cs");
        var moved = compilation.ReplaceSyntaxTree(compilation.SyntaxTrees.Single(), movedTree);
        driver = driver.RunGenerators(moved);
        var after = Assert.Single(driver.GetRunResult().Diagnostics, diagnostic => diagnostic.Id == "FORHTTP004");

        Assert.Same(movedTree, after.Location.SourceTree);
        Assert.Equal(before.Location.SourceSpan.Start + 2, after.Location.SourceSpan.Start);
        Assert.Equal(before.Location.GetLineSpan().StartLinePosition.Line + 2,
            after.Location.GetLineSpan().StartLinePosition.Line);

        var fixedTree = CSharpSyntaxTree.ParseText(("\n\n" + source).Replace("399", "400", StringComparison.Ordinal), options, "Source0.cs");
        driver = driver.RunGenerators(moved.ReplaceSyntaxTree(movedTree, fixedTree));
        Assert.Empty(driver.GetRunResult().Diagnostics);
        Assert.Equal(2, driver.GetRunResult().Results.Single().GeneratedSources.Length);
    }
}
