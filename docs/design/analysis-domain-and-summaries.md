# Abstract values and exported flow summaries

This document describes the current internal analysis model and binary schemas
1–3. It is a maintenance reference for the Analysis engine, rather than a public
serialization API. The implementation is in `FlowValue`, `ErrorSet`,
`GuardedSummary`, `SummaryCodec`, `SummaryTypeCodec` and `MetadataSummaries`.

## Meaning of abstract values

A value describes possible outcomes on **normal continuation**. Exceptions are
tracked through control flow; an exception is not a failed Rail. Error sets are
upper bounds, so membership does not promise that an error will occur.

The semantic precision order is inclusion of represented possibilities:
`a <= b` means every outcome represented by `a` is represented by `b`. Losing a
refinement permission also loses precision. This is a semantic order, not an
ordering of enum values or a comparison implemented by `SameAs`.

| Representation | Meaning |
| --- | --- |
| `Bottom` | No normally continuing value |
| `Other` | Value outside the supported shapes, or loss of shape information |
| `Error` | An error set, plus an independent possibility of null |
| `Rail` | A failure error set, plus independent success and invalid/default possibilities |
| `Boolean` | True, false, or both; optionally a condition usable for refinement |
| `Awaitable` | The abstract value obtained by awaiting, recursively |
| `Callable` | Known invocation targets, optionally with an unknown target |

There is no single typed `Unknown` singleton. `LibrarySymbols.Unknown(type)`
constructs a conservative value for that type. An unknown Rail allows success,
invalid/default and an open `Error` family. An unknown error allows its declared
family and null. `Other` does not mean an empty error set or a successful Rail.
An empty `Error` without null and a Rail with no errors, success or invalid state
also satisfy `IsBottom`; the dedicated `Bottom` kind is the identity handled
explicitly by `Join`.

An error case consists of a type, an exact/family flag and excluded subfamilies.
An exact case denotes that concrete runtime type. A family denotes its type and
possible descendants, minus exclusions. Sealed types are exact. Unknown generic
relationships are retained conservatively rather than treated as disjoint.
`ErrorSet.Union` deduplicates identical representations; it does not normalize
all semantically redundant families. `SameAs` checks the stored representation
for convergence, rather than proving semantic equivalence.

## Joining and refinement

`Join` merges alternative continuations. For values of one kind it unions error
sets and possibility flags, joins awaited values, and retains Boolean knowledge
only when both values agree. Different non-bottom kinds produce `Other`.
Conditions and source links survive only when both alternatives share them.
Callable targets are bounded; overflow retains an unknown-target possibility.
These bounds and representation choices should not be described as a proof that
all internal operations form a canonical, normalized lattice.

`RailSource` is permission to refine a source Rail after checking an extracted
error for null. Such null must mean source success; transformations introducing
null independently must discard the link. Assignments invalidate links depending
on the changed slot. Crossing a method frame removes conditions and source-slot
links, while preserving outcome alternatives and supported parameter dependencies.

`GuardedSummary.Intersect` narrows compatible Rail/error possibilities and Boolean
alternatives. An incompatible Boolean guard yields Bottom. Each exported guarded
partition covers its abstract input domain; partitioning stops before exceeding
the budget. Consumers join all matching alternatives. They retain the unsplit
summary when none can be selected.

## Parameter dependencies

A dependency records the original parameter ordinal and one supported projection.
It is a substitution rule with an error envelope, not arbitrary symbolic code.

| Projection | Input | Result |
| --- | --- | --- |
| `Identity` | Supported parameter shape | The argument value |
| `ErrorToFailure` | Error | Failure containing the argument's errors |
| `RailToError` | Rail | Its errors, nullable when the Rail may succeed |
| `RailErrorsToFailure` | Rail | Failure containing only its error alternatives |

After substitution, the result is intersected with the serialized envelope, so
pattern restrictions are retained. Invalid input shapes reject the summary.
Composition is implemented explicitly in `SummaryCodec.ReadValue`: extracting
an error and wrapping it as failure composes to `RailErrorsToFailure`; extracting
an error from an error-to-failure projection composes to `Identity`. These rules
apply within the supported shapes and envelope; they are not general identities
for arbitrary callbacks or nullable values. Joining different parameter origins
or different projections drops the dependency. Unsupported transformations must
also drop it rather than export an unjustified relation.

