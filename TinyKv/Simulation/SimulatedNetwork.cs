namespace TinyKv;

/// <summary>A message on its way from one node to another.</summary>
public sealed record Envelope(NodeId From, NodeId To, Message Message);

/// <summary>
/// The wire between nodes. Holds the messages in flight and decides what happens to each one:
/// delivered in random order, and, on lossy links, sometimes dropped or duplicated.
///
/// Links are lossy unless declared a connection. A connection never loses single messages,
/// but breaks as a whole when a node at either end crashes.
/// </summary>
public sealed class SimulatedNetwork(SimRandom random, List<string> trace)
{
    private readonly List<Envelope> _inFlight = new();
    private readonly HashSet<(NodeId, NodeId)> _connections = new();

    public bool IsEmpty => _inFlight.Count == 0;

    public void Connect(NodeId a, NodeId b) => _connections.Add(Sorted(a, b));

    public void Send(Envelope envelope)
    {
        _inFlight.Add(envelope);
        trace.Add($"  send    {envelope.From} -> {envelope.To}: {envelope.Message}");
    }

    /// <summary>Take a random message off the wire. Returns null if it was dropped.</summary>
    public Envelope? Next(FaultProfile faults)
    {
        var envelope = _inFlight[random.Next(_inFlight.Count)];
        bool lossy = !IsConnection(envelope.From, envelope.To);

        if (lossy && random.Chance(faults.DropRate))
        {
            _inFlight.Remove(envelope);
            trace.Add($"  DROP    {envelope.Message}");
            return null;
        }

        if (lossy && random.Chance(faults.DuplicateRate))
            trace.Add($"  DUPLICATE {envelope.Message}");   // deliver it, but leave a copy in flight
        else
            _inFlight.Remove(envelope);

        return envelope;
    }

    /// <summary>Break every connection to <paramref name="node"/>, losing what's on them. Returns the nodes at the other end.</summary>
    public List<NodeId> BreakConnections(NodeId node)
    {
        _inFlight.RemoveAll(e => (e.From == node || e.To == node) && IsConnection(e.From, e.To));

        return _connections
            .Where(c => c.Item1 == node || c.Item2 == node)
            .Select(c => c.Item1 == node ? c.Item2 : c.Item1)
            .Order()
            .ToList();
    }

    private bool IsConnection(NodeId a, NodeId b) => _connections.Contains(Sorted(a, b));

    private static (NodeId, NodeId) Sorted(NodeId a, NodeId b) => a < b ? (a, b) : (b, a);
}
