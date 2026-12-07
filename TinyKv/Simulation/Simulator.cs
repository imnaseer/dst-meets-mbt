namespace TinyKv;

/// <summary>How often each kind of fault happens, per step.</summary>
public sealed record FaultProfile(double DropRate, double DuplicateRate, double CrashRate)
{
    public static readonly FaultProfile None = new(0, 0, 0);
    public static readonly FaultProfile Standard = new(DropRate: 0.25, DuplicateRate: 0.20, CrashRate: 0.10);
}

/// <summary>
/// Runs nodes on a simulated network, one step at a time. Each step does one thing:
/// deliver (or drop) a message, crash a node, or, when nothing is in flight, fire the timers.
/// All choices come from a seeded random, so the same seed gives the same run.
///
/// A crash throws the node object away and boots a fresh one with the same disk.
/// The simulator knows nothing about what the nodes do.
/// </summary>
public sealed class Simulator
{
    private readonly SimRandom _random;
    private readonly SimRandom _chaos;
    private readonly SortedDictionary<NodeId, NodeSlot> _nodes = new();

    public Simulator(int seed)
    {
        Seed = seed;
        _random = new SimRandom(seed);
        Network = new SimulatedNetwork(_random.Fork(), Trace);
        _chaos = _random.Fork();
    }

    public int Seed { get; }
    public SimulatedNetwork Network { get; }
    public FaultProfile Faults { get; set; } = FaultProfile.None;
    public List<string> Trace { get; } = new();

    /// <summary>A random stream of its own, e.g. for a workload, so its choices don't depend on the faults.</summary>
    public SimRandom ForkRandom() => _random.Fork();

    /// <summary>
    /// Add a node and boot it. <paramref name="create"/> is called again after every crash,
    /// so it should hand the node its disk: that's all that survives.
    /// </summary>
    public T AddNode<T>(NodeId id, Func<INetwork, T> create, bool canCrash = false) where T : INode
    {
        _nodes[id] = new NodeSlot(net => create(net), canCrash);
        Boot(id);
        return Node<T>(id);
    }

    /// <summary>The node's current incarnation.</summary>
    public T Node<T>(NodeId id) where T : INode => (T)_nodes[id].Node;

    /// <summary>Crash the node and boot a fresh one: memory is lost, the disk is kept.</summary>
    public void Crash(NodeId id)
    {
        Trace.Add($"CRASH {id}");
        _nodes[id].Port.Close();   // the dead incarnation can't send anything

        foreach (var peer in Network.BreakConnections(id))
        {
            Trace.Add($"  {peer} lost its connection to {id}");
            _nodes[peer].Node.OnDisconnected(id);
        }

        Boot(id);
    }

    /// <summary>Run until <paramref name="done"/> holds. Returns false if the step budget ran out first.</summary>
    public bool RunUntil(Func<bool> done, int maxSteps = 1_000)
    {
        for (int step = 0; step < maxSteps && !done(); step++)
            Step();

        return done();
    }

    private void Step()
    {
        if (Network.IsEmpty)
        {
            Trace.Add("quiet: timers fire");
            foreach (var slot in _nodes.Values.ToList()) slot.Node.OnTimeout();
            return;
        }

        if (_chaos.Chance(Faults.CrashRate))
        {
            var crashable = _nodes.Where(n => n.Value.CanCrash).Select(n => n.Key).ToList();
            if (crashable.Count > 0)
            {
                Crash(_chaos.Choose(crashable));
                return;
            }
        }

        if (Network.Next(Faults) is { } envelope)
        {
            Trace.Add($"  deliver {envelope.From} -> {envelope.To}: {envelope.Message}");
            _nodes[envelope.To].Node.Receive(envelope.From, envelope.Message);
        }
    }

    private void Boot(NodeId id)
    {
        var slot = _nodes[id];
        slot.Port = new Port(Network, id);
        slot.Node = slot.Create(slot.Port);
        Trace.Add($"BOOT {id}");
        slot.Node.Start();
    }

    private sealed class NodeSlot(Func<INetwork, INode> create, bool canCrash)
    {
        public Func<INetwork, INode> Create { get; } = create;
        public bool CanCrash { get; } = canCrash;
        public INode Node { get; set; } = null!;
        public Port Port { get; set; } = null!;
    }

    /// <summary>One incarnation's handle on the network. Closed when that incarnation crashes.</summary>
    private sealed class Port(SimulatedNetwork network, NodeId owner) : INetwork
    {
        private bool _open = true;

        public void Close() => _open = false;

        public void Send(NodeId to, Message message)
        {
            if (_open) network.Send(new Envelope(owner, to, message));
        }
    }
}
