namespace TinyKv.Tests;

/// <summary>
/// A Primary, a Backup and a client on a simulator, ready to use in tests.
/// Put and Get send a request, then run the simulation until the reply arrives.
/// </summary>
public sealed class Cluster
{
    public Cluster(int seed)
    {
        var primaryDisk = new PrimaryDisk();
        var backupDisk = new BackupDisk();

        Sim = new Simulator(seed);
        Sim.AddNode(NodeId.Backup, net => new Backup(net, backupDisk));
        Sim.AddNode(NodeId.Primary, net => new Primary(net, primaryDisk), canCrash: true);
        Client = Sim.AddNode(NodeId.Client, net => new KvClient(net));
        Sim.Network.Connect(NodeId.Client, NodeId.Primary);

        RunUntil(() => Primary.IsReady);
    }

    public Simulator Sim { get; }
    public KvClient Client { get; }

    private Primary Primary => Sim.Node<Primary>(NodeId.Primary);

    public Result Put(string key, string value) => Wait(Client.Put(key, value));

    public Result Get(string key) => Wait(Client.Get(key));

    public Result Run(Command command) => Wait(Client.Send(command));

    public Result Wait(Task<Result> reply)
    {
        RunUntil(() => reply.IsCompleted);
        return reply.Result;
    }

    /// <summary>Crash the Primary and wait for the fresh one to finish recovering.</summary>
    public void RestartPrimary()
    {
        Sim.Crash(NodeId.Primary);
        RunUntil(() => Primary.IsReady);
    }

    private void RunUntil(Func<bool> done)
    {
        if (!Sim.RunUntil(done))
            throw new InvalidOperationException($"Seed {Sim.Seed}: ran out of steps. That's an unfinished run, not a pass or a fail.");
    }
}
