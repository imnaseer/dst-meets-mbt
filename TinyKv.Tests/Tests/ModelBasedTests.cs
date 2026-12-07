using Microsoft.Accordant;

namespace TinyKv.Tests;

/// <summary>
/// The same scenarios as <see cref="HandWrittenTests"/>, checked against <see cref="KvModel"/>.
///
/// Each step runs a request on the store and asks the model whether it allows the response.
/// The tests never say what a response should be: the model decides.
/// </summary>
public sealed class ModelBasedTests
{
    private readonly Spec<KvState> spec = KvModel.Create();
    private readonly Operation<Put, Result, KvState> put;
    private readonly Operation<Get, Result, KvState> get;

    private Cluster kv = null!;

    // Every state the store could be in, given the responses seen so far. Starts empty, like the store.
    private StateProfile state = new(new KvState());

    public ModelBasedTests()
    {
        put = spec.GetOperation<Put, Result>("Put");
        get = spec.GetOperation<Get, Result>("Get");
    }

    // A. Durability.
    [Theory, Seeds(50)]
    public void A_SuccessfulWrite_SurvivesCrash(int seed)
    {
        kv = new Cluster(seed);

        Allows(put, new Put("x", "10"));

        kv.Sim.Faults = FaultProfile.Standard;
        kv.RestartPrimary();
        kv.Sim.Faults = FaultProfile.None;

        Allows(get, new Get("x"));
    }

    // B. Ambiguous failure. No branching: after the failed Put the model holds two states,
    // the first Get rules one out, and the second Get must agree.
    [Theory, Seeds(100)]
    public void B_FailedWrite_MayOrMayNotTakeEffect(int seed)
    {
        kv = new Cluster(seed);

        Allows(put, new Put("x", "10"));

        kv.Sim.Faults = FaultProfile.Standard;
        Allows(put, new Put("x", "20"));
        kv.Sim.Faults = FaultProfile.None;

        kv.RestartPrimary();
        Allows(get, new Get("x"));

        kv.RestartPrimary();
        Allows(get, new Get("x"));
    }

    // C. Concurrent writes. No case analysis: the model looks for an order of the two Puts
    // that explains both responses.
    [Theory, Seeds(200)]
    public void C_ConcurrentWrites_EitherMayWin(int seed)
    {
        kv = new Cluster(seed);

        kv.Sim.Faults = FaultProfile.Standard;
        AllowsConcurrent(
            (put, new Put("x", "10")),
            (put, new Put("x", "20")));
        kv.Sim.Faults = FaultProfile.None;

        kv.RestartPrimary();
        Allows(get, new Get("x"));

        kv.RestartPrimary();
        Allows(get, new Get("x"));
    }

    // D. Random workload. The hand-written version could only check "this value was written at some point".
    // Here every read must match a state the store could actually be in, given everything seen so far.
    [Theory, Seeds(50)]
    public void D_RandomWorkload(int seed)
    {
        string[] keys = ["a", "b", "c"];
        kv = new Cluster(seed);
        var random = kv.Sim.ForkRandom();

        kv.Sim.Faults = FaultProfile.Standard;

        for (int i = 1; i <= 100; i++)
        {
            string key = random.Choose(keys.ToList());

            if (random.Chance(0.5)) Allows(put, new Put(key, $"v{i}"));
            else Allows(get, new Get(key));
        }
    }

    // Where the two approaches part ways: the history from the brief, section 7, with the responses
    // written out. Every value read was written at some point, so the hand-written check from D passes.
    // But once 20 has been read, 10 can't come back. The model rejects the last read.
    [Fact]
    public void StaleRead_IsRejected()
    {
        Allows(put, new Put("x", "10"), new Ok());          // state: {x=10}
        Allows(put, new Put("x", "20"), new Error());       // state: {x=10} or {x=20}
        Allows(get, new Get("x"), new Found("20"));         // state: {x=20}

        Assert.False(spec.Allows(get, new Get("x"), new Found("10"), state).IsValid);
    }

    /// <summary>Run the request on the store, and check that the model allows the response.</summary>
    private void Allows<TRequest>(Operation<TRequest, Result, KvState> operation, TRequest request) where TRequest : Command =>
        Allows(operation, request, kv.Run(request));

    /// <summary>Check that the model allows this response; if so, move on to the states that follow.</summary>
    private void Allows<TRequest>(Operation<TRequest, Result, KvState> operation, TRequest request, Result response)
    {
        var (isValid, message, next) = spec.Allows(operation, request, response, state);
        Assert.True(isValid, message);
        state = next;
    }

    /// <summary>
    /// Start all the requests at once, wait for every response, and check that the model allows them
    /// in some order.
    /// </summary>
    private void AllowsConcurrent(params (IOperation Operation, Command Request)[] calls)
    {
        var replies = calls.Select(c => kv.Client.Send(c.Request)).ToList();   // all in flight together
        var observed = calls.Select((c, i) => (c.Operation, (object)c.Request, (object)kv.Wait(replies[i]))).ToList();

        var (isValid, message, next) = spec.AllowsConcurrent(state, observed);
        Assert.True(isValid, message);
        state = next;
    }
}
