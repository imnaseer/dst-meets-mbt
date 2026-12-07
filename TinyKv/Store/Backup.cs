namespace TinyKv;

/// <summary>
/// The Backup keeps a durable copy of every write. During recovery its copy is the one that counts.
/// </summary>
public sealed class Backup(INetwork network, BackupDisk disk) : INode
{
    public void Receive(NodeId from, Message message)
    {
        switch (message)
        {
            case Replicate m: OnReplicate(m); break;
            case RecoverRequest m: OnRecoverRequest(m); break;
        }
    }

    private void OnReplicate(Replicate m)
    {
        if (m.Epoch < disk.Epoch) return;   // from an old Primary session

        // Store only new writes, so a stale duplicate can't overwrite a newer value.
        if (m.Seq > disk.LastSeq)
        {
            disk.Data[m.Key] = m.Value;
            disk.LastSeq = m.Seq;
        }

        network.Send(NodeId.Primary, new ReplicateAck(m.Epoch, m.Seq));
    }

    private void OnRecoverRequest(RecoverRequest m)
    {
        if (m.Epoch < disk.Epoch) return;

        // From now on, ignore everything from older sessions.
        disk.Epoch = m.Epoch;
        network.Send(NodeId.Primary, new RecoverResponse(m.Epoch, new Dictionary<string, string>(disk.Data), disk.LastSeq));
    }
}
