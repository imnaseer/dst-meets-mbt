namespace TinyKv;

/// <summary>
/// The Primary serves clients. A write reaches both disks before the client hears Ok:
///
///   1. stage it on our disk
///   2. send it to the Backup, which stores it and acks
///   3. commit it on our disk and reply Ok
///
/// One write is in flight at a time.
/// </summary>
public sealed class Primary(INetwork network, PrimaryDisk disk) : INode
{
    private int _epoch;
    private int? _waitingClient;   // the client operation waiting on the staged write

    public bool IsReady { get; private set; }

    public void Receive(NodeId from, Message message)
    {
        switch (message)
        {
            case RecoverResponse m when !IsReady: OnRecovered(m); break;
            case Request m: OnRequest(m); break;
            case ReplicateAck m when IsReady: OnAck(m); break;
            // Anything else is left over from an earlier phase: ignore it.
        }
    }

    // --- Recovery -------------------------------------------------------------------------------
    // Every boot is a recovery. After a crash our disk may be one write off: a staged write the
    // Backup never got, or a write the Backup stored that we never committed. So we start a new
    // session (which fences the old one) and replace our disk with the Backup's copy.

    public void Start()
    {
        _epoch = ++disk.Epoch;
        network.Send(NodeId.Backup, new RecoverRequest(_epoch));
    }

    public void OnTimeout()
    {
        // The recovery request or its reply was lost: ask again.
        if (!IsReady) network.Send(NodeId.Backup, new RecoverRequest(_epoch));
    }

    private void OnRecovered(RecoverResponse m)
    {
        if (m.Epoch != _epoch) return;

        disk.Data.Clear();
        foreach (var (key, value) in m.Data) disk.Data[key] = value;
        disk.LastSeq = m.LastSeq;
        disk.Staged = null;
        IsReady = true;
    }

    // --- Requests -------------------------------------------------------------------------------

    private void OnRequest(Request m)
    {
        // Not recovered yet, or a write is unresolved: reject rather than expose an in-between state.
        if (!IsReady || disk.Staged is not null)
        {
            Reply(m.OpId, new Error());
            return;
        }

        switch (m.Command)
        {
            case Get get:
                Reply(m.OpId, disk.Data.TryGetValue(get.Key, out var value) ? new Found(value) : new NotFound());
                break;

            case Put put:
                disk.Staged = new StagedWrite(disk.LastSeq + 1, put.Key, put.Value);   // step 1
                _waitingClient = m.OpId;
                network.Send(NodeId.Backup, new Replicate(_epoch, disk.Staged.Seq, put.Key, put.Value));   // step 2
                break;
        }
    }

    // --- Acks -----------------------------------------------------------------------------------

    private void OnAck(ReplicateAck m)
    {
        // Acks from an old session, or duplicates, don't match the staged write.
        if (disk.Staged is not { } staged || m.Epoch != _epoch || m.Seq != staged.Seq) return;

        // Step 3: the Backup has it, so commit and tell the client.
        disk.Data[staged.Key] = staged.Value;
        disk.LastSeq = staged.Seq;
        disk.Staged = null;
        Reply(_waitingClient!.Value, new Ok());
    }

    private void Reply(int opId, Result result) => network.Send(NodeId.Client, new Response(opId, result));
}
