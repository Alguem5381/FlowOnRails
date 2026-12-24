# FlowOnRails operation semantics

This is the contract for the current development line. Domain result variants belong to the application's value types. Semantic success records are deferred; see the [design note](design/semantic-success.md).

## States and construction

A valid rail is either successful or failed:

| State | Control flag | Stored error | Value |
|---|---|---|---|
| Successful `Rail` | `true` | `null` | None |
| Successful `RailFor<T>` | `true` | `null` | Non-null `T` |
| Failed rail | `false` | Non-null `Error` | Unused |
| Uninitialized struct | `false` | `null` | Default; invalid |

`Rail.Ok()`, `Rail.Ok(value)`, `Rail.Fail(error)` and `Rail.Fail<T>(error)` are the public factory facade. Task factories construct the same states inside completed tasks. Implicit conversions from values and errors obey the same rules. Factories reject null values and null errors.

Observing or composing `default(Rail)` or `default(RailFor<T>)` throws `InvalidOperationException`. Equality and hashing are exceptions to this validation rule, as described below. An uninitialized rail is a programming error and cannot be recovered as a domain failure. `Bind`, `Check` and `RecoverWith` also reject uninitialized callback results before returning them.

## Observation

`IsSuccess` validates initialization; `IsFailure` is its negation.

`TryUnwrap` returns `true` on success, exposing the value for typed rails and a null error. On failure it returns `false`, exposing the original non-null error and a default value where applicable. Nullability annotations associate successful extraction with non-null reference values and failed extraction with a non-null error.

`Match` invokes exactly one callback. The successful callback receives the value for typed rails; the failed callback receives the original error. The result is a plain value and may be null, including nullable reference and value types. Operations that construct successful `RailFor<T>` values still require non-null payloads.

Callbacks are required to be non-null. Rail operations do not eagerly validate
callback arguments: a skipped callback is not dereferenced, while invoking a null
callback throws `NullReferenceException`. `Match` dereferences only the selected
alternative; `Ensure` factories and `TapIf` actions are also skipped when their
preceding condition does not select them. Callers should supply valid delegates
on every path rather than use this behavior as null validation.

There is no `Outcome` hierarchy or semantic success object in this development line. No `Deconstruct` is provided: a void deconstruction cannot express the same conditional nullability guarantee as `TryUnwrap`.

## Operations

| Operation | Successful source | Failed source |
|---|---|---|
| `Map` | Invoke once and wrap the returned non-null value | Skip callback; preserve error |
| `Bind` | Invoke once and return its valid rail, including a new failure | Skip callback; preserve error |
| `Check` | Invoke once; preserve source on success, discard callback value, or return its original error on failure | Skip callback; preserve source |
| `Ensure` | Invoke predicate once; preserve source when true, fail with supplied error when false | Skip predicate; preserve source |
| `Ensure(predicate, errorFactory)` | Invoke predicate once; if false, create the error once using the current value (no argument for untyped rails) | Skip both callbacks; preserve source |
| `TapError` | Skip action; preserve source | Invoke action once with the original error; preserve source |
| `Tap` | Invoke action once; preserve source | Skip action; preserve source |
| `TapIf(bool, action)` | Invoke action once only when condition is true | Skip action; preserve source |
| `TapIf(predicate, action)` | Invoke predicate once; invoke action only when true; preserve source | Skip both; preserve source |
| `MapError` | Skip callback; preserve source | Invoke once and replace error |
| `RailFor<T>.Recover` | Skip callback; preserve source | Invoke once and wrap returned non-null value |
| `RecoverWith` | Skip callback; preserve source | Invoke once and return its valid fallback rail, which may fail |

`Bind` supports both transitions between rails with and without values. Typed-to-untyped conversion removes the value and preserves the control state and error.

`Check` accepts a callback returning either `Rail` or `RailFor<TChecked>`. Typed sources pass their value to the callback and retain that same value on success. Untyped sources pass no value and continue without one. `CheckAsync` provides the same semantics for Task and ValueTask sources. It accepts synchronous rail callbacks or asynchronous callbacks from the source family. The source and any asynchronous callback are awaited once, and the returned awaitable preserves the source family. No implicit Task-to-ValueTask callback bridge is added.

Without semantic successes, `BindKeepValue` would duplicate `Check`, and `BindKeepSuccess` would duplicate `Bind`. No separate operations with those names are provided. `MapSuccess` does not apply to this model.

The untyped rail has no value-producing `Recover`; use `RecoverWith` with a fallback returning `Rail`. There is no automatic exception handling: callback exceptions propagate. Domain errors model explicit failures.

