using System.Diagnostics;
using FlowOnRails.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit.Abstractions;

namespace FlowOnRails.Analyzers.Tests;

public sealed class SummaryGeneratorScalingTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(100)]
    [InlineData(500)]
    public void UnrelatedEdit_PreservesSummariesAcrossRepeatedCompilations(int methodCount)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.CSharp14);
        var methods = string.Join(Environment.NewLine, Enumerable.Range(0, methodCount).Select(index =>
            $"public static Rail Read{index}(bool first, bool second, bool third, bool fourth) => first ? new Failure() : Rail.Ok();"));
        var source = $$"""
            using FlowOnRails;
            public sealed record Failure : Error;
            public static class Api { {{methods}} }
            """;
        var unrelatedTree = CSharpSyntaxTree.ParseText("public static class Unrelated { public const int Value = 0; }", parseOptions);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(Error).Assembly.Location).Distinct(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("ScalingProducer",
            [CSharpSyntaxTree.ParseText(source, parseOptions), unrelatedTree], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new ErrorFlowGenerator().AsSourceGenerator()],
            parseOptions: parseOptions, optionsProvider: new EnabledOptionsProvider(),
            driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps: true));
        var stopwatch = Stopwatch.StartNew();
        driver = driver.RunGenerators(compilation);
        var initialMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
        var firstRun = Assert.Single(driver.GetRunResult().Results);
        Assert.Null(firstRun.Exception);
        var originalSource = Assert.Single(firstRun.GeneratedSources).SourceText.ToString();
        Assert.Equal(methodCount, originalSource.Split("[assembly:").Length - 1);

        stopwatch.Restart();
        driver = driver.RunGenerators(compilation);
        var unchangedMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
        var unchanged = Assert.Single(driver.GetRunResult().Results);
        Assert.All(unchanged.TrackedSteps["SummaryMethods"].SelectMany(step => step.Outputs),
            step => Assert.Equal(IncrementalStepRunReason.Cached, step.Reason));
        var editMilliseconds = new List<double>();
        var editReasons = new List<string>();

        for (var edit = 1; edit <= 3; edit++)
        {
            var replacement = CSharpSyntaxTree.ParseText(
                $"public static class Unrelated {{ public const int Value = {edit}; }}", parseOptions);
            compilation = compilation.ReplaceSyntaxTree(unrelatedTree, replacement);
            unrelatedTree = replacement;
            stopwatch.Restart();
            driver = driver.RunGenerators(compilation);
            editMilliseconds.Add(stopwatch.Elapsed.TotalMilliseconds);
            var run = Assert.Single(driver.GetRunResult().Results);

            Assert.Null(run.Exception);
            Assert.Equal(originalSource, Assert.Single(run.GeneratedSources).SourceText.ToString());
            editReasons.Add(string.Join("/", run.TrackedSteps["SummaryMethods"]
                .SelectMany(step => step.Outputs).Select(step => step.Reason)));
        }

        var editDurations = string.Join(", ", editMilliseconds.Select(time => $"{time:F2} ms"));
        var methodInputReasons = string.Join(", ", editReasons);
        output.WriteLine($"Methods={methodCount}; initial={initialMilliseconds:F2} ms; unchanged={unchangedMilliseconds:F2} ms; "
            + $"unrelated edits={editDurations}; method input reasons={methodInputReasons}");
    }

    private sealed class EnabledOptionsProvider : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new EnabledOptions();
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;
    }

    private sealed class EnabledOptions : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, out string value)
        {
            value = "true";

            return key == "build_property.FlowOnRailsEnableFlowAnalysis";
        }
    }
}
