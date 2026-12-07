# TinyKv

A tiny replicated key-value store and a deterministic simulator to run it in.
Small enough to read in one sitting.

## The store

Two operations:

```
Put(key, value) -> Ok | Error
Get(key)        -> Found(value) | NotFound | Error
```

`Error` on a Put is ambiguous: the write may or may not have taken effect.

Two nodes with fixed roles: a **Primary** that serves clients, and a **Backup** that keeps a second copy.
A write is on both disks before the client hears `Ok`:

```
Client          Primary                      Backup
  | --- Put --->  |                            |
  |               | 1. stage it on disk        |
  |               | --- Replicate ---------->  | 2. store it on disk
  |               | <-------------- Ack -----  |
  |               | 3. commit it on disk       |
  | <---- Ok ---  |                            |
```

A crash wipes the Primary's memory but not its disk. On restart it starts a new session (epoch),
which makes the Backup ignore anything left over from the old one, and copies the Backup's data over
its own: after a crash its disk can be one write off, and the Backup's copy is the one that counts.

## The simulator

No threads, sockets or clocks. Messages sit in a list, and each step does one thing, chosen by a
seeded random: deliver a message, drop or duplicate it, or crash the Primary. The same seed always
gives the same run, and every step is written to a trace.

- A node only reacts: it never runs on its own. Its only way out is `INetwork.Send`.
- A crash throws the node object away and boots a fresh one with the same disk.
- Timers fire when nothing is left in flight: the one moment when waiting longer couldn't change anything.
- The client talks to the Primary over a connection (lost whole on a crash). Primary and Backup use
  lossy messages (dropped, duplicated, reordered).

The simulator knows nothing about the store.

## Files

| Folder | File | What's in it |
|---|---|---|
| `Api/` | `Contracts.cs` | `Put`, `Get`, and the results |
| | `KvClient.cs` | The client node: each call returns a task that completes when the reply arrives |
| `Store/` | `Primary.cs` | Serves clients, replicates writes, recovers after a crash |
| | `Backup.cs` | Stores writes, hands its copy back during recovery |
| | `Messages.cs` | Everything nodes send each other |
| | `Storage.cs` | What each node keeps on disk |
| `Simulation/` | `Simulator.cs` | Runs nodes step by step, injects crashes |
| | `SimulatedNetwork.cs` | Messages in flight; drops and duplicates |
| | `Interfaces.cs` | `INode`, `INetwork` |
| | `SimRandom.cs` | Seeded randomness |

Suggested reading order: `Contracts.cs`, `Primary.cs`, `Backup.cs`, then `Simulator.cs`.
