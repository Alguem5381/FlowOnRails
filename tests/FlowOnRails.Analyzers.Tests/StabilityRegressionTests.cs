using FlowOnRails.Analysis;
using Microsoft.CodeAnalysis;

namespace FlowOnRails.Analyzers.Tests;

public partial class ErrorFlowAnalyzerTests
{
    [Theory]
    [InlineData("int retries = 3", "RailFor<int>", "return Read();")]
    [InlineData("System.Threading.CancellationToken cancellation = default", "RailFor<int>", "return Read();")]
    [InlineData("Rail optional = default, int retries = 3", "RailFor<int>", "return Read();")]
    [InlineData("int retries = 3", "RailFor<int>", "=> Read();")]
    [InlineData("System.Threading.CancellationToken cancellation = default", "System.Threading.Tasks.Task<RailFor<int>>", "return System.Threading.Tasks.Task.FromResult(Read());")]
    public async Task OptionalParameters_KeepBodyDeclarationAndInvocationSummaries(
        string parameters, string returnType, string body)
    {
        var methodBody = body.StartsWith("=>", StringComparison.Ordinal) ? body : "{ " + body + " }";
        var diagnostics = await AnalyzeSource($$"""
            using FlowOnRails;
            public sealed record Failure : Error;
            public static class Api
            {
                public static {{returnType}} Subject({{parameters}}) {{methodBody}}
                private static RailFor<int> Read() => new Failure();
            }
            """, true, false, null);
        var declaration = Assert.Single(diagnostics, diagnostic => diagnostic.Id == "FORFLOW001"
            && diagnostic.Properties["MethodName"] == "Subject");
        var invocation = Assert.Single(diagnostics, diagnostic => diagnostic.Id == "FORFLOW002"
            && diagnostic.Properties["MethodName"] == "Read");

        foreach (var diagnostic in new[] { declaration, invocation })
        {
            Assert.Equal("Failure", diagnostic.Properties["ErrorTypes"]);
            Assert.Equal("False", diagnostic.Properties["HasUnknownErrors"]);
            Assert.Equal("False", diagnostic.Properties["MaySucceed"]);
            Assert.Equal("", diagnostic.Properties["Limitations"]);
        }
    }

    [Fact]
    public async Task OptionalBoolean_StillAnalyzesBothPossibleArgumentValues()
    {
        var diagnostic = Assert.Single(await Analyze("return flag ? new A() : new B();", parameters: "bool flag = true"));

        Assert.Equal("A, B", diagnostic.Properties["ErrorTypes"]);
        Assert.Equal("True", diagnostic.Properties["HasUnresolvedConditions"]);
        Assert.Equal("False", diagnostic.Properties["HasUnknownErrors"]);
    }

