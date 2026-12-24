using FlowOnRails;
using FlowOnRails.Extensions.Tasks;

var success = Rail.Ok(42);

if (!success.TryUnwrap(out var value, out _) || value != 42)
    throw new InvalidOperationException("The packaged rail did not preserve its value.");

var expected = new Missing();
var failure = Rail.Fail<int>(expected);

if (failure.TryUnwrap(out _, out var error) || !ReferenceEquals(expected, error))
    throw new InvalidOperationException("The packaged rail did not preserve its error.");

string? nullable = success.Match(_ => (string?)null, _ => null);
nullable = await Task.FromResult(success).MatchAsync(_ => (string?)null, _ => null);
nullable = await FlowOnRails.Extensions.Tasks.TaskOfTExtensions.MatchAsync<int, string?>(
    Task.FromResult(success), _ => null, _ => null);
nullable = await ValueTask.FromResult(success).MatchAsync(_ => (string?)null, _ => null);

if (nullable is not null)
    throw new InvalidOperationException("A nullable Match result was changed.");

var defaults = new Dictionary<RailFor<int>, string> { [default] = "default" };
if (defaults[default] != "default" || default(RailFor<int>) == success)
    throw new InvalidOperationException("Default equality or hashing rejected a collection key.");

Console.WriteLine("Core package: success, failure, nullable Match and default equality passed.");

public sealed record Missing : Error;
