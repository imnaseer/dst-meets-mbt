namespace TinyKv;

/// <summary>
/// The client. Each call sends a request to the Primary and returns a task that completes when the
/// reply arrives, or with Error if the connection breaks or the request times out.
///
/// The tasks only make progress while the simulator runs; nothing here runs on its own.
/// </summary>
public sealed class KvClient(INetwork network) : INode
{
    private readonly SortedDictionary<int, TaskCompletionSource<Result>> _waiting = new();
    private int _nextOpId = 1;

    public Task<Result> Put(string key, string value) => Send(new Put(key, value));

    public Task<Result> Get(string key) => Send(new Get(key));

    public Task<Result> Send(Command command)
    {
        int opId = _nextOpId++;
        var reply = new TaskCompletionSource<Result>();
        _waiting.Add(opId, reply);
        network.Send(NodeId.Primary, new Request(opId, command));
        return reply.Task;
    }

    public void Receive(NodeId from, Message message)
    {
        // A reply for an operation we've already given up on is ignored.
        if (message is Response r && _waiting.Remove(r.OpId, out var reply))
            reply.SetResult(r.Result);
    }

    public void OnDisconnected(NodeId peer) => FailAll();

    public void OnTimeout() => FailAll();

    private void FailAll()
    {
        var replies = _waiting.Values.ToList();
        _waiting.Clear();
        foreach (var reply in replies) reply.SetResult(new Error());
    }
}