    [Fact]
    public async Task ConstructorWithOptionalParameter_ReportsBodyCallsWithoutADeclarationSummary()
    {
        var diagnostics = await AnalyzeSource("""
            using FlowOnRails;
            public sealed record Failure : Error;
            public class Api
            {
                public Api(int retries = 3) { _ = Read(); }
                private static Rail Read() => new Failure();
            }
            """, true, false, null);
        var invocation = Assert.Single(diagnostics, diagnostic => diagnostic.Id == "FORFLOW002");

        Assert.Equal("Failure", invocation.Properties["ErrorTypes"]);
        Assert.Equal("False", invocation.Properties["HasUnknownErrors"]);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "FORFLOW001"
            && diagnostic.Properties["MethodName"] != "Read");
    }

    [Fact]
    public async Task MultipleFieldInitializers_ReportEachCallAsUnavailable()
    {
        var diagnostics = await AnalyzeSource("""
            using FlowOnRails;
            public sealed record FirstFailure : Error;
            public sealed record SecondFailure : Error;
            public class Api
            {
                private Rail first = First(), second = Second();
                private static Rail First() => new FirstFailure();
                private static Rail Second() => new SecondFailure();
            }
            """, true, false, null);
        var calls = diagnostics.Where(diagnostic => diagnostic.Id == "FORFLOW002").ToArray();

        Assert.Equal(new[] { "First", "Second" }, calls.Select(diagnostic => diagnostic.Properties["MethodName"]).Order());
        Assert.All(calls, diagnostic =>
        {
            Assert.Equal("True", diagnostic.Properties["HasUnknownErrors"]);
            Assert.Contains("Call-site flow is unavailable", diagnostic.Properties["Limitations"]);
        });
    }

    [Theory]
    [InlineData(2, 1, 1, 0, false)]
    [InlineData(2, 0, 0, 1, false)]
    [InlineData(3, 1, 1, 0, false)]
    [InlineData(3, 0, 0, 1, false)]
    [InlineData(2, 1, 1, 0, true)]
    [InlineData(3, 1, 1, 0, true)]
    [InlineData(2, 0, 1, 1, false)]
    [InlineData(3, 0, 1, 1, false)]
    public async Task InconsistentMetadataOutputs_RemainOpenIncludingUnselectedVariants(
        int version, int baseOutputs, int firstOutputs, int secondOutputs, bool disjointGuards)
    {
        var reference = MetadataWithOutputCounts(version, baseOutputs, firstOutputs, secondOutputs, disjointGuards);
        var compilation = ApiCompilation("""
            public static class Consumer
            {
                public static FlowOnRails.Rail Read() => Producer.Api.Choose(true);
            }
            """, reference);
        var analysis = new ErrorFlowAnalysis(compilation);

        foreach (var method in new[]
        {
            ApiMethod(compilation, "Producer.Api", "Choose"),
            ApiMethod(compilation, "Consumer", "Read")
        })
        {
            Assert.True(analysis.TryAnalyzeMethod(method, out var summary));
            Assert.True(summary.HasUnknownErrors);
            Assert.Contains(summary.LimitationDetails, limitation => limitation.Code == ErrorFlowLimitationCode.MetadataInvalid);
        }

        var diagnostic = Assert.Single(await AnalyzeConsumer("return Api.Choose(flag);", "Rail", false, reference));
        Assert.Equal("True", diagnostic.Properties["HasUnknownErrors"]);
        Assert.Contains("Summary metadata is invalid", diagnostic.Properties["Limitations"]);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 0)]
    [InlineData(3, 1)]
    public void ConsistentMetadataOutputs_PreserveSupportedLegacyAndCurrentSummaries(int version, int outputCount)
    {
        var reference = MetadataWithOutputCounts(version, outputCount, outputCount, outputCount, false);
        var compilation = ApiCompilation("class Consumer { }", reference);
        var summary = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Producer.Api", "Choose"));

        Assert.Equal(ErrorFlowSummaryOrigin.AssemblyMetadata, summary.Origin);
        Assert.True(summary.MaySucceed);
        Assert.False(summary.HasUnknownErrors);
        Assert.Empty(summary.LimitationDetails);
    }

    private static MetadataReference MetadataWithOutputCounts(
        int version, int baseOutputs, int firstOutputs, int secondOutputs, bool disjointGuards)
    {
        // Construct the payload independently of the writer: zero outputs is a
        // supported legacy representation, but all alternatives must agree on it.
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        WriteSummary(baseOutputs);
        writer.Write(2);
        WriteValue(4, disjointGuards ? 1 : -1);
        WriteSummary(firstOutputs);
        WriteValue(4, disjointGuards ? 0 : -1);
        WriteSummary(secondOutputs);
        writer.Flush();

        var payload = Convert.ToBase64String(stream.ToArray());

        return EmitProducer($$"""
            [assembly: FlowOnRails.FlowAnalysisSummaryAttribute({{version}}, "M:Producer.Api.Choose(System.Boolean)~FlowOnRails.Rail", "{{payload}}")]
            namespace Producer;
            public static class Api { public static FlowOnRails.Rail Choose(bool flag) => FlowOnRails.Rail.Ok(); }
            """, false, out _);

        void WriteValue(byte kind, int boolean = -1)
        {
            writer.Write(kind);
            writer.Write(kind == 3);
            writer.Write(false);
            writer.Write(false);
            writer.Write(boolean);
            writer.Write(-1);
            writer.Write((byte)0);
            writer.Write(0);
        }

        void WriteSummary(int outputCount)
        {
            WriteValue(3);
            writer.Write(false);
            writer.Write(0);
            writer.Write(outputCount);

            for (var index = 0; index < outputCount; index++)
                WriteValue(4);
        }
    }
}
