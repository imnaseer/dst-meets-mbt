namespace TinyKv;

public abstract record Message;

// Client <-> Primary. Sent over a connection, which breaks when the Primary crashes.
public sealed record Request(int OpId, Command Command) : Message;
public sealed record Response(int OpId, Result Result) : Message;

// Primary <-> Backup. Datagrams: may be dropped, duplicated or reordered.
// Epoch is the Primary's session number; the Backup ignores messages from older sessions.
public sealed record Replicate(int Epoch, int Seq, string Key, string Value) : Message;
public sealed record ReplicateAck(int Epoch, int Seq) : Message;
public sealed record RecoverRequest(int Epoch) : Message;

public sealed record RecoverResponse(int Epoch, IReadOnlyDictionary<string, string> Data, int LastSeq) : Message
{
    // Records print dictionaries as their type name; show the contents instead.
    public override string ToString() =>
        $"RecoverResponse {{ Epoch = {Epoch}, LastSeq = {LastSeq}, Data = {{{string.Join(", ", Data.OrderBy(e => e.Key).Select(e => $"{e.Key}={e.Value}"))}}} }}";
}
