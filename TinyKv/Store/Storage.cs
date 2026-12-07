namespace TinyKv;

// What each node keeps on disk. A crash wipes a node's memory but not its disk.

public sealed class PrimaryDisk
{
    /// <summary>Committed writes. Every one of them is also on the Backup's disk.</summary>
    public Dictionary<string, string> Data { get; } = new();

    /// <summary>Sequence number of the last committed write.</summary>
    public int LastSeq { get; set; }

    /// <summary>A write waiting for the Backup's ack. Not committed, so never shown to readers.</summary>
    public StagedWrite? Staged { get; set; }

    /// <summary>Session number, bumped on every boot.</summary>
    public int Epoch { get; set; }
}

public sealed record StagedWrite(int Seq, string Key, string Value);

public sealed class BackupDisk
{
    public Dictionary<string, string> Data { get; } = new();

    /// <summary>Sequence number of the last write stored.</summary>
    public int LastSeq { get; set; }

    /// <summary>Newest Primary session seen. Messages from older sessions are ignored.</summary>
    public int Epoch { get; set; }
}
