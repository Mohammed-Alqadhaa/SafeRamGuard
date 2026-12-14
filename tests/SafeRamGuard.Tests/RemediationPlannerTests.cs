using Microsoft.VisualStudio.TestTools.UnitTesting;
using SafeRamGuard.Core.Memory;
using SafeRamGuard.Core.Processes;
using SafeRamGuard.Core.Remediation;

namespace SafeRamGuard.Tests;

[TestClass]
public sealed class RemediationPlannerTests
{
    private const ulong GiB = 1024UL * 1024UL * 1024UL;

    [TestMethod]
    public void BelowThreshold_DoesNothing()
    {
        var context = Context(physical: 60, commit: 50, processes: new[] { Process("Browser", 100, 2, 2) });
        var result = RemediationPlanner.Plan(context);
        Assert.AreEqual(RemediationDecisionKind.None, result.Kind);
    }

    [TestMethod]
    public void PhysicalPressure_SelectsSafeBackgroundCandidate()
    {
        var context = Context(physical: 80, commit: 60, processes: new[] { Process("Browser", 100, 2, 2) });
        var result = RemediationPlanner.Plan(context);
        Assert.AreEqual(RemediationDecisionKind.GentleTrim, result.Kind);
        Assert.IsTrue(result.ShouldExecute);
        Assert.AreEqual(1, result.Candidates.Count);
    }

    [TestMethod]
    public void ForegroundProcess_IsProtected()
    {
        var context = Context(physical: 80, commit: 60, foregroundPid: 100, processes: new[] { Process("Game", 100, 4, 4) });
        var result = RemediationPlanner.Plan(context);
        Assert.AreEqual(RemediationDecisionKind.DiagnoseOnly, result.Kind);
        Assert.AreEqual(0, result.Candidates.Count);
    }

    [TestMethod]
    public void ForegroundProcessName_ProtectsSiblingProcesses()
    {
        var processes = new[]
        {
            Process("Game", 100, 4, 4),
            Process("Game", 101, 3, 3),
            Process("BackgroundTool", 200, 2, 2)
        };
        var context = Context(physical: 80, commit: 60, foregroundPid: 100, processes: processes);
        var result = RemediationPlanner.Plan(context);

        Assert.AreEqual(RemediationDecisionKind.GentleTrim, result.Kind);
        Assert.IsFalse(result.Candidates.Any(x => x.ProcessName.Equals("Game", StringComparison.OrdinalIgnoreCase)));
        Assert.IsTrue(result.Candidates.Any(x => x.ProcessName.Equals("BackgroundTool", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void WindowsCriticalProcess_IsProtected()
    {
        var context = Context(physical: 80, commit: 60, processes: new[] { Process("dwm", 200, 2, 2) });
        var result = RemediationPlanner.Plan(context);
        Assert.AreEqual(RemediationDecisionKind.DiagnoseOnly, result.Kind);
    }

    [TestMethod]
    public void CriticalCommit_SuppressesWorkingSetTrim()
    {
        var context = Context(physical: 96, commit: 98, processes: new[] { Process("Browser", 100, 8, 8) });
        var result = RemediationPlanner.Plan(context);
        Assert.AreEqual(RemediationDecisionKind.DiagnoseOnly, result.Kind);
        Assert.IsFalse(result.ShouldExecute);
    }

    [TestMethod]
    public void Cooldown_PreventsRepeatedTrim()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var context = Context(physical: 80, commit: 60, processes: new[] { Process("Browser", 100, 2, 2) }, now: now, lastRemediation: now.AddSeconds(-10));
        var result = RemediationPlanner.Plan(context);
        Assert.AreEqual(RemediationDecisionKind.None, result.Kind);
        StringAssert.Contains(result.Summary, "Cooldown");
    }

    private static RemediationContext Context(
        double physical,
        double commit,
        IReadOnlyList<ProcessMemorySnapshot> processes,
        int? foregroundPid = null,
        DateTimeOffset? now = null,
        DateTimeOffset? lastRemediation = null)
    {
        DateTimeOffset timestamp = now ?? DateTimeOffset.UtcNow;
        ulong total = 32 * GiB;
        ulong physicalUsed = (ulong)(total * physical / 100d);
        ulong commitLimit = 50 * GiB;
        ulong commitUsed = (ulong)(commitLimit * commit / 100d);
        var memory = new MemorySnapshot(timestamp, total, total - physicalUsed, physicalUsed, physical,
            commitUsed, commitLimit, commitUsed, commit, 2 * GiB, 2 * GiB, 1 * GiB, 700 * 1024UL * 1024UL, 200, 4000, 100000);
        var root = MemoryRootCauseAnalyzer.Analyze(memory, processes);
        return new RemediationContext(
            memory,
            root,
            processes,
            foregroundPid,
            new HashSet<int>(),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            lastRemediation,
            timestamp,
            MemoryPolicySettings.StarterDefault with { Enabled = true });
    }

    private static ProcessMemorySnapshot Process(string name, int pid, double workingGb, double privateGb)
    {
        return new ProcessMemorySnapshot(
            DateTimeOffset.UtcNow,
            pid,
            name,
            DateTimeOffset.UtcNow.AddHours(-1),
            (ulong)(privateGb * GiB),
            (ulong)(workingGb * GiB),
            (ulong)(workingGb * GiB),
            20,
            200);
    }
}
