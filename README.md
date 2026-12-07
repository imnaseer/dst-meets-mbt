# Deterministic Execution, Nondeterministic Specifications

This repo illustrates two testing techniques that are often confused, and work best together:

- **Deterministic simulation testing (DST)** controls *how* a system runs. Messages, failures and
  crashes are chosen by a seeded random, so any run can be replayed exactly.
- **Model-based testing (MBT)** decides *whether* what happened was allowed. The system's rules are
  written once as a model, and every response is checked against it.

A simulator makes rare failures happen and lets you replay them. But reproducing a run doesn't tell you
whether it was correct. For that you need a judge, and the hard part is that a correct system may
have more than one acceptable answer. A write that fails with an error may or may not have taken
effect, and both are fine. The model says so, and keeps track of every state the system could be in.

> Deterministic simulation tells us what happened and lets us make it happen again.
> A behavioral specification tells us whether what happened was allowed.

## What's here

```
TinyKv/          A tiny replicated key-value store, and a deterministic simulator to run it in
TinyKv.Tests/    The same scenarios tested two ways: hand-written checks, and a model
```

**[TinyKv](TinyKv/README.md).** A key-value store with two operations, `Put` and `Get`, on two machines:
a Primary that serves clients and a Backup that keeps a second copy. A write is on both disks before
the client hears `Ok`. The simulator runs it with no threads, sockets or clocks: each step delivers,
drops or duplicates a message, or crashes the Primary, as a seeded random decides.

**[TinyKv.Tests](TinyKv.Tests/README.md).** Four scenarios, each run across many seeds, each written twice:

| | Scenario |
|---|---|
| A | A successful write survives a crash |
| B | A write fails while faults are on |
| C | Two writes overlap |
| D | 100 random operations with faults throughout |

The hand-written tests spell out what each result should be, and the further you go from A to D, the
more of the store's rules each test has to work out for itself. The model-based tests contain no
expected values: each step runs a request and asks the model, written with
[Accordant](https://microsoft.github.io/accordant/), whether it allows the response.

## Run it

Needs the .NET 10 SDK.

```
dotnet test
```

A failing case is reported with its seed, e.g. `B_FailedWrite_MayOrMayNotTakeEffect(seed: 37)`, and
replays exactly when run again.

## Where to start reading

1. `TinyKv/Store/Primary.cs`: how a write and a recovery work.
2. `TinyKv/Simulation/Simulator.cs`: how a run is driven, one step at a time.
3. `TinyKv.Tests/Model/KvModel.cs`: the store's rules, in about 20 lines.
4. `TinyKv.Tests/Tests/`: the hand-written and model-based tests, side by side.

## Scope

TinyKv is deliberately small and simplified: fixed roles, no leader election or consensus, one write
in flight at a time, and only the Primary crashes. It's built to make the argument concrete, not to be
a production design.
