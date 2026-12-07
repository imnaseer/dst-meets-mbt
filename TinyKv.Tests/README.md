# TinyKv.Tests

Two ways of testing the same store, side by side.

```
dotnet test
```

## Layout

| Path | What's in it |
|---|---|
| `Tests/HandWrittenTests.cs` | Tests that spell out what each result should be |
| `Tests/ModelBasedTests.cs` | The same scenarios, judged by the model instead |
| `Model/KvModel.cs` | The store's rules, written once with [Accordant](https://microsoft.github.io/accordant/) |
| `Cluster.cs` | A Primary, a Backup and a client on a simulator, ready to use |
| `Seeds.cs` | `[Seeds(n)]`: run a test once per seed |

## The scenarios

Both files run the same four scenarios, each across many seeds. A seed fixes every choice the
simulator makes, so a failing case such as `B_FailedWrite_MayOrMayNotTakeEffect(seed: 37)` replays exactly.

| | Scenario | Hand-written test has to know |
|---|---|---|
| A | A successful write survives a crash | One exact answer |
| B | A write fails with faults on | Both possible outcomes, and that the one seen must stick |
| C | Two writes overlap | What's allowed for every combination of results |
| D | 100 random operations, faults throughout | Too much to write out; settles for "every value read was written at some point" |

The model-based versions contain no expected values. Each step is:

```csharp
Allows(put, new Put("x", "10"));
```

Run the request on the store, then ask the model whether it allows the response
(`spec.Allows(operation, request, response, state)` underneath). The model keeps
track of every state the store could be in (after a failed Put, there are two), and narrows them down
as responses come in.

## The model

Each operation lists every answer it may give, and what each one does to the dictionary:

```csharp
spec.Operation<Put, Result>("Put", (put, state) => Expect.OneOf(

    // It worked.
    Expect.That<Result>(r => r is Ok, "Ok")
          .ThenState<KvState>(next => next.Data[put.Key] = put.Value),

    // It failed before the write happened.
    Expect.That<Result>(r => r is Error, "Error, write not applied")
          .SameState(),

    // It failed after the write happened: the write is there, but the client wasn't told.
    Expect.That<Result>(r => r is Error, "Error, write applied")
          .ThenState<KvState>(next => next.Data[put.Key] = put.Value)));
```

Get is the same shape: exactly what's stored, or Error. After an Error on a Put, two of the outcomes
match, so the model carries both dictionaries forward until a later read rules one out.

It never mentions nodes, messages or crashes: only what a client can observe.

## Where they differ

Hand-written D accepts a store that serves a stale value after recovery, because each value it reads
was written at some point. Model-based D rejects it: once a newer value has been read, the older one
can't come back. `StaleRead_IsRejected` shows this on the history from the brief, section 7.
