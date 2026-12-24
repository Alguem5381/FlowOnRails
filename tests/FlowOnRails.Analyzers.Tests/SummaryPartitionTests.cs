using FlowOnRails.Analysis;
using FlowOnRails.Analysis.Internal;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

namespace FlowOnRails.Analyzers.Tests;

public partial class ErrorFlowAnalyzerTests
{
    private const string PartitionProducer = """
        using FlowOnRails;
        namespace Producer
        {
            public sealed record FirstFailure : Error;
            public sealed record SecondFailure : Error;
            public static class Api
            {
                public static RailFor<int> Choose(bool first, bool unusedA, bool unusedB, bool unusedC) =>
                    first ? new FirstFailure() : new SecondFailure();
                public static void IgnoreEmpty(bool unused) { }
                public static RailFor<int> Ignore(bool unusedFlag, Error unusedError, RailFor<int> unusedRail) =>
                    new FirstFailure();
                public static RailFor<int> ChooseError(bool flag, Error error, Error unusedError, RailFor<int> unusedRail) =>
                    flag ? Rail.Fail<int>(error) : Rail.Ok(5);
                public static RailFor<int> CaptureLambda(bool flag, bool unused)
                {
                    System.Func<RailFor<int>> read = () => flag ? new FirstFailure() : new SecondFailure();
                    return read();
                }
                public static RailFor<int> CaptureLocal(bool flag, bool unused)
                {
                    RailFor<int> Read() => flag ? new FirstFailure() : new SecondFailure();
                    return Read();
                }
                public static RailFor<int> IgnoreRef(ref bool unused, bool flag) =>
                    flag ? new FirstFailure() : new SecondFailure();
                public static RailFor<int> IgnoreIn(in bool unused, bool flag) =>
                    flag ? new FirstFailure() : new SecondFailure();
                public static void Assign(out RailFor<int> result, bool flag, bool unused)
                {
                    if (flag)
                        result = new FirstFailure();
                    else
                        result = new SecondFailure();
                }
                public static void Keep(ref RailFor<int> result, bool replace, bool unused)
                {
                    if (replace) result = new SecondFailure();
                }
            }
        }
        """;

