using FlowOnRails.Analysis;
using FlowOnRails.Analysis.Internal;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FlowOnRails.Analyzers.Tests;

public partial class ErrorFlowAnalyzerTests
{
    [Theory]
    [InlineData("method", false)]
    [InlineData("method", true)]
    [InlineData("local", false)]
    [InlineData("local", true)]
    [InlineData("lambda", false)]
    [InlineData("lambda", true)]
    public void ArgumentFlow_AgreesAcrossSourcePeAndCompilationReferences(string bodyKind, bool named)
    {
        const string producerSource = """
            using FlowOnRails;
            namespace Producer {
                public sealed record Kept : Error;
                public sealed record Ignored : Error;
                public static class Api {
                    public static RailFor<int> First(Error first, Error second) => Rail.Fail<int>(first);
                }
            }
            """;
        var call = named
            ? "Producer.Api.First(second: new Producer.Ignored(), first: new Producer.Kept())"
            : "Producer.Api.First(new Producer.Kept(), new Producer.Ignored())";
        var body = bodyKind switch
        {
            "local" => $"RailFor<int> Read() => {call}; return Read();",
            "lambda" => $"System.Func<RailFor<int>> read = () => {call}; return read();",
            _ => $"return {call};"
        };
        var consumerSource = $$"""
            namespace Consumer {
                using FlowOnRails;
                public static class Subject {
                    public static FlowOnRails.RailFor<int> Read() { {{body}} }
                }
            }
            """;
        var pe = EmitProducer(producerSource, true, out var generated);
        var producer = CSharpCompilation.Create("BoundaryProducer",
            [CSharpSyntaxTree.ParseText(producerSource), CSharpSyntaxTree.ParseText(generated)],
            References, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var compilations = new[]
        {
            ApiCompilation(producerSource + consumerSource),
            ApiCompilation(consumerSource, pe),
            ApiCompilation(consumerSource, producer.ToMetadataReference())
        };

        foreach (var compilation in compilations)
        {
            Assert.Empty(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
            var result = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Consumer.Subject", "Read"));

            Assert.Equal("Producer.Kept", Assert.Single(result.KnownErrorTypes).ToDisplayString());
            Assert.False(result.HasUnknownErrors);
            Assert.False(result.MaySucceed);
            Assert.False(result.MayBeInvalid);
        }
    }

    [Theory]
    [InlineData("public RailFor<int> Read => new Failure();", false)]
    [InlineData("public RailFor<int> this[int index] => new Failure();", true)]
    public void ExpressionBodiedGetters_ResolveThroughTheirExecutableExpression(string member, bool indexer)
    {
        var compilation = ApiCompilation($$"""
            using FlowOnRails;
            public sealed record Failure : Error;
            public sealed class Api { {{member}} }
            """);
        var property = Assert.Single(compilation.GetTypeByMetadataName("Api")!.GetMembers().OfType<IPropertySymbol>());
        var getter = property.GetMethod!;
        var declaration = Assert.IsType<ArrowExpressionClauseSyntax>(
            Assert.Single(getter.DeclaringSyntaxReferences).GetSyntax());

        if (indexer)
            Assert.IsType<IndexerDeclarationSyntax>(declaration.Parent);
        else
            Assert.IsType<PropertyDeclarationSyntax>(declaration.Parent);

        Assert.NotNull(new MethodBodyResolver(compilation).GetGraph(getter, CancellationToken.None));
        var result = new ErrorFlowAnalysis(compilation).AnalyzeMethod(getter);
        Assert.Equal("Failure", Assert.Single(result.KnownErrorTypes).Name);
        Assert.False(result.HasUnknownErrors);
    }
}
