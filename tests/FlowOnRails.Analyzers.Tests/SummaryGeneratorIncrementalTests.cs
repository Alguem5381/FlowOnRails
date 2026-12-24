using FlowOnRails.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

namespace FlowOnRails.Analyzers.Tests;

public partial class ErrorFlowAnalyzerTests
{
    [Fact]
    public void SummaryGeneration_BindsMethodsOnlyWhileEnabledAndRespondsToOptionChanges()
    {
        var compilation = ApiCompilation("""
            using FlowOnRails;
            public sealed record Failure : Error;
            public static class Api { public static Rail Read() => new Failure(); }
            """).WithAssemblyName("SummaryProducer");
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new ErrorFlowGenerator().AsSourceGenerator()],
            parseOptions: (CSharpParseOptions)compilation.SyntaxTrees.Single().Options,
            optionsProvider: new OptionsProvider(false),
            driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps: true));

        foreach (var enabled in new[] { false, true, false, true })
        {
            driver = driver.WithUpdatedAnalyzerConfigOptions(new OptionsProvider(enabled)).RunGenerators(compilation);
            var run = Assert.Single(driver.GetRunResult().Results);

            if (!enabled)
            {
                Assert.Empty(run.GeneratedSources);

                if (run.TrackedSteps.TryGetValue("SummaryMethods", out var skipped))
                    Assert.DoesNotContain(skipped.SelectMany(step => step.Outputs),
                        output => output.Reason != IncrementalStepRunReason.Removed);

                continue;
            }

            Assert.Single(run.GeneratedSources);
            Assert.NotEmpty(run.TrackedSteps["SummaryMethods"].SelectMany(step => step.Outputs));
        }
    }

    [Fact]
    public void SummaryGeneration_RefreshesSummariesWhenAReferencedConstantChanges()
    {
        var compilation = ApiCompilation("""
            using FlowOnRails;
            public sealed record Failure : Error;
            public static class Api
            {
                public static Rail Read() => Flags.Succeed ? Rail.Ok() : new Failure();
            }
            """).WithAssemblyName("SummaryProducer");
        var parseOptions = (CSharpParseOptions)compilation.SyntaxTrees.Single().Options;
        var flags = CSharpSyntaxTree.ParseText("public static class Flags { public const bool Succeed = false; }", parseOptions);
        compilation = compilation.AddSyntaxTrees(flags);
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new ErrorFlowGenerator().AsSourceGenerator()],
            parseOptions: parseOptions, optionsProvider: new OptionsProvider(true),
            driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps: true));
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var firstOutput, out _);
        var first = ReadExportedSummary(firstOutput);

        Assert.False(first.MaySucceed);
        Assert.Equal("Failure", Assert.Single(first.KnownErrorTypes).Name);
        var updatedFlags = CSharpSyntaxTree.ParseText("public static class Flags { public const bool Succeed = true; }", parseOptions);
        compilation = compilation.ReplaceSyntaxTree(flags, updatedFlags);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var updatedOutput, out _);
        var updated = ReadExportedSummary(updatedOutput);

        Assert.True(updated.MaySucceed);
        Assert.Empty(updated.KnownErrorTypes);
        Assert.False(updated.HasUnknownErrors);

        static ErrorFlowSummary ReadExportedSummary(Compilation output)
        {
            using var stream = new MemoryStream();
            var emitted = output.Emit(stream, options: new EmitOptions(metadataOnly: true, includePrivateMembers: false));
            Assert.True(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics));
            var consumer = ApiCompilation("class Consumer { }", MetadataReference.CreateFromImage(stream.ToArray()));
            var summary = new ErrorFlowAnalysis(consumer).AnalyzeMethod(ApiMethod(consumer, "Api", "Read"));
            Assert.Equal(ErrorFlowSummaryOrigin.AssemblyMetadata, summary.Origin);

            return summary;
        }
    }

    [Fact]
    public void SummaryMetadata_RemainsAvailableWhenImplementationOutputsAreSkipped()
    {
        var compilation = ApiCompilation("""
            using FlowOnRails;
            public sealed record Failure : Error;
            public static class Api { public static Rail Read() => new Failure(); }
            """).WithAssemblyName("SummaryProducer");
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new ErrorFlowGenerator().AsSourceGenerator()],
            parseOptions: (CSharpParseOptions)compilation.SyntaxTrees.Single().Options,
            optionsProvider: new OptionsProvider(true),
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.Implementation));
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Single(driver.GetRunResult().Results.Single().GeneratedSources);
        using var stream = new MemoryStream();
        var emitted = output.Emit(stream, options: new EmitOptions(metadataOnly: true, includePrivateMembers: false));
        Assert.True(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics));
        var consumer = ApiCompilation("class Consumer { }", MetadataReference.CreateFromImage(stream.ToArray()));
        var summary = new ErrorFlowAnalysis(consumer).AnalyzeMethod(ApiMethod(consumer, "Api", "Read"));

        Assert.Equal(ErrorFlowSummaryOrigin.AssemblyMetadata, summary.Origin);
        Assert.Equal("Failure", Assert.Single(summary.KnownErrorTypes).Name);
        Assert.False(summary.HasUnknownErrors);
    }
}
