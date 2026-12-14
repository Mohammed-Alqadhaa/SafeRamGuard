using Microsoft.VisualStudio.TestTools.UnitTesting;
using SafeRamGuard.Core.Memory;
using SafeRamGuard.Core.Remediation;

namespace SafeRamGuard.Tests;

[TestClass]
public sealed class RemediationEffectivenessTrackerTests
{
    private const ulong GiB = 1024UL * 1024UL * 1024UL;

    [TestMethod]
    public void EffectiveCleanup_DoesNotBackoff()
    {
        var tracker = new RemediationEffectivenessTracker();
        tracker.Record(Snapshot(80), Snapshot(72), 3 * GiB, 3);
        var result = tracker.Analyze();
        Assert.AreEqual(1, result.RecommendedBackoffMultiplier);
        Assert.IsFalse(result.LowEffectiveness);
    }

    [TestMethod]
    public void RepeatedIneffectiveCleanup_IncreasesBackoff()
    {
        var tracker = new RemediationEffectivenessTracker();
        tracker.Record(Snapshot(80), Snapshot(79.8), 50 * 1024UL * 1024UL, 1);
        tracker.Record(Snapshot(80), Snapshot(79.9), 40 * 1024UL * 1024UL, 1);
        tracker.Record(Snapshot(80), Snapshot(79.9), 30 * 1024UL * 1024UL, 1);
        var result = tracker.Analyze();
        Assert.IsTrue(result.LowEffectiveness);
        Assert.AreEqual(8, result.RecommendedBackoffMultiplier);
    }

    private static MemorySnapshot Snapshot(double physical)
    {
        ulong total = 32 * GiB;
        ulong used = (ulong)(total * physical / 100d);
        return new MemorySnapshot(DateTimeOffset.UtcNow, total, total - used, used, physical, 20 * GiB, 50 * GiB, 20 * GiB, 40, 2 * GiB, 2 * GiB, 1 * GiB, 700 * 1024UL * 1024UL, 200, 4000, 100000);
    }
}
