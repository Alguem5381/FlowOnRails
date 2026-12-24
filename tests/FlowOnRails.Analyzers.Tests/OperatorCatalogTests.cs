using FlowOnRails.Analysis;
using FlowOnRails.Analysis.Internal;
using Microsoft.CodeAnalysis;

namespace FlowOnRails.Analyzers.Tests;

public partial class ErrorFlowAnalyzerTests
{
    [Fact]
    public void OperatorCatalog_CoversPublicRailOperationsWithoutClassifyingObjectMembers()
    {
        var compilation = ApiCompilation("class Consumer { }");
        var names = new[] { "FlowOnRails.Rail", "FlowOnRails.RailFor`1" }
            .SelectMany(name => compilation.GetTypeByMetadataName(name)!.GetMembers().OfType<IMethodSymbol>())
            .Where(method => method.DeclaredAccessibility == Accessibility.Public && !method.IsStatic
                && method.MethodKind == MethodKind.Ordinary && !method.IsOverride && method.Name != "Equals")
            .Select(method => method.Name).Distinct().Order(StringComparer.Ordinal);
        Assert.Equal(names, RailOperators.Instance.Keys.Order(StringComparer.Ordinal));

        var asyncNames = new[] { "TaskExtensions", "TaskOfTExtensions", "ValueTaskExtensions", "ValueTaskOfTExtensions" }
            .SelectMany(name => compilation.GetTypeByMetadataName("FlowOnRails.Extensions.Tasks." + name)!
                .GetMembers().OfType<IMethodSymbol>())
            .Where(method => method.DeclaredAccessibility == Accessibility.Public && method.IsStatic
                && method.MethodKind == MethodKind.Ordinary)
            .Select(method => method.Name).Distinct().Order(StringComparer.Ordinal);
        Assert.Equal(asyncNames, RailOperators.Async.Keys.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("Task.FromResult(Rail.Fail(new A())).MatchAsync(() => Rail.Ok(), error => Rail.Fail(error))", "A")]
    [InlineData("FlowOnRails.Extensions.Tasks.TaskExtensions.MatchAsync(Task.FromResult(Rail.Fail(new A())), () => Rail.Ok(), error => Rail.Fail(error))", "A")]
    [InlineData("ValueTask.FromResult(Rail.Fail<int>(new A())).MatchAsync(_ => Rail.Ok(), error => Rail.Fail(error))", "A")]
    [InlineData("FlowOnRails.Extensions.Tasks.ValueTaskOfTExtensions.MatchAsync(ValueTask.FromResult(Rail.Fail<int>(new A())), _ => Rail.Ok(), error => Rail.Fail(error))", "A")]
    public void AsyncMatch_RecognizesInstanceAndStaticForms(string expression, string error)
    {
        var compilation = ApiCompilation($$"""
            using FlowOnRails;
            using FlowOnRails.Extensions.Tasks;
            using System.Threading.Tasks;
            public sealed record A : Error;
            public static class Api { public static async Task<Rail> Read() => await {{expression}}; }
            """);
        var summary = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Api", "Read"));
        Assert.Equal(error, Assert.Single(summary.KnownErrorTypes).Name);
        Assert.False(summary.HasUnknownErrors);
    }

    [Fact]
    public void AsyncMatch_DoesNotAwaitAnAwaitableUsedAsTheGenericCallbackResult()
    {
        var compilation = ApiCompilation("""
            using FlowOnRails;
            using FlowOnRails.Extensions.Tasks;
            using System.Threading.Tasks;
            public sealed record A : Error;
            public static class Api {
                public static async Task<Rail> Read() {
                    var pending = await Task.FromResult(Rail.Ok()).MatchAsync(
                        () => Task.FromException<Rail>(new System.Exception()),
                        _ => Task.FromResult(Rail.Ok()));
                    return new A();
                }
            }
            """);
        var summary = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Api", "Read"));
        Assert.Equal("A", Assert.Single(summary.KnownErrorTypes).Name);
        Assert.False(summary.HasUnknownErrors);
    }

    [Theory]
    [InlineData("Task.FromResult(Rail.Ok()).TapAsync(() => Task.FromException(new System.Exception()))")]
    [InlineData("Task.FromResult(Rail.Fail(new A())).TapErrorAsync(_ => Task.FromException(new System.Exception()))")]
    [InlineData("ValueTask.FromResult(Rail.Ok()).TapAsync(() => ValueTask.FromException(new System.Exception()))")]
    [InlineData("ValueTask.FromResult(Rail.Fail(new A())).TapErrorAsync(_ => ValueTask.FromException(new System.Exception()))")]
    public void AwaitedObserverFault_PreventsTheFollowingNormalReturn(string expression)
    {
        var compilation = ApiCompilation($$"""
            using FlowOnRails;
            using FlowOnRails.Extensions.Tasks;
            using System.Threading.Tasks;
            public sealed record A : Error;
            public static class Api {
                public static async Task<Rail> Read() {
                    await {{expression}};
                    return new A();
                }
            }
            """);
        var summary = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Api", "Read"));
        Assert.Empty(summary.KnownErrorTypes);
        Assert.False(summary.MayProduceResult);
    }
}
