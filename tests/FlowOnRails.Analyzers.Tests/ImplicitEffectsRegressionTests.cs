using System.Runtime.Loader;
using FlowOnRails;
using FlowOnRails.Analysis;
using Microsoft.CodeAnalysis;

namespace FlowOnRails.Analyzers.Tests;

public partial class ErrorFlowAnalyzerTests
{
    [Theory]
    [InlineData("counter += 1;")]
    [InlineData("counter -= 1;")]
    [InlineData("counter++;")]
    [InlineData("--counter;")]
    [InlineData("holder.Value = 1;")]
    [InlineData("holder.Value = counter is null ? 1 : 2;")]
    [InlineData("holder[0] = counter is null ? 1 : 2;")]
    [InlineData("holder.Value += 1;")]
    [InlineData("holder.Value++;")]
    [InlineData("--holder.Value;")]
    [InlineData("holder[0] += 1;")]
    [InlineData("holder[0]++;")]
    [InlineData("(holder.Value, _) = (1, 2);")]
    [InlineData("holder.Count += 1;")]
    [InlineData("holder.Count++;")]
    public void ImplicitUserCode_DoesNotPreserveStaleCapturedRailsInSourceOrMetadata(string operation)
    {
        var source = $$"""
            using System;
            using FlowOnRails;
            public sealed record Failure : Error;
            public sealed class Counter
            {
                public static Action Callback = () => { };
                public static Counter operator +(Counter counter, int value) { Callback(); return counter; }
                public static Counter operator -(Counter counter, int value) { Callback(); return counter; }
                public static Counter operator ++(Counter counter) { Callback(); return counter; }
                public static Counter operator --(Counter counter) { Callback(); return counter; }
            }
            public sealed class Holder
            {
                public Action Callback = () => { };
                public int Value { get => 0; set => Callback(); }
                public int this[int index] { get => 0; set => Callback(); }
                public Counter Count { get => new Counter(); set => Callback(); }
            }
            public static class Api
            {
                public static Rail Read()
                {
                    var counter = new Counter();
                    var holder = new Holder();
                    Rail rail = default;
                    Counter.Callback = () => rail = Rail.Fail(new Failure());
                    holder.Callback = () => rail = Rail.Fail(new Failure());
                    // Registration already widens heap effects; restore the fact
                    // whose validity the implicit operator/setter must reconsider.
                    rail = Rail.Ok();
                    {{operation}}
                    return rail;
                }
            }
            """;

        AssertCapturedFailureIsConservativelyRepresented(source);
    }

    [Theory]
    [InlineData("+=")]
    [InlineData("-=")]
    public void CustomEventAccessors_DoNotPreserveStaleCapturedRails(string assignment)
    {
        var source = $$"""
            using System;
            using FlowOnRails;
            public sealed record Failure : Error;
            public sealed class Trigger
            {
                public event Action Run { add => value(); remove => value(); }
            }
            public static class Api
            {
                public static Rail Read()
                {
                    var trigger = new Trigger();
                    var rail = Rail.Ok();
                    trigger.Run {{assignment}} () => rail = Rail.Fail(new Failure());
                    return rail;
                }
            }
            """;

        AssertCapturedFailureIsConservativelyRepresented(source);
    }

    [Fact]
    public void BuiltInLocalUpdates_DoNotInvalidateAnUninvokedCallback()
    {
        var source = """
            using System;
            using FlowOnRails;
            public sealed record Failure : Error;
            public static class Api
            {
                public static Rail Read()
                {
                    var rail = Rail.Ok();
                    Action callback = () => rail = Rail.Fail(new Failure());
                    var count = 0;
                    count += 1;
                    count++;
                    return rail;
                }
            }
            """;
        var local = ApiCompilation(source);
        var exported = ApiCompilation("class Consumer { }", EmitProducer(source, true, out _));

        foreach (var compilation in new[] { local, exported })
        {
            var summary = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Api", "Read"));

            Assert.True(summary.MaySucceed);
            Assert.False(summary.HasUnknownErrors);
            Assert.Empty(summary.ErrorCases);
            Assert.DoesNotContain(summary.LimitationDetails,
                limitation => limitation.Code == ErrorFlowLimitationCode.CallbackEffectsUntracked);
        }
    }

