# Asynchronous operation matrix

Sources may be `Task<Rail>`, `Task<RailFor<T>>`, `ValueTask<Rail>` or
`ValueTask<RailFor<T>>`. In the table, `F<X>` means the source's own asynchronous
family: `Task<X>` for Task sources and `ValueTask<X>` for ValueTask sources.
`F` without a type argument means `Task` or `ValueTask`. A typed source supplies
its value to success callbacks; an untyped source supplies no argument. Failure
callbacks receive the original `Error`.

| Operation | Available sources | Callback result | Returned result |
| --- | --- | --- | --- |
| `MatchAsync` | All four | Synchronous `R`, including nullable `R` | `F<R>` |
| `MapAsync` | All four | Non-null `R` or `F<R>` | `F<RailFor<R>>` |
| `BindAsync` | All four | `F<Rail>` or `F<RailFor<R>>` | Corresponding `F<Rail>` or `F<RailFor<R>>` |
| `CheckAsync` | All four | `Rail`, `RailFor<R>`, `F<Rail>` or `F<RailFor<R>>` | Original source shape and value inside `F` |
| `EnsureAsync` | All four | Synchronous bool predicate; preconstructed `Error` or synchronous error factory | Original source shape inside `F` |
| `TapAsync` | All four | Synchronous action or `F` | Original source shape inside `F` |
| `TapIfAsync` | All four | Synchronous bool/predicate and action returning `F` | Original source shape inside `F` |
| `TapErrorAsync` | All four | Synchronous action or `F` | Original source shape inside `F` |
| `MapErrorAsync` | All four | `Error` or `F<Error>` | Original source shape inside `F` |
| `RecoverAsync` | Typed sources only | `F<T>` | `F<RailFor<T>>` |
| `RecoverWithAsync` | All four | Original rail shape inside `F` | Original source shape inside `F` |
| `BindValueTaskAsync` | `Task<RailFor<T>>` only | `ValueTask<Rail>` or `ValueTask<RailFor<R>>` | Corresponding Task result |

`MatchAsync` does not await its callback result. Passing a Task-returning callback
to a Task source produces a nested Task value. Await both explicitly or await
the source first and select the asynchronous branch yourself. There is no
separate overload that awaits the selected Match callback.

`EnsureAsync` has no asynchronous predicate overload. `TapIfAsync` has no
synchronous-action overload; use `TapAsync` with your own synchronous condition
when appropriate. `BindAsync`, `RecoverAsync` and `RecoverWithAsync` require
awaitable callback results; use `CheckAsync` for a synchronous fallible check that
preserves the source's value.

The distinct `BindValueTaskAsync` name avoids ambiguous `BindAsync(async ...)`
calls. Other cross-family callbacks require an explicit conversion. `Rail.OkAsync`
and `Rail.FailAsync` return completed Tasks; there are no ValueTask factories.
Use `ValueTask.FromResult` to construct a ValueTask source.

Sources and applicable asynchronous callbacks are consumed once. Callback
exceptions and cancellation propagate. See [operation semantics](operation-semantics.md)
for skipped callbacks, null arguments, uninitialized rails and sequence behavior.
