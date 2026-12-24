using FlowOnRails.Extensions.Tasks;

namespace FlowOnRails.PublicApi.Tests;

public class MatchContractTests
{
    private sealed record Failure : Error;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Match_AllSourceFamiliesAllowNullableResultsAndInvokeOnlyTheSelectedCallback(bool success)
    {
        var plain = success ? Rail.Ok() : Rail.Fail(new Failure());
        var valued = success ? Rail.Ok(1) : Rail.Fail<int>(new Failure());
        var successCalls = 0;
        var failureCalls = 0;

        string? OnSuccess()
        {
            successCalls++;
            Assert.True(success);
            return null;
        }

        string? OnFailure(Error error)
        {
            failureCalls++;
            Assert.False(success);
            Assert.IsType<Failure>(error);
            return null;
        }

        string? OnValue(int value)
        {
            Assert.Equal(1, value);
            return OnSuccess();
        }

        Assert.Null(plain.Match(OnSuccess, OnFailure));
        Assert.Null(valued.Match(OnValue, OnFailure));
        Assert.Null(await Task.FromResult(plain).MatchAsync(OnSuccess, OnFailure));
        Assert.Null(await Task.FromResult(valued).MatchAsync(OnValue, OnFailure));
        Assert.Null(await ValueTask.FromResult(plain).MatchAsync(OnSuccess, OnFailure));
        Assert.Null(await ValueTask.FromResult(valued).MatchAsync(OnValue, OnFailure));
        Assert.Equal(success ? 6 : 0, successCalls);
        Assert.Equal(success ? 0 : 6, failureCalls);

        Assert.Null(plain.Match<int?>(() => null, _ => null));
        Assert.Null(valued.Match<int?>(_ => null, _ => null));
        Assert.Null(await Task.FromResult(plain).MatchAsync<int?>(() => null, _ => null));
        Assert.Null(await Task.FromResult(valued).MatchAsync(_ => (int?)null, _ => null));
        Assert.Null(await ValueTask.FromResult(plain).MatchAsync<int?>(() => null, _ => null));
        Assert.Null(await ValueTask.FromResult(valued).MatchAsync(_ => (int?)null, _ => null));

        Assert.Null(await FlowOnRails.Extensions.Tasks.TaskExtensions.MatchAsync<string?>(Task.FromResult(plain), () => null, _ => null));
        Assert.Null(await TaskOfTExtensions.MatchAsync<int, string?>(Task.FromResult(valued), _ => null, _ => null));
        Assert.Null(await ValueTaskExtensions.MatchAsync<string?>(ValueTask.FromResult(plain), () => null, _ => null));
        Assert.Null(await ValueTaskOfTExtensions.MatchAsync<int, string?>(ValueTask.FromResult(valued), _ => null, _ => null));
    }

    [Fact]
    public async Task MatchAsync_DoesNotAwaitAnAwaitableReturnedAsTheCallbackValue()
    {
        var completion = new TaskCompletionSource<string?>();
        Task<Task<string?>> outer = Task.FromResult(Rail.Ok(1))
            .MatchAsync(_ => completion.Task, _ => throw new Exception("Unexpected failure"));

        var returned = await outer;
        Assert.Same(completion.Task, returned);
        Assert.False(returned.IsCompleted);
        completion.SetResult(null);
        Assert.Null(await returned);
    }

    [Fact]
    public async Task NullCallbacks_AreUsedOnlyOnTheActivePathAfterAwaitingTheSource()
    {
        Assert.True(Rail.Ok().Match(() => true, null!));
        Assert.True(Rail.Fail(new Failure()).Match(null!, _ => true));
        Assert.True(Rail.Fail<int>(new Failure()).Map<int>(null!).IsFailure);
        Assert.Throws<NullReferenceException>(() => Rail.Ok(1).Map<int>(null!));

        var source = new TaskCompletionSource<RailFor<int>>();
        var result = source.Task.MatchAsync((Func<int, string?>)null!, _ => null);
        Assert.False(result.IsCompleted);
        source.SetResult(Rail.Ok(1));
        await Assert.ThrowsAsync<NullReferenceException>(() => result);

        Assert.Null(await ValueTask.FromResult(Rail.Fail<int>(new Failure()))
            .MatchAsync((Func<int, string?>)null!, _ => null));
    }
}
