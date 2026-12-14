using Microsoft.VisualStudio.TestTools.UnitTesting;
using SafeRamGuard.Core.Monitoring;
using SafeRamGuard.Core.Processes;

namespace SafeRamGuard.Tests;

[TestClass]
public sealed class ProcessLeakAnalyzerTests
{
    [TestMethod]
    public void StableProcess_IsNotFlaggedAsLeak()
    {
        var result = ProcessLeakAnalyzer.Analyze(BuildSeries(60, 2.0, 0.0));
        Assert.IsTrue(result.Level is LeakSuspicionLevel.None or LeakSuspicionLevel.Low);
        Assert.IsLessThan(50, result.SuspicionScore);
    }

    [TestMethod]
    public void SustainedLargeGrowth_IsFlaggedHigh()
    {
        var result = ProcessLeakAnalyzer.Analyze(BuildSeries(120, 2.0, 2.0));
        Assert.AreEqual(LeakSuspicionLevel.High, result.Level);
        Assert.IsGreaterThanOrEqualTo(75, result.SuspicionScore);
        Assert.IsGreaterThan(0.95, result.TrendR2);
    }

    [TestMethod]
    public void ShortObservation_CannotBecomeHighConfidence()
    {
        var result = ProcessLeakAnalyzer.Analyze(BuildSeries(5, 1.0, 10.0));
        Assert.IsLessThanOrEqualTo(35, result.SuspicionScore);
        Assert.AreNotEqual(LeakSuspicionLevel.High, result.Level);
    }

    [TestMethod]
    public void FallingMemory_IsNotFlaggedAsLeak()
    {
        var result = ProcessLeakAnalyzer.Analyze(BuildSeries(60, 8.0, -2.0));
        Assert.IsLessThanOrEqualTo(15, result.SuspicionScore);
        Assert.AreEqual(LeakSuspicionLevel.None, result.Level);
    }

    private static IReadOnlyList<ProcessMemorySnapshot> BuildSeries(int minutes, double startGb, double growthGbPerHour)
    {
        var start = new DateTimeOffset(2026, 8, 26, 0, 0, 0, TimeSpan.Zero);
        var samples = new List<ProcessMemorySnapshot>();
        for (int minute = 0; minute <= minutes; minute += 5)
        {
            double hours = minute / 60d;
            double privateGb = Math.Max(0.01, startGb + growthGbPerHour * hours);
            ulong bytes = (ulong)(privateGb * 1024 * 1024 * 1024);
            samples.Add(new ProcessMemorySnapshot(start.AddMinutes(minute), 1234, "TestProcess", start.AddHours(-1), bytes, bytes, bytes, 10, 100));
        }
        return samples;
    }
}
