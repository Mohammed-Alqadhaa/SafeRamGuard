using Microsoft.VisualStudio.TestTools.UnitTesting;
using SafeRamGuard.Core.Memory;
using SafeRamGuard.Core.Processes;

namespace SafeRamGuard.Tests;

[TestClass]
public sealed class MemoryRootCauseAnalyzerTests
{
    private const ulong GiB = 1024UL * 1024UL * 1024UL;

    [TestMethod]
    public void CriticalCommit_IsDetected()
    {
        var result = MemoryRootCauseAnalyzer.Analyze(Snapshot(95, 50, 51.5, 0.9), new[] { Process("ChatGPT", 1, 15), Process("MuMuVMMHeadless", 2, 6.4), Process("RobloxPlayerBeta", 3, 3.3) });
        Assert.AreEqual(MemoryPressureSeverity.Critical, result.OverallSeverity);
        Assert.IsTrue(result.Findings.Any(x => x.Kind == MemoryFindingKind.CommitPressure));
        Assert.IsTrue(result.Findings.Any(x => x.Kind == MemoryFindingKind.DominantProcess));
    }

    [TestMethod]
    public void LargeNonPagedPool_IsFlaggedButNotCalledLeak()
    {
        var result = MemoryRootCauseAnalyzer.Analyze(Snapshot(84, 25, 50, 4.5), Array.Empty<ProcessMemorySnapshot>());
        var finding = result.Findings.Single(x => x.Kind == MemoryFindingKind.KernelPoolPressure);
        Assert.AreEqual(MemoryPressureSeverity.High, finding.Severity);
        StringAssert.Contains(finding.Details, "does not prove a driver leak");
    }

    [TestMethod]
    public void HealthySystem_RemainsHealthy()
    {
        var result = MemoryRootCauseAnalyzer.Analyze(Snapshot(45, 15, 50, 0.6), new[] { Process("Browser", 1, 2) });
        Assert.AreEqual(MemoryPressureSeverity.Healthy, result.OverallSeverity);
    }

    [TestMethod]
    public void UnattributedCommit_WithoutPressure_DoesNotRaiseSeverity()
    {
        var result = MemoryRootCauseAnalyzer.Analyze(Snapshot(50, 20, 50, 0.6), Array.Empty<ProcessMemorySnapshot>());
        Assert.AreEqual(MemoryPressureSeverity.Healthy, result.OverallSeverity);
        Assert.IsFalse(result.Findings.Any(x => x.Kind == MemoryFindingKind.UnattributedCommit));
    }

    private static MemorySnapshot Snapshot(double physicalPercent, double commitUsedGb, double commitLimitGb, double nonPagedGb)
    {
        ulong total = 32 * GiB;
        ulong used = (ulong)(total * physicalPercent / 100d);
        return new MemorySnapshot(DateTimeOffset.UtcNow, total, total - used, used, physicalPercent,
            (ulong)(commitUsedGb * GiB), (ulong)(commitLimitGb * GiB), (ulong)(commitUsedGb * GiB), commitUsedGb / commitLimitGb * 100d,
            2 * GiB, 2 * GiB, 1 * GiB, (ulong)(nonPagedGb * GiB), 200, 4000, 100000);
    }

    private static ProcessMemorySnapshot Process(string name, int pid, double privateGb)
    {
        ulong bytes = (ulong)(privateGb * GiB);
        return new ProcessMemorySnapshot(DateTimeOffset.UtcNow, pid, name, DateTimeOffset.UtcNow.AddHours(-2), bytes, bytes / 2, bytes, 10, 100);
    }
}
