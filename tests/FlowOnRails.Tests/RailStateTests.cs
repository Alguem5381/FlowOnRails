namespace FlowOnRails.Tests;

public class RailStateTests
{
    private sealed record DomainError(string Message) : Error;
    private sealed record OtherError(string Message) : Error;

    [Fact]
    public void DefaultRails_RejectObservationAndCompositionBeforeInvokingCallbacks()
    {
        var plain = default(Rail);
        var valued = default(RailFor<int>);
        var calls = 0;
        Assert.Throws<InvalidOperationException>(() => plain.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => plain.IsFailure);
        Assert.Throws<InvalidOperationException>(() => valued.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => valued.IsFailure);
        Assert.Throws<InvalidOperationException>(() => plain.TryUnwrap(out _));
        Assert.Throws<InvalidOperationException>(() => valued.TryUnwrap(out _, out _));
        Assert.Throws<InvalidOperationException>(() => plain.Map(() => ++calls));
        Assert.Throws<InvalidOperationException>(() => valued.Recover(_ => ++calls));
        Assert.Throws<InvalidOperationException>(() => plain.RecoverWith(_ => { calls++; return Rail.Ok(); }));
        Assert.Throws<InvalidOperationException>(() => { Rail ignored = valued; });
        Assert.Throws<InvalidOperationException>(() => plain.Match(() => ++calls, _ => ++calls));
        Assert.Throws<InvalidOperationException>(() => valued.Match(_ => ++calls, _ => ++calls));
        Assert.Equal(0, calls);
    }

    [Fact]
    public void FactoriesAndConversions_RejectNullValuesAndErrors()
    {
        Assert.Throws<ArgumentNullException>(() => Rail.Ok<string>(null!));
        Assert.Throws<ArgumentNullException>(() => Rail.Fail(null!));
        Assert.Throws<ArgumentNullException>(() => Rail.Fail<int>(null!));
        Assert.Throws<ArgumentNullException>(() => { RailFor<string> ignored = (string)null!; });
        Assert.Throws<ArgumentNullException>(() => { RailFor<int> ignored = (Error)null!; });
        Assert.Throws<ArgumentNullException>(() => { Rail ignored = (Error)null!; });
    }

    [Fact]
    public void BindAndRecovery_RejectUninitializedCallbackResults()
    {
        var error = new DomainError("failed");
        Assert.Throws<InvalidOperationException>(() => Rail.Ok().Bind(() => default(Rail)));
        Assert.Throws<InvalidOperationException>(() => Rail.Ok().Bind(() => default(RailFor<int>)));
        Assert.Throws<InvalidOperationException>(() => Rail.Ok(1).Bind(_ => default(Rail)));
        Assert.Throws<InvalidOperationException>(() => Rail.Ok(1).Bind(_ => default(RailFor<int>)));
        Assert.Throws<InvalidOperationException>(() => Rail.Fail(error).RecoverWith(_ => default));
        Assert.Throws<InvalidOperationException>(() => Rail.Fail<int>(error).RecoverWith(_ => default));
    }

    [Fact]
    public void EqualityAndHashing_UseValuesAndConcreteErrorTypes()
    {
        var error = new DomainError("same");
        var equal = new DomainError("same");
        var differentType = new OtherError("same");
        Assert.Equal(Rail.Fail(error), Rail.Fail(equal));
        Assert.Equal(Rail.Fail(error).GetHashCode(), Rail.Fail(equal).GetHashCode());
        Assert.Equal(Rail.Fail<int>(error), Rail.Fail<int>(equal));
        Assert.Equal(Rail.Fail<int>(error).GetHashCode(), Rail.Fail<int>(equal).GetHashCode());
        Assert.NotEqual(Rail.Fail(error), Rail.Fail(differentType));
        Assert.NotEqual(Rail.Fail<int>(error), Rail.Fail<int>(differentType));
        Assert.Equal(Rail.Ok(42), Rail.Ok(42));
        Assert.Equal(Rail.Ok(42).GetHashCode(), Rail.Ok(42).GetHashCode());
        Assert.NotEqual(Rail.Ok(42), Rail.Ok(7));
        Assert.NotEqual(Rail.Ok(), Rail.Fail(error));
    }

    [Fact]
    public void DefaultEquality_IsTotalAndWorksAsACollectionKey()
    {
        var error = new DomainError("failed");
        var plain = default(Rail);
        var valued = default(RailFor<int>);

        Assert.True(plain == default(Rail));
        Assert.False(plain != default(Rail));
        Assert.True(valued == default(RailFor<int>));
        Assert.False(valued != default(RailFor<int>));
        Assert.True(plain.Equals((object)default(Rail)));
        Assert.True(valued.Equals((object)default(RailFor<int>)));
        Assert.False(valued.Equals((object)default(RailFor<string>)));
        Assert.False(plain.Equals((object)valued));
        Assert.False(plain.Equals((object?)null));
        Assert.False(valued.Equals((object?)null));

        foreach (var valid in new[] { Rail.Ok(), Rail.Fail(error) })
        {
            Assert.False(plain == valid);
            Assert.False(valid == plain);
            Assert.True(plain != valid);
            Assert.True(valid != plain);
        }

        foreach (var valid in new[] { Rail.Ok(0), Rail.Fail<int>(error) })
        {
            Assert.False(valued == valid);
            Assert.False(valid == valued);
            Assert.True(valued != valid);
            Assert.True(valid != valued);
        }

        var plainKeys = new Dictionary<Rail, string> { [plain] = "uninitialized" };
        var valuedKeys = new Dictionary<RailFor<int>, string> { [valued] = "uninitialized" };
        Assert.Equal("uninitialized", plainKeys[default]);
        Assert.Equal("uninitialized", valuedKeys[default]);
        Assert.Equal(default(Rail).GetHashCode(), plain.GetHashCode());
        Assert.Equal(default(RailFor<int>).GetHashCode(), valued.GetHashCode());
    }
}