    [Fact]
    public void SummaryPartitions_RefreshExportAfterTransitiveBodyEdit()
    {
        const string apiSource = """
            using FlowOnRails;
            namespace Producer
            {
                public sealed record FirstFailure : Error;
                public sealed record SecondFailure : Error;
                public static class Api
                {
                    public static RailFor<int> Read(bool unused) => Helper.Read(true);
                }
            }
            """;
        var compilation = ApiCompilation(apiSource).WithAssemblyName("PartitionProducer");
        var parseOptions = (CSharpParseOptions)compilation.SyntaxTrees.Single().Options;
        var dependency = CSharpSyntaxTree.ParseText(DependencySource("FirstFailure"), parseOptions);
        compilation = compilation.AddSyntaxTrees(dependency);
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new ErrorFlowGenerator().AsSourceGenerator()],
            parseOptions: parseOptions, optionsProvider: new OptionsProvider(true));
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var firstOutput, out _);
        AssertLocalAndExportedError(compilation, firstOutput, "FirstFailure");
        var updatedDependency = CSharpSyntaxTree.ParseText(DependencySource("SecondFailure"), parseOptions);
        compilation = compilation.ReplaceSyntaxTree(dependency, updatedDependency);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var updatedOutput, out _);
        AssertLocalAndExportedError(compilation, updatedOutput, "SecondFailure");

        static string DependencySource(string errorType) => $$"""
            namespace Producer
            {
                public static class Helper
                {
                    public static FlowOnRails.RailFor<int> Read(bool flag) =>
                        flag ? new {{errorType}}() : FlowOnRails.Rail.Ok(0);
                }
            }
            """;

        static void AssertLocalAndExportedError(Compilation local, Compilation output, string expectedError)
        {
            using var stream = new MemoryStream();
            var emitted = output.Emit(stream, options: new EmitOptions(metadataOnly: true, includePrivateMembers: false));
            Assert.True(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics));
            var exported = ApiCompilation("class Consumer { }", MetadataReference.CreateFromImage(stream.ToArray()));

            foreach (var compilation in new[] { local, exported })
            {
                var summary = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Producer.Api", "Read"));

                Assert.Equal(expectedError, Assert.Single(summary.KnownErrorTypes).Name);
                Assert.False(summary.HasUnknownErrors);
                Assert.False(summary.MaySucceed);
            }
        }
    }

    [Theory]
    [InlineData("Choose", 2)]
    [InlineData("Ignore", 0)]
    [InlineData("IgnoreEmpty", 0)]
    [InlineData("CaptureLambda", 4)]
    [InlineData("CaptureLocal", 4)]
    [InlineData("IgnoreRef", 4)]
    [InlineData("IgnoreIn", 4)]
    [InlineData("Assign", 2)]
    [InlineData("Keep", 6)]
    public void SummaryPartitions_SkipOnlyUnreferencedByValueInputs(string name, int expectedVariants)
    {
        var compilation = ApiCompilation(PartitionProducer);
        var method = ApiMethod(compilation, "Producer.Api", name);
        var symbols = LibrarySymbols.Create(compilation)!;
        var bodies = new MethodBodyResolver(compilation);
        var graph = bodies.GetGraph(method, CancellationToken.None)!;
        var summary = SummaryBuilder.Analyze(symbols, bodies, graph, method, CancellationToken.None);

        Assert.Equal(expectedVariants, summary.Variants.Length);
    }

    [Theory]
    [InlineData("return Api.Choose(true, false, true, false);", "FirstFailure", false)]
    [InlineData("return Api.Choose(false, unknown, unknown, unknown);", "SecondFailure", false)]
    [InlineData("return Api.Choose(unknown, true, false, true);", "FirstFailure, SecondFailure", false)]
    [InlineData("return Api.Ignore(false, null!, default);", "FirstFailure", false)]
    [InlineData("return Api.Ignore(true, new SecondFailure(), Rail.Fail<int>(new SecondFailure()));", "FirstFailure", false)]
    [InlineData("return Api.ChooseError(true, new FirstFailure(), null!, default);", "FirstFailure", false)]
    [InlineData("return Api.ChooseError(true, new SecondFailure(), new FirstFailure(), Rail.Ok(0));", "SecondFailure", false)]
    [InlineData("return Api.ChooseError(false, new FirstFailure(), new SecondFailure(), default);", "", true)]
    [InlineData("return Api.CaptureLambda(true, unknown);", "FirstFailure", false)]
    [InlineData("return Api.CaptureLambda(false, unknown);", "SecondFailure", false)]
    [InlineData("return Api.CaptureLocal(true, unknown);", "FirstFailure", false)]
    [InlineData("return Api.CaptureLocal(false, unknown);", "SecondFailure", false)]
    [InlineData("bool unused = false; return Api.IgnoreRef(ref unused, true);", "FirstFailure", false)]
    [InlineData("bool unused = true; return Api.IgnoreIn(in unused, false);", "SecondFailure", false)]
    [InlineData("Api.Assign(out var result, true, unknown); return result;", "FirstFailure", false)]
    [InlineData("Api.Assign(out var result, false, unknown); return result;", "SecondFailure", false)]
    [InlineData("RailFor<int> result = new FirstFailure(); Api.Keep(ref result, false, unknown); return result;", "FirstFailure", false)]
    [InlineData("RailFor<int> result = new FirstFailure(); Api.Keep(ref result, true, unknown); return result;", "SecondFailure", false)]
    public void SummaryPartitions_PreserveSourceAndExportedArgumentBehavior(string body, string expectedErrors, bool maySucceed)
    {
        var consumerSource = $$"""
            namespace Consumer
            {
                using FlowOnRails;
                using Producer;
                public static class Subject
                {
                    public static RailFor<int> Read(bool unknown) { {{body}} }
                }
            }
            """;
        var local = ApiCompilation(PartitionProducer + consumerSource);
        var exported = ApiCompilation(consumerSource, EmitProducer(PartitionProducer, true, out _));
        var summaries = new[] { local, exported }.Select(compilation =>
            new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Consumer.Subject", "Read"))).ToArray();

        foreach (var summary in summaries)
        {
            var actualErrors = string.Join(", ", summary.KnownErrorTypes.Select(type => type.Name).Order());
            Assert.True(expectedErrors == actualErrors,
                $"{summary.Origin}: expected {expectedErrors}, actual {actualErrors}; success={summary.MaySucceed}; invalid={summary.MayBeInvalid}; limits={string.Join("; ", summary.Limitations)}");
            Assert.Equal(maySucceed, summary.MaySucceed);
            Assert.False(summary.HasUnknownErrors);
            Assert.False(summary.MayBeInvalid);
        }
    }
}
