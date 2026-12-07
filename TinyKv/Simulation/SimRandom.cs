namespace TinyKv;

/// <summary>
/// Seeded randomness. Each concern gets its own stream via <see cref="Fork"/>, so changing how often
/// one thing happens doesn't reshuffle every other random choice in the run.
/// </summary>
public sealed class SimRandom(int seed) : Random(seed)
{
    public bool Chance(double probability) => NextDouble() < probability;

    public T Choose<T>(List<T> items) => items[Next(items.Count)];

    public SimRandom Fork() => new(Next());
}
