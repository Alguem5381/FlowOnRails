using FlowOnRails.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace FlowOnRails.Analyzers.Tests;

public partial class ErrorFlowAnalyzerTests
{
    [Theory]
    [InlineData("return from value in Rail.Fail<int>(new A()) select value;", "A", false)]
    [InlineData("return from value in Rail.Ok(1) select value + 1;", "", true)]
    [InlineData("return from first in Rail.Ok(1) from second in Rail.Fail<int>(new B()) select first + second;", "B", false)]
    [InlineData("return from first in Rail.Fail<int>(new A()) from second in Rail.Fail<int>(new B()) select first + second;", "A", false)]
    [InlineData("return from first in First(flag) from second in Second(otherFlag) select first + second;", "A, B", true)]
    [InlineData("return from first in First(flag) let next = first + 1 from second in Second(otherFlag) select next + second;", "A, B", true)]
    [InlineData("var query = from value in Rail.Ok(1) select new A(); return query.Map(_ => 1);", "", true)]
    [InlineData("return Rail.Ok(1).SelectMany(_ => flag ? Rail.Fail<int>(new B()) : Rail.Ok(2), (_, _) => ThrowValue());", "B", false)]
    [InlineData("RailFor<int> stored = new A(); int Change() { stored = new B(); return 1; } var query = from value in Rail.Fail<int>(new C()) select Change(); return stored;", "A", false)]
    public async Task QueryOperators_PreserveFailuresAndCallbackPathsInSourceAndMetadata(
        string body, string expectedErrors, bool maySucceed)
    {
        var source = $$"""
            using FlowOnRails;
            public sealed record A : Error;
            public sealed record B : Error;
            public sealed record C : Error;
            public static class Api
            {
                public static RailFor<int> Read(bool flag, bool otherFlag) { {{body}} }
                private static RailFor<int> First(bool flag) => flag ? Rail.Ok(1) : new A();
                private static RailFor<int> Second(bool flag) => flag ? Rail.Ok(2) : new B();
                private static int ThrowValue() => throw new System.Exception();
            }
            """;
        var local = ApiCompilation(source);
        var consumer = ApiCompilation("class Consumer { }", EmitProducer(source, true, out _));

        foreach (var compilation in new[] { local, consumer })
        {
            var summary = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Api", "Read"));

            var actualErrors = string.Join(", ", summary.KnownErrorTypes.Select(type => type.Name).Order());
            Assert.True(expectedErrors == actualErrors,
                $"{summary.Origin}: expected {expectedErrors}, actual {actualErrors}; success={summary.MaySucceed}; limits={string.Join("; ", summary.Limitations)}");
            Assert.Equal(maySucceed, summary.MaySucceed);
            Assert.False(summary.HasUnknownErrors);
            Assert.DoesNotContain(summary.LimitationDetails, limitation => limitation.Code == ErrorFlowLimitationCode.UnsupportedOperation);
        }

        // Query lowering can associate several operations with related syntax.
        // Exercise the diagnostic sink as well as the method-summary API.
        var diagnostics = await AnalyzeSource(source, true, false, null);
        var declaration = Assert.Single(diagnostics, diagnostic => diagnostic.Id == "FORFLOW001"
            && diagnostic.Properties["MethodName"] == "Read");
        Assert.Equal(expectedErrors, declaration.Properties["ErrorTypes"]);
        Assert.Equal("False", declaration.Properties["HasUnknownErrors"]);
    }

    [Theory]
    [InlineData("Error error = flag ? new A() : new B(); if (error is (A or B) and var matched) return matched; return Rail.Ok(0);", "A, B")]
    [InlineData("Error error = new Parent(1); if (error is Parent { Code: 1 } matched) return matched; return Rail.Ok(0);", "Parent")]
    [InlineData("Error error = new Parent(1); if (error is Parent { Code: 1 } matched and { Code: 1 }) return matched; return Rail.Ok(0);", "Parent")]
    [InlineData("Error error = new A(); if (error is not Parent matched) return Rail.Ok(0); return matched;", "A")]
    [InlineData("Error error = new Envelope(new C()); if (error is Envelope { Inner: var inner } whole) return whole; return Rail.Ok(0);", "Envelope")]
    public void PatternDesignations_PreserveTheWholeObjectWithoutOpeningExactErrors(string body, string expectedErrors)
    {
        var source = $$"""
            using FlowOnRails;
            public record Parent(int Code) : Error;
            public sealed record A() : Parent(1);
            public sealed record B() : Parent(2);
            public sealed record C : Error;
            public record Envelope(Error Inner) : Error;
            public static class Api { public static RailFor<int> Read(bool flag, bool otherFlag) { {{body}} } }
            """;
        var local = ApiCompilation(source);
        var consumer = ApiCompilation("class Consumer { }", EmitProducer(source, true, out _));

        foreach (var compilation in new[] { local, consumer })
        {
            var summary = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Api", "Read"));

            Assert.Equal(expectedErrors, string.Join(", ", summary.KnownErrorTypes.Select(type => type.Name).Order()));
            Assert.False(summary.HasUnknownErrors);
            Assert.All(summary.ErrorCases, errorCase => Assert.True(errorCase.IsExact));
        }
    }

