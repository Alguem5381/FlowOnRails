# Changelog

## [Unreleased]

## [FlowOnRails 0.5.0 / FlowOnRails.Analysis 0.5.0 / FlowOnRails.AspNetCore 0.3.0] - 2026-12-23

### Changed

- Compact error-flow messages while preserving analysis cautions, and make the switch action explicit about generated bodies that need implementation.
- Skip summary partitions for unused by-value parameters when no nested functions can capture them; retain semantic invalidation across compilation changes.
- Clarify VS Code diagnostic presentation, full-solution HTTP analysis, local analyzer references and the single-catalog registration contract.

- Share warnings-as-errors configuration, align editor preferences and validate release branches in CI; record diagnostic history against existing release tags.
- Document the abstract flow domain and binary summary schemas, and distinguish current usage guides from historical release notes.

- `Match` and `MatchAsync` allow nullable callback results across typed and untyped rails; operations constructing successful rails retain non-null payload constraints.
- Equality and hashing accept uninitialized rails: defaults equal only defaults of the same constructed type and differ from valid rails. Observation, conversion and composition still reject defaults.
- Make the base package the sole owner of the Analysis compiler asset; the ASP.NET package uses that transitive engine instead of embedding another copy. Package verification supports an unchanged HTTP package with an alternate base artifact.
- Record public API baselines and an asynchronous operation matrix, and clarify skipped/null callbacks and discovery without a translation.
- Separate HTTP visibility resolution from syntax reading using immutable scope snapshots, compare coverage with runtime decisions, and replace enum-based precedence with explicit rule selection.
- Use an explicit internal operator catalog, named analysis limits and one shared query per body for switch diagnostics; propagate HTTP inspection cancellation and detect cyclic route aliases.

- Delay semantic binding in the error-flow summary generator until analysis is enabled; keep summary attributes available in reference assemblies and IDE project references.
- Compare HTTP generator diagnostics structurally and resolve their source locations against the current compilation, avoiding retained diagnostic objects in incremental models.

### Fixed

- Invalidate tracked callback state for implicit user code in compound operators, increments, setters and event accessors instead of omitting possible failures.
- Preserve captured assignment destinations across conditional expressions, including writes to `out` parameters and mutations while evaluating the right-hand side.
- Model `OkAsync` and `FailAsync` consistently with their synchronous factories.
- Propagate metadata-query cancellation through indexing and recursive decoding without caching incomplete indexes.
- Locate invalid HTTP status diagnostics on the attribute argument, including named constants.
- Correct the type-parameter naming rule and the documented HTTP behavior of uninitialized rails.

- Preserve declared non-null payload constraints in ValueTask extension metadata across SDK 10 and SDK 11, including direct static calls.

- Run HTTP integration requests through an in-memory server, avoiding listening ports and proxy-dependent behavior; keep packaged Kestrel smoke requests independent of proxies.
- Make callback-result initialization checks explicit and encapsulate per-invocation explanation scopes without changing the Rail contract.

- Analyze method bodies independently of optional parameter initializers, preserving declaration and call summaries and reporting calls from every operation block.
- Keep HTTP endpoint checks running when an external handler or helper exposes source from another compilation; unavailable external endpoint bodies retain `FORHTTP010`.
- Reject inconsistent parameter-output arrays across metadata summary alternatives, including unselected alternatives, with an open `MetadataInvalid` result.
- Follow Rail query expressions lowered to `Select` and `SelectMany`, preserving failure propagation and applicable callback paths.
- Preserve whole-error pattern designations in supported composite and recursive patterns, and filter exact error types through interface patterns without closing open families.
- Resolve switch editor actions within their own local-function or lambda body, and avoid unsupported-operator notices for ordinary Rail object members.
- Join flow observations sharing a source span instead of failing while collecting call diagnostics.
- Resolve HTTP handlers and configuration arguments by their bound parameters, including reordered named arguments; recognize conversions returned from switch arms without treating conditions or guards as returns.
- Preserve endpoint visibility through native ASP.NET Core `RequireCors` and `RequireRateLimiting` conventions.
- Preserve nullable `MatchAsync` results in static calls as well as extension calls, and keep awaitables returned as generic callback values distinct from callbacks that the wrapper awaits.

### Migration

- Default rails can be compared and hashed, but observation and composition still throw. Update code that expected equality itself to throw.
- `Match` results may be nullable; consumers should handle null results when their callbacks can return null. Value-producing operations still reject null payloads.
- Update FlowOnRails.AspNetCore to 0.3.0 together with FlowOnRails 0.5.0. This combination installs the compiler Analysis engine only once; older satellite packages have their own embedded engine.
- Direct static calls to corrected ValueTask methods can now report nullability warnings that match their existing runtime checks.

## [FlowOnRails 0.4.0 / FlowOnRails.Analysis 0.4.0 / FlowOnRails.AspNetCore 0.2.0] - 2026-11-16

### Added

- Query error flow at several expressions within one executable body, including local and anonymous functions, using the public Analysis API.
- Check HTTP mapping coverage at conversion inputs after local assignments, recovery and supported argument forwarding, with independent endpoint visibility.
- Bundle the Analysis API with the ASP.NET analyzer and verify local and cross-assembly handlers through isolated package consumers.

### Fixed

- Stop evaluating receivers, arguments and callbacks after a path loses normal continuation.

## [0.3.0] - 2026-11-13

- Includes opt-in error-flow analysis in the base package. Set
  `FlowOnRailsEnableFlowAnalysis=true` to enable diagnostics and summary export.
- Adds `ResultsWith` contracts and cross-assembly error-flow summaries.
- Validates package consumers on .NET 10 and .NET 11, including C# 15 scenarios.

## [0.2.0] - 2026-11-02

### Added

- Synchronous `Check` operations on `Rail` and `RailFor<T>`. Checked operations may return a rail with or without a value. A successful check preserves the source value; a failed check propagates its original error.
- Public API tests for state transitions, callback execution, LINQ, composition laws, asynchronous waiting, exceptions, cancellation and single-use ValueTask sources.
- Release-based NuGet publishing with tests and release-tag validation before authentication and upload.

### Fixed

- ValueTask extension chains preserve their asynchronous family and await applicable callbacks.
- Task-backed `BindAsync` accepts ordinary async lambdas without ambiguous overload resolution.
- Factories reject null values and errors. Uninitialized rails are rejected when observed or used, including callback results from `Bind`, `Check` and `RecoverWith`.
- README examples and documentation now match the public API. The `GetUser` example is compiled and checked against the documented snippet.

### Breaking changes and migration

- Construct typed rails through `Rail.Ok(value)` and `Rail.Fail<T>(error)`. `RailFor<T>.Ok` and `RailFor<T>.Fail` are no longer public.
- `IRail` and its explicit `TryGetError` member were removed. Use the concrete rail's `IsFailure`, `TryUnwrap` or `Match`.
- Fallbacks returning a rail now use `RecoverWith` / `RecoverWithAsync`. `Recover` / `RecoverAsync` produce a replacement value on typed rails.
- ValueTask extensions return `ValueTask` rather than `Task`. Await them normally, or use `AsTask()` where required.
- The Task-backed binding overloads accepting ValueTask callbacks are named `BindValueTaskAsync`.
- `default(Rail)` and `default(RailFor<T>)` are invalid; explicitly construct a successful or failed rail.

The package targets .NET 10. Semantic success records remain deferred and are not included in this release.

[0.2.0]: https://github.com/Alguem5381/FlowOnRails/releases/tag/v0.2.0
