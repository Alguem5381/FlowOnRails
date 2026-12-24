using FlowOnRails.Analysis.Internal;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FlowOnRails.Analyzers.Tests;

public partial class ErrorFlowAnalyzerTests
{
    [Fact]
    public void SwitchQueries_PreserveEachPointAndKeepNestedBodiesIndependent()
    {
        var compilation = ApiCompilation("""
            using FlowOnRails;
            public sealed record A : Error;
            public sealed record B : Error;
            public sealed record C : Error;
            public static class Api {
                public static void Read() {
                    Error error = new A();
                    _ = error switch { _ => 0 };
                    error = new B();
                    _ = error switch { _ => 0 };
                    int Nested() {
                        Error local = new C();
                        return local switch { _ => 0 };
                    }
                }
            }
            """);
        var tree = compilation.SyntaxTrees.Single();
        var model = compilation.GetSemanticModel(tree);
        var expressions = tree.GetRoot().DescendantNodes().OfType<SwitchExpressionSyntax>()
            .Select(selection => selection.GoverningExpression).ToArray();
        var queries = new SwitchFlowQueries(LibrarySymbols.Create(compilation)!, new MethodBodyResolver(compilation));

        foreach (var index in new[] { 1, 2, 0, 1 })
        {
            var errors = queries.ErrorsAt(model, expressions[index], CancellationToken.None);
            Assert.Equal(new[] { "A", "B", "C" }[index], Assert.Single(errors!.Cases).Type.Name);
        }

        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => queries.ErrorsAt(model, expressions[0], canceled.Token));
        Assert.NotNull(queries.ErrorsAt(model, expressions[0], CancellationToken.None));
    }
}
