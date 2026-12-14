using SafeRamGuard.Core.Monitoring;

namespace SafeRamGuard.Tests;

[TestClass]
public sealed class PersistentProcessGrowthAnalyzerTests
{
    private const ulong GiB = 1024UL * 1024UL * 1024UL;

    [TestMethod]
    public void StableProcess_IsNotFlaggedHigh()
    {
        DateTimeOffset start = DateTimeOffset.UtcNow.AddHours(-2);
        var points = Enumerable.Range(0, 25)
            .Select(i => new ProcessGroupHistoryPoint(start.AddMinutes(i * 5), "StableApp", 1, (ulong)(2.0 * GiB), (ulong)(1.5 * GiB)))
            .ToArray();

        ProcessGrowthFinding result = PersistentProcessGrowthAnalyzer.Analyze(points).Single();

        Assert.IsTrue(result.SuspicionScore < 50);
    }

    [TestMethod]
    public void SustainedLargeGrowth_IsFlaggedHigh()
    {
        DateTimeOffset start = DateTimeOffset.UtcNow.AddHours(-2);
        var points = Enumerable.Range(0, 25)
            .Select(i => new ProcessGroupHistoryPoint(start.AddMinutes(i * 5), "GrowingApp", 1, (ulong)((2.0 + i * 0.18) * GiB), (ulong)((1.5 + i * 0.15) * GiB)))
            .ToArray();

        ProcessGrowthFinding result = PersistentProcessGrowthAnalyzer.Analyze(points).Single();

        Assert.AreEqual("High", result.Level);
        Assert.IsTrue(result.SuspicionScore >= 75);
        Assert.IsTrue(result.TrendR2 >= 0.90);
    }
}