    [Fact]
    public void PropertyPatternVariable_DoesNotReceiveTheOuterError()
    {
        var compilation = ApiCompilation("""
            using FlowOnRails;
            public record Envelope(Error Inner) : Error;
            public sealed record Failure : Error;
            public static class Api
            {
                public static Rail Read()
                {
                    Error error = new Envelope(new Failure());
                    if (error is Envelope { Inner: var inner } whole) return inner;
                    return Rail.Ok();
                }
            }
            """);
        var summary = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Api", "Read"));

        Assert.True(summary.HasUnknownErrors);
        Assert.DoesNotContain(summary.ErrorCases, errorCase => errorCase.Type.Name == "Envelope");
    }

    [Theory]
    [InlineData("IRetryable", "A")]
    [InlineData("not IRetryable", "B")]
    [InlineData("IRetryable<object>", "A")]
    public void InterfacePatterns_FilterExactErrorsIncludingVariance(string pattern, string expectedError)
    {
        var source = $$"""
            using FlowOnRails;
            public interface IRetryable { }
            public interface IRetryable<out T> { }
            public sealed record A : Error, IRetryable, IRetryable<string>;
            public sealed record B : Error;
            public static class Api
            {
                public static Rail Read(bool flag)
                {
                    Error error = flag ? new A() : new B();
                    return error is {{pattern}} ? Rail.Fail(error) : Rail.Ok();
                }
            }
            """;
        var local = ApiCompilation(source);
        var consumer = ApiCompilation("class Consumer { }", EmitProducer(source, true, out _));

        foreach (var compilation in new[] { local, consumer })
        {
            var summary = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Api", "Read"));

            Assert.Equal(expectedError, Assert.Single(summary.KnownErrorTypes).Name);
            Assert.False(summary.HasUnknownErrors);
        }
    }

    [Fact]
    public void InterfacePattern_OnAnOpenFamilyKeepsPotentialImplementations()
    {
        var compilation = ApiCompilation("""
            using FlowOnRails;
            public interface IRetryable { }
            public record Parent : Error;
            public static class Api
            {
                public static Rail Read(Parent error) => error is IRetryable ? Rail.Fail(error) : Rail.Ok();
            }
            """);
        var summary = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Api", "Read"));

        Assert.True(summary.HasUnknownErrors);
        Assert.True(summary.HasUnresolvedConditions);
        Assert.Equal("Parent", Assert.Single(summary.KnownErrorTypes).Name);
    }

    [Theory]
    [InlineData("rail.Equals(Rail.Ok(2))")]
    [InlineData("rail.GetHashCode()")]
    [InlineData("rail.ToString()")]
    public async Task ObjectMembers_AreNotReportedAsUnsupportedRailOperators(string expression)
    {
        var diagnostics = await Analyze($$"""
            var rail = Rail.Ok(1);
            _ = {{expression}};
            return new A();
            """);
        var declaration = Assert.Single(diagnostics);

        Assert.Equal("A", declaration.Properties["ErrorTypes"]);
        Assert.DoesNotContain("Unsupported rail operator:", declaration.Properties["Limitations"]);
    }

    [Theory]
    [InlineData("int Inner() { BODY } return 0;")]
    [InlineData("System.Func<int> callback = () => { BODY }; return 0;")]
    [InlineData("Consume(() => { BODY }); return 0;")]
    public async Task NestedSwitchAction_UsesItsOwnExecutableBody(string wrapper)
    {
        using var workspace = new AdhocWorkspace();
        var body = wrapper.Replace("BODY", "Error error = new Failure(); return error $$switch { _ => 0 };");
        var source = $$"""
            using FlowOnRails;
            public sealed record Failure : Error;
            public static class Api
            {
                public static int Run() { {{body}} }
                private static void Consume(System.Func<int> callback) { }
            }
            """;
        var position = source.IndexOf("$$", StringComparison.Ordinal);
        var document = AddEditorProject(workspace.CurrentSolution, "Study")
            .AddDocument("Study.cs", SourceText.From(source.Replace("$$", "")));
        var changed = await ApplyEditorAction(Assert.Single(await SwitchActions(document, position)));
        var text = (await changed.GetDocument(document.Id)!.GetTextAsync()).ToString();

        Assert.Contains("Failure => throw", text);
        Assert.Contains("_ => 0", text);
        await AssertEditorSolutionCompiles(changed);
    }
}
