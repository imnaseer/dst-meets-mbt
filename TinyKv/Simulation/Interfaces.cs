namespace TinyKv;

public enum NodeId { Client, Primary, Backup }

/// <summary>A node's only way to reach the outside world.</summary>
public interface INetwork
{
    void Send(NodeId to, Message message);
}

/// <summary>
/// A node only reacts. It never runs on its own: the simulator decides what happens next
/// and calls one of these.
/// </summary>
public interface INode
{
    /// <summary>The node has booted: at the start, and again after every crash.</summary>
    void Start() { }

    /// <summary>A message has arrived.</summary>
    void Receive(NodeId from, Message message);

    /// <summary>The connection to <paramref name="peer"/> broke, losing whatever was on it.</summary>
    void OnDisconnected(NodeId peer) { }

    /// <summary>
    /// The node's timer fired. There's no clock: timers fire when nothing else can happen,
    /// the one moment when waiting longer couldn't change anything.
    /// </summary>
    void OnTimeout() { }
}
