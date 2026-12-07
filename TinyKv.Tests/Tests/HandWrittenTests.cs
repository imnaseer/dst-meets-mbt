using Xunit.Abstractions;

namespace TinyKv.Tests;

/// <summary>
/// Hand-written tests, the kind a developer would normally write (brief, section 4).
/// Each test spells out what the results should be. Watch how much of the store's rules
/// each one has to know, from A to D.
/// </summary>
public sealed class HandWrittenTests(ITestOutputHelper output)
{
    // A. Durability. A successful write survives a crash. One exact answer.
    [Theory, Seeds(50)]
    public void A_SuccessfulWrite_SurvivesCrash(int seed)
    {
        var kv = new Cluster(seed);

        Assert.Equal(new Ok(), kv.Put("x", "10"));

        kv.Sim.Faults = FaultProfile.Standard;   // recovery runs with faults too
        kv.RestartPrimary();
        kv.Sim.Faults = FaultProfile.None;

        Assert.Equal(new Found("10"), kv.Get("x"));
    }

    // B. Ambiguous failure. A failed write may or may not have taken effect.
    // The test has to know both outcomes, and remember which one it saw.
    [Theory, Seeds(100)]
    public void B_FailedWrite_MayOrMayNotTakeEffect(int seed)
    {
        var kv = new Cluster(seed);

        Assert.Equal(new Ok(), kv.Put("x", "10"));

        kv.Sim.Faults = FaultProfile.Standard;
        var result = kv.Put("x", "20");
        kv.Sim.Faults = FaultProfile.None;

        kv.RestartPrimary();
        var observed = kv.Get("x");

        if (result is Ok)
            Assert.Equal(new Found("20"), observed);
        else
            Assert.True(observed is Found { Value: "10" or "20" }, $"got {observed}");

        kv.RestartPrimary();
        Assert.Equal(observed, kv.Get("x"));   // whatever was seen must stick
    }

    // C. Concurrent writes. Two Puts in flight at once have no order, and a failed one may still land.
    // The test has to work out what's allowed for every combination of results.
    [Theory, Seeds(200)]
    public void C_ConcurrentWrites_EitherMayWin(int seed)
    {
        var kv = new Cluster(seed);

        kv.Sim.Faults = FaultProfile.Standard;
        var a = kv.Client.Put("x", "10");   // both in flight at once
        var b = kv.Client.Put("x", "20");
        var resultA = kv.Wait(a);
        var resultB = kv.Wait(b);
        kv.Sim.Faults = FaultProfile.None;

        kv.RestartPrimary();
        var observed = kv.Get("x");

        if (resultA is Ok || resultB is Ok)
            Assert.True(observed is Found { Value: "10" or "20" }, $"{resultA}, {resultB}, then {observed}");
        else
            Assert.True(observed is NotFound or Found { Value: "10" or "20" }, $"{resultA}, {resultB}, then {observed}");

        kv.RestartPrimary();
        Assert.Equal(observed, kv.Get("x"));
    }

    // D. Random workload. Exact expectations are no longer practical to write by hand.
    // About all that's easy to check: every value read was written to that key at some point.
    // A store serving stale values would still pass.
    [Theory, Seeds(50)]
    public void D_RandomWorkload(int seed)
    {
        string[] keys = ["a", "b", "c"];
        var kv = new Cluster(seed);
        var random = kv.Sim.ForkRandom();
        var everWritten = keys.ToDictionary(k => k, _ => new HashSet<string>());

        kv.Sim.Faults = FaultProfile.Standard;

        for (int i = 1; i <= 100; i++)
        {
            string key = random.Choose(keys.ToList());

            if (random.Chance(0.5))
            {
                string value = $"v{i}";   // unique, so a read tells us exactly which write it saw
                everWritten[key].Add(value);
                kv.Put(key, value);
            }
            else if (kv.Get(key) is Found found)
            {
                Assert.Contains(found.Value, everWritten[key]);
            }
        }
    }

    // Not a check of the store: shows that test B really meets both outcomes, and prints a trace of each.
    [Fact]
    public void B_BothOutcomesHappen()
    {
        var seeds = Enumerable.Range(1, 100).Select(seed =>
        {
            var kv = new Cluster(seed);
            kv.Put("x", "10");
            kv.Sim.Faults = FaultProfile.Standard;
            var result = kv.Put("x", "20");
            kv.Sim.Faults = FaultProfile.None;
            kv.RestartPrimary();
            return (kv, result, observed: kv.Get("x"));
        }).Where(run => run.result is Error).ToList();

        var notApplied = seeds.First(run => run.observed is Found { Value: "10" }).kv;
        var applied = seeds.First(run => run.observed is Found { Value: "20" }).kv;

        Print($"Seed {notApplied.Sim.Seed}: Put(x, 20) returned Error and did NOT take effect", notApplied);
        Print($"Seed {applied.Sim.Seed}: Put(x, 20) returned Error and DID take effect", applied);
    }

    private void Print(string title, Cluster kv)
    {
        output.WriteLine($"--- {title} ---");
        kv.Sim.Trace.ForEach(output.WriteLine);
        output.WriteLine("");
    }
}
