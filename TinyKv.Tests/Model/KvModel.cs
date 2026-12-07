using Microsoft.Accordant;

namespace TinyKv.Tests;

/// <summary>The store as a client sees it: just a dictionary.</summary>
[State]
public partial class KvState
{
    public Dictionary<string, string> Data { get; set; } = new();
}

/// <summary>
/// The store's rules, written once (brief, section 6). No nodes, messages, epochs or crashes:
/// only what each operation may answer, and how it changes the dictionary.
///
/// Where more than one answer is allowed, Expect.OneOf lists them all, and Accordant keeps track of
/// every dictionary the store could be in.
/// </summary>
public static class KvModel
{
    public static Spec<KvState> Create()
    {
        var spec = new Spec<KvState>();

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

        spec.Operation<Get, Result>("Get", (get, state) =>
        {
            Result stored = state.Data.TryGetValue(get.Key, out var value) ? new Found(value) : new NotFound();

            return Expect.OneOf(

                // It worked: exactly what's stored.
                Expect.That<Result>(r => r == stored, $"{stored}")
                      .SameState(),

                // It failed. A read changes nothing either way.
                Expect.That<Result>(r => r is Error, "Error")
                      .SameState());
        });

        return spec;
    }
}
