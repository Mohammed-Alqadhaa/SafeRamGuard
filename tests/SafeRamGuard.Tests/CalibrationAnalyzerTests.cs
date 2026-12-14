using Microsoft.VisualStudio.TestTools.UnitTesting;
using SafeRamGuard.Core.Calibration;
using SafeRamGuard.Core.Memory;

namespace SafeRamGuard.Tests;

[TestClass]
public sealed class CalibrationAnalyzerTests
{
    private const ulong GiB = 1024UL * 1024UL * 1024UL;

    [TestMethod]
    public void Typical32GbWorkload_ProducesBoundedRecommendation()
    {
        var samples = Series(minutes: 60, physicalBase: 58, physicalSwing: 10, commitBase: 45, commitSwing: 8);
        var result = CalibrationAnalyzer.Analyze(samples);

        Assert.IsGreaterThanOrEqualTo(60, result.RecommendedAutoRemediationTriggerPercent);
        Assert.IsLessThanOrEqualTo(88, result.RecommendedAutoRemediationTriggerPercent);
        Assert.IsGreaterThan(result.RecommendedAutoRemediationTriggerPercent, result.RecommendedCriticalPhysicalPercent);
        Assert.IsGreaterThanOrEqualTo(80, result.ConfidencePercent);
    }

    [TestMethod]
    public void HighCommitPressure_MovesTriggerEarlier()
    {
        var normal = CalibrationAnalyzer.Analyze(Series(60, 65, 5, 50, 5));
        var pressured = CalibrationAnalyzer.Analyze(Series(60, 65, 5, 84, 5));
        Assert.IsLessThan(normal.RecommendedAutoRemediationTriggerPercent, pressured.RecommendedAutoRemediationTriggerPercent);
    }

    [TestMethod]
    public void SustainedPagingPressure_MovesTriggerBeforeObservedPagingRegion()
    {
        var withoutPaging = CalibrationAnalyzer.Analyze(Series(60, 65, 8, 60, 6, paging: false));
        var withPaging = CalibrationAnalyzer.Analyze(Series(60, 65, 8, 60, 6, paging: true));

        Assert.IsLessThanOrEqualTo(withoutPaging.RecommendedAutoRemediationTriggerPercent, withPaging.RecommendedAutoRemediationTriggerPercent);
        Assert.IsTrue(withPaging.Reasons.Any(x => x.Contains("Sustained disk-backed paging", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void ShortRun_HasLowConfidence()
    {
        var result = CalibrationAnalyzer.Analyze(Series(5, 60, 5, 50, 5));
        Assert.IsLessThan(40, result.ConfidencePercent);
    }

    [TestMethod]
    public void VolatileWorkload_UsesLongerCooldown()
    {
        var result = CalibrationAnalyzer.Analyze(Series(60, 55, 25, 50, 5));
        Assert.AreEqual(90, result.RecommendedCooldownSeconds);
    }

    private static IReadOnlyList<MemorySnapshot> Series(
        int minutes,
        double physicalBase,
        double physicalSwing,
        double commitBase,
        double commitSwing,
        bool paging = false)
    {
        var start = new DateTimeOffset(2026, 8, 26, 0, 0, 0, TimeSpan.Zero);
        var result = new List<MemorySnapshot>();
        ulong total = 32 * GiB;

        // One sample every six seconds gives about 600 samples per hour.
        for (int index = 0; index <= minutes * 10; index++)
        {
            double phase = index * 0.13;
            double physical = Math.Clamp(physicalBase + Math.Sin(phase) * physicalSwing, 5, 99);
            double commit = Math.Clamp(commitBase + Math.Sin(phase * 0.7) * commitSwing, 5, 99);
            ulong used = (ulong)(total * physical / 100d);

            // Simulate sustained disk-backed paging only in elevated-memory samples. The counters
            // are intentionally zero elsewhere so the analyzer must correlate pressure with memory.
            bool pressureSample = paging && physical >= 70;
            double pagesInput = pressureSample ? 512 : 0;
            double pageReads = pressureSample ? 24 : 0;
            double pageFaults = pressureSample ? 1500 : 200;

            result.Add(new MemorySnapshot(
                start.AddSeconds(index * 6), total, total - used, used, physical,
                (ulong)(50 * GiB * commit / 100d), 50 * GiB, (ulong)(50 * GiB * commit / 100d), commit,
                2 * GiB, 2 * GiB, 1 * GiB, 700 * 1024UL * 1024UL, 250, 5000, 150000,
                pagesInput, pageReads, pageFaults, paging));
        }
        return result;
    }
}
