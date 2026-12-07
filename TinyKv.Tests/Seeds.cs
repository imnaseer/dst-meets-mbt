using System.Reflection;
using Xunit.Sdk;

namespace TinyKv.Tests;

/// <summary>
/// Runs a test once per seed, 1 to <paramref name="count"/>. Each seed is its own test case,
/// so a failure is reported as e.g. "B_FailedWrite(seed: 37)" and can be rerun on its own.
/// </summary>
public sealed class SeedsAttribute(int count) : DataAttribute
{
    public override IEnumerable<object[]> GetData(MethodInfo testMethod) =>
        Enumerable.Range(1, count).Select(seed => new object[] { seed });
}
