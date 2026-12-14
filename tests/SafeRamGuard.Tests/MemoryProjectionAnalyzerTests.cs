using SafeRamGuard.Core.Monitoring;

namespace SafeRamGuard.Tests;

[TestClass]
public sealed class MemoryProjectionAnalyzerTests
{
    [TestMethod]
    public void StableMemory_DoesNotForecastPressure()
    {
        var start = DateTimeOffset.UtcNow.AddHours(-1);
        var samples = Enumerable.Range(0, 61)
            .Select(i => new MemoryHistoryPoint(start.AddMinutes(i), 55 + (i % 2) * 0.1, 45, 700UL * 1024 * 1024))
            .ToArray();

        MemoryProjection result = MemoryProjectionAnalyzer.Analyze(samples);

        Assert.IsFalse(result.KernelPoolGrowthSuspicious);
        Assert.IsNull(result.TimeTo90PercentPhysical);
    }

    [TestMethod]
    public void SustainedRamGrowth_ProducesForecast()
    {
        var start = DateTimeOffset.UtcNow.AddHours(-2);
        var samples = Enumerable.Range(0, 25)
            .Select(i => new MemoryHistoryPoint(start.AddMinutes(i * 5), 60 + i, 50 + i * 0.2, 800UL * 1024 * 1024))
            .ToArray();

        MemoryProjection result = MemoryProjectionAnalyzer.Analyze(samples);

        Assert.IsTrue(result.HasReliableTrend);
        Assert.IsNotNull(result.TimeTo90PercentPhysical);
    }

    [TestMethod]
    public void SustainedNonPagedGrowth_IsFlaggedAsKernelSuspicion()
    {
        const ulong GiB = 1024UL * 1024UL * 1024UL;
        var start = DateTimeOffset.UtcNow.AddHours(-1);
        var samples = Enumerable.Range(0, 13)
            .Select(i => new MemoryHistoryPoint(start.AddMinutes(i * 5), 60, 50, (ulong)((0.5 + i * 0.05) * GiB)))
            .ToArray();

        MemoryProjection result = MemoryProjectionAnalyzer.Analyze(samples);

        Assert.IsTrue(result.KernelPoolGrowthSuspicious);
        Assert.IsTrue(result.NonPagedGrowthGbPerHour >= 0.25);
    }
}