`Ensure` error factories are lazy: they run only after a successful source fails
its predicate. Typed predicates and factories receive the same source value.
Null factory results are rejected by the failure constructor. Factory and
predicate exceptions propagate. The existing preconstructed-error overload keeps
its behavior.

`TapError` observes a failure without changing its value/error state or replacing
the error object. It does not recover failures; observer exceptions propagate.

## Asynchronous boundaries

- Task extensions return `Task`; ValueTask extensions return `ValueTask`.
- Sources are awaited before inspecting their rail. Applicable asynchronous callbacks are awaited once before returning the result.
- Null callback failures occur after the source completes and are exposed by awaiting the returned Task/ValueTask. A faulted or canceled source propagates before any callback is invoked; these wrappers do not perform synchronous callback validation at entry.
- ValueTask sources and callback results are consumed once, including sources backed by `IValueTaskSource<T>`.
- Callbacks use the same asynchronous family as their source. The existing typed Task-to-ValueTask binding bridge is named `BindValueTaskAsync` and returns `Task`, avoiding ambiguity for `BindAsync(async ...)` lambdas.
- `RecoverAsync` produces a replacement value for a typed rail. `RecoverWithAsync` returns a fallback rail for either shape.
- `EnsureAsync` awaits its source before applying the synchronous predicate and error factory. `TapErrorAsync` supports synchronous observers and same-family asynchronous observers; failure observers are awaited before returning the original rail.
- Task exceptions and cancellation propagate; they are not converted into `Error`.
- Converting families requires an explicit boundary. A mismatched awaitable can otherwise be wrapped as a mapped value or discarded by an `Action`; keep compiler warnings enabled.

`MatchAsync` awaits only its source. Its callbacks are synchronous and their
selected result may be null. If that result is itself a Task or ValueTask, it
remains a value: for example, a Task-returning callback produces
`Task<Task<TResult>>` from a Task source. Await the returned inner operation
explicitly when that is intended. See the [async operation matrix](async-operations.md)
for the available callback and return families.

## LINQ and sequences

Query `Select` derives from `Map`; query `SelectMany` derives from `Bind`. A failed step skips later callbacks and projections.

Sequence operations have a different scope: each element is an independent rail.

| Operation | Contract |
|---|---|
| Sequence `Map` / `Bind` | Deferred; transform each successful element, preserve each failure and continue enumerating later elements |
| `SelectOks` / `SelectErrors` | Deferred; project successful values or original error objects |
| `Partition` | Enumerate once and return ordered lists of values and errors |
| `Combine` | Enumerate once; return the ordered values if all succeed, or stop at the first failure and return its original error |

An empty `Combine` succeeds with an empty list. Early failure disposes the enumerator. Re-enumerating a deferred sequence repeats its callbacks. Uninitialized elements throw when encountered. Error aggregates defined by the consumer remain opaque and are not flattened.

## Equality and laws

Equality compares control state and domain errors using their record equality. Successful typed rails also compare values using `EqualityComparer<T>.Default`. Failure equality ignores the unused value. Hashes use the same components. Different concrete error record types remain unequal even with matching fields.

`default(Rail)` equals only another `default(Rail)`; a default `RailFor<T>` equals
only another default of that same constructed type. They differ from successful
and failed rails in both operand orders. `Equals`, `GetHashCode`, `==` and `!=`
accept these default states, including as dictionary keys. This does not make
them valid operation results: state observation, extraction, `Match`, conversion
and composition still reject them.

For valid rails and pure callbacks:

```text
Ok(a).Bind(f)             == f(a)
m.Bind(Ok)               == m
m.Bind(f).Bind(g)         == m.Bind(x => f(x).Bind(g))
m.Map(identity)          == m
m.Map(f).Map(g)           == m.Map(x => g(f(x)))
```

Failures absorb happy-path operations without invoking their callbacks. These laws do not imply transactionality, rollback or execution only once across multiple enumerations.

## Internal nullable analysis

`IsSuccess` and `IsFailure` use `MemberNotNullWhen` to tell the compiler that the
internal `Error` member is non-null on failure. This works even though consumers
cannot access that member. State validation still runs before returning the
boolean; attributes describe the contract rather than replacing runtime checks.

`TValue : notnull` and the successful-value constructor check retain the value
contract. A failed rail's value storage is unused. Public callers continue to use
`TryUnwrap`, whose conditional output annotations describe both success and
failure without exposing internal members.
