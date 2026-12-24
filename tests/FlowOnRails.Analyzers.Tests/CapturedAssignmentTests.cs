using FlowOnRails.Analysis;

namespace FlowOnRails.Analyzers.Tests;

public partial class ErrorFlowAnalyzerTests
{
    private const string CapturedAssignmentProducer = """
        namespace Producer
        {
            using FlowOnRails;
            public sealed record FirstFailure : Error;
            public sealed record SecondFailure : Error;
            public sealed record OriginalFailure : Error;
            public static class Api
            {
                public static RailFor<int> Local(bool flag, bool unused)
                {
                    var result = Rail.Ok(0);
                    result = flag ? new FirstFailure() : new SecondFailure();
                    return result;
                }
                public static RailFor<int> Parameter(RailFor<int> result, bool flag, bool unused)
                {
                    result = flag ? new FirstFailure() : new SecondFailure();
                    return result;
                }
                public static void Assign(out RailFor<int> result, bool flag, bool unused)
                {
                    result = flag ? new FirstFailure() : new SecondFailure();
                }
                public static void AssignRef(ref RailFor<int> result, bool flag, bool unused)
                {
                    result = flag ? new FirstFailure() : new SecondFailure();
                }
                public static RailFor<int> ThroughAlias(bool flag, bool unused)
                {
                    var result = Rail.Ok(0);
                    ref var alias = ref result;
                    alias = flag ? new FirstFailure() : new SecondFailure();
                    return result;
                }
                public static RailFor<int> AddressBeforeRightHandSide(bool flag, bool unused)
                {
                    var result = Rail.Ok(0);
                    result = flag ? Reset(ref result) : new SecondFailure();
                    return result;
                }
                private static RailFor<int> Reset(ref RailFor<int> result)
                {
                    result = new SecondFailure();
                    return new FirstFailure();
                }
                public static RailFor<int> Snapshot(bool flag, bool unused)
                {
                    RailFor<int> result = new OriginalFailure();
                    return KeepFirst(result, result = flag ? new FirstFailure() : new SecondFailure());
                }
                private static RailFor<int> KeepFirst(RailFor<int> first, RailFor<int> second) => first;
                public static RailFor<int> SnapshotRefinement(bool flag, bool unused)
                {
                    RailFor<int> result = new OriginalFailure();
                    if (result.IsFailure == Replace(ref result, flag)) return result;
                    return result;
                }
                private static bool Replace(ref RailFor<int> result, bool flag)
                {
                    result = flag ? new FirstFailure() : new SecondFailure();
                    return true;
                }
            }
        }
        """;

    public static IEnumerable<object[]> CapturedAssignmentCases()
    {
        foreach (var method in new[] { "Local", "Parameter", "Assign", "AssignRef", "ThroughAlias", "AddressBeforeRightHandSide", "SnapshotRefinement" })
        foreach (var (condition, errors) in new[]
        {
            ("true", "FirstFailure"),
            ("false", "SecondFailure"),
            ("unknown", "FirstFailure, SecondFailure")
        })
            yield return [method, condition, errors];

        foreach (var condition in new[] { "true", "false", "unknown" })
            yield return ["Snapshot", condition, "OriginalFailure"];
    }

    [Theory]
    [MemberData(nameof(CapturedAssignmentCases))]
    public void CapturedDestinations_WriteThroughTheirAddressWithoutChangingValueSnapshots(
        string method, string condition, string expectedErrors)
    {
        var body = method switch
        {
            "Assign" => $"Api.Assign(out var result, {condition}, unknown); return result;",
            "AssignRef" => $"var result = Rail.Ok(0); Api.AssignRef(ref result, {condition}, unknown); return result;",
            "Parameter" => $"return Api.Parameter(Rail.Ok(0), {condition}, unknown);",
            _ => $"return Api.{method}({condition}, unknown);"
        };
        var consumer = $$"""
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
        var local = ApiCompilation(CapturedAssignmentProducer + consumer);
        var metadata = ApiCompilation(consumer, EmitProducer(CapturedAssignmentProducer, true, out _));

        foreach (var compilation in new[] { local, metadata })
        {
            var summary = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Consumer.Subject", "Read"));

            Assert.Equal(expectedErrors, string.Join(", ", summary.KnownErrorTypes.Select(type => type.Name).Order()));
            Assert.False(summary.HasUnknownErrors);
            Assert.False(summary.MaySucceed);
            Assert.False(summary.MayBeInvalid);
        }
    }
}