## Binary protocol

An assembly `FlowAnalysisSummaryAttribute` carries `(schemaVersion, methodId,
base64Payload)`. The method ID is the documentation declaration ID of the original
method definition. The version is outside the payload. Producers write schema 3;
consumers accept 1, 2 and 3. Duplicate IDs are conflicts, and unknown versions
remain open with an explicit limitation.

The payload uses .NET `BinaryWriter`/`BinaryReader`: integers are little-endian
Int32, byte/Boolean fields occupy one byte, and strings use UTF-8 with a 7-bit
encoded byte-length prefix. All counts below are Int32. Fields are sequential;
there is no padding or terminator.

```text
Summary(v) = Value(v), unresolved:Boolean, limitationCount,
             Limitation(v)*, [outputCount, Value(v)* when v >= 2]
Limitation(1|2) = message:String
Limitation(3)   = code:Int32, message:String
Payload(1)     = Summary(1)
Payload(2|3)   = Summary(v), variantCount,
                (Value(v) for each method parameter, Summary(v))*
```

Outputs are either omitted (`outputCount = 0`) or contain exactly one value per
parameter, including by-value parameters. All alternatives must use the same
output length, even if their guards do not match. Ref/out output shapes and return
shapes must agree with the declared signature.

```text
Value(v) = kind:Byte, maySucceed:Boolean, mayBeInvalid:Boolean, mayBeNull:Boolean,
           boolean:Int32, parameterOrdinal:Int32, [projection:Byte when v >= 2],
           errorCount, ErrorCase*, [Value(v) when kind = Awaitable]
ErrorCase = Type, isExact:Boolean, excludedCount, Type*
```

Boolean is `-1` (unknown), `0` or `1`; parameter ordinal is `-1` for no dependency.
Schema 1 has implicit Identity projection. Kind numbers are Bottom=0, Other=1,
Error=2, Rail=3, Boolean=4, Awaitable=5. Callable=6 is internal: encoding widens it
to Other, and decoding does not accept it. Projection numbers are Identity=0,
ErrorToFailure=1, RailToError=2 and RailErrorsToFailure=3. Conditions, source slots
and callable targets are not serialized.

| Type tag | Following fields |
| --- | --- |
| 0 | No representable type |
| 1 | Roslyn `SpecialType` as Int32 |
| 2 | Method type-parameter ordinal |
| 3 | Containing-type metadata name, type-parameter ordinal |
| 4 | Array rank, element Type |
| 5 | Assembly identity string, metadata name, containing-type-present Boolean, optional containing Type, type-argument count and Types |

Nested metadata names use `+` and retain generic arity. Type arguments are
substituted against the constructed consumer method and containing types.
Unavailable or inaccessible error types widen the affected set to open Error;
available cases remain. Unknown exclusion types are dropped conservatively.

## Validation and maintenance

The reader parses **every** alternative before accepting a summary, including
unselected alternatives. It rejects trailing bytes, invalid kinds/projections,
invalid counts, inconsistent outputs, incompatible shapes and truncated data.
Unknown limitation codes preserve their message as `Unclassified`; text is never
used to infer a structured reason. Invalid metadata becomes `MetadataInvalid`
through `MetadataSummaries`, rather than a closed success certificate or an
analyzer exception.

`AnalysisLimits` bounds collections at 4,096, value/type nesting at 32 and guarded
alternatives at 16. The base64 input string is limited to 1,048,576 characters.
Execution budgets are separate from payload limits and produce conservative
results with limitations when precision cannot be maintained.

When changing this model, check both the shape and the dependency envelope across
source calls, PE/reference assemblies and `CompilationReference`. Reordered named
arguments must bind by parameter ordinal. Nested functions need their own frames.
The regression suites in `BoundaryEquivalenceTests`, `RelationalSummaryTests`,
`StabilityRegressionTests`, `CrossAssemblySummaryTests` and
`InvocationAndPresentationTests` cover these boundaries and malformed metadata.
Changing numeric tags, field order or interpretation requires a schema decision,
not an incidental refactor.