    private static void AssertCapturedFailureIsConservativelyRepresented(string source)
    {
        var local = ApiCompilation(source);
        var exported = ApiCompilation("class Consumer { }", EmitProducer(source, true, out _));

        using var stream = new MemoryStream();
        var emission = local.Emit(stream);
        Assert.True(emission.Success, string.Join(Environment.NewLine, emission.Diagnostics));
        stream.Position = 0;
        var loadContext = new AssemblyLoadContext("ImplicitEffects", isCollectible: true);

        try
        {
            var assembly = loadContext.LoadFromStream(stream);
            var result = (Rail)assembly.GetType("Api")!.GetMethod("Read")!.Invoke(null, null)!;
            result.TryUnwrap(out var error);
            Assert.Equal("Failure", error!.GetType().Name);

            foreach (var compilation in new[] { local, exported })
            {
                var summary = new ErrorFlowAnalysis(compilation).AnalyzeMethod(ApiMethod(compilation, "Api", "Read"));

                Assert.True(summary.MayProduceResult);
                Assert.True(summary.HasUnknownErrors
                    || summary.KnownErrorTypes.Any(type => type.Name == error.GetType().Name));
                Assert.Contains(summary.LimitationDetails,
                    limitation => limitation.Code == ErrorFlowLimitationCode.CallbackEffectsUntracked);
            }
        }
        finally
        {
            loadContext.Unload();
        }
    }

    [Theory]
    [InlineData("Rail.OkAsync()", "Task.FromResult(Rail.Ok())", "Rail", "", true)]
    [InlineData("Rail.OkAsync(1)", "Task.FromResult(Rail.Ok(1))", "RailFor<int>", "", true)]
    [InlineData("Rail.OkAsync(new Failure())", "Task.FromResult(Rail.Ok(new Failure()))", "RailFor<Failure>", "", true)]
    [InlineData("Rail.FailAsync(new Failure())", "Task.FromResult(Rail.Fail(new Failure()))", "Rail", "Failure", false)]
    [InlineData("Rail.FailAsync<int>(new Failure())", "Task.FromResult(Rail.Fail<int>(new Failure()))", "RailFor<int>", "Failure", false)]
    [InlineData("Rail.OkAsync<string>(null!)", "Task.FromResult(Rail.Ok<string>(null!))", "RailFor<string>", "", false)]
    [InlineData("Rail.FailAsync(null!)", "Task.FromResult(Rail.Fail(null!))", "Rail", "", false)]
    public void AsyncFactories_MatchTaskWrappedSynchronousFactoriesInSourceAndMetadata(
        string asynchronous, string wrapped, string railType, string expectedErrors, bool maySucceed)
    {
        var source = $$"""
            using System.Threading.Tasks;
            using FlowOnRails;
            public sealed record Failure : Error;
            public static class Api
            {
                public static Task<{{railType}}> Direct() => {{asynchronous}};
                public static Task<{{railType}}> Wrapped() => {{wrapped}};
            }
            """;
        var local = ApiCompilation(source);
        var exported = ApiCompilation("class Consumer { }", EmitProducer(source, true, out _));

        foreach (var compilation in new[] { local, exported })
        {
            var analysis = new ErrorFlowAnalysis(compilation);
            var direct = analysis.AnalyzeMethod(ApiMethod(compilation, "Api", "Direct"));
            var equivalent = analysis.AnalyzeMethod(ApiMethod(compilation, "Api", "Wrapped"));

            Assert.Equal(equivalent.HasUnknownErrors, direct.HasUnknownErrors);
            Assert.False(direct.HasUnknownErrors);
            Assert.Equal(expectedErrors, string.Join(", ", direct.KnownErrorTypes.Select(type => type.Name).Order()));
            Assert.Equal(equivalent.KnownErrorTypes.Select(type => type.Name), direct.KnownErrorTypes.Select(type => type.Name));
            Assert.Equal(equivalent.MaySucceed, direct.MaySucceed);
            Assert.Equal(maySucceed, direct.MaySucceed);
            Assert.Equal(equivalent.MayProduceResult, direct.MayProduceResult);
            Assert.Equal(equivalent.MayBeInvalid, direct.MayBeInvalid);
        }
    }
}
