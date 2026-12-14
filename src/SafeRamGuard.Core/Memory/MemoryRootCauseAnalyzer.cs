using SafeRamGuard.Core.Processes;

namespace SafeRamGuard.Core.Memory;

public static class MemoryRootCauseAnalyzer
{
    private const ulong GiB = 1024UL * 1024UL * 1024UL;

    public static MemoryRootCauseReport Analyze(MemorySnapshot memory, IReadOnlyList<ProcessMemorySnapshot> processes)
    {
        var groups = processes
            .GroupBy(p => p.ProcessName, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ProcessMemoryGroup(
                g.Key,
                g.Count(),
                SaturatingSum(g.Select(x => x.PrivateBytes)),
                SaturatingSum(g.Select(x => x.WorkingSetBytes))))
            .OrderByDescending(g => g.PrivateBytes)
            .ToArray();

        ulong observedPrivate = SaturatingSum(groups.Select(g => g.PrivateBytes));
        ulong unattributedCommit = memory.CommitUsedBytes > observedPrivate ? memory.CommitUsedBytes - observedPrivate : 0;
        var findings = new List<MemoryRootCauseFinding>();
        MemoryPressureSeverity physicalSeverity = SeverityForPercent(memory.PhysicalUsagePercent);
        MemoryPressureSeverity commitSeverity = SeverityForPercent(memory.CommitUsagePercent);

        if (memory.PhysicalUsagePercent >= 80)
        {
            findings.Add(new MemoryRootCauseFinding(
                MemoryFindingKind.PhysicalPressure,
                physicalSeverity,
                100,
                "Physical memory pressure",
                $"Physical RAM usage is {memory.PhysicalUsagePercent:F1}% with {ToGb(memory.PhysicalAvailableBytes):F2} GB available."));
        }

        if (memory.CommitUsagePercent >= 80)
        {
            findings.Add(new MemoryRootCauseFinding(
                MemoryFindingKind.CommitPressure,
                commitSeverity,
                100,
                "Commit pressure",
                $"Committed memory is {memory.CommitUsagePercent:F1}% of the commit limit ({ToGb(memory.CommitUsedBytes):F2} / {ToGb(memory.CommitLimitBytes):F2} GB)."));
        }

        if (groups.Length > 0 && memory.CommitUsedBytes > 0)
        {
            ProcessMemoryGroup top = groups[0];
            double share = (double)top.PrivateBytes / memory.CommitUsedBytes;

            if (top.PrivateBytes >= 2 * GiB && share >= 0.15)
            {
                findings.Add(new MemoryRootCauseFinding(
                    MemoryFindingKind.DominantProcess,
                    share >= 0.30 ? MemoryPressureSeverity.High : MemoryPressureSeverity.Elevated,
                    95,
                    $"Large private-memory consumer: {top.ProcessName}",
                    $"{top.ProcessName} has {top.InstanceCount} process instance(s) using {ToGb(top.PrivateBytes):F2} GB of observed private memory, about {share:P0} of current system commit."));
            }
        }

        ulong nonPagedThreshold = Math.Max(2 * GiB, (ulong)(memory.PhysicalTotalBytes * 0.06));
        if (memory.KernelNonPagedBytes >= nonPagedThreshold)
        {
            findings.Add(new MemoryRootCauseFinding(
                MemoryFindingKind.KernelPoolPressure,
                memory.KernelNonPagedBytes >= 4 * GiB ? MemoryPressureSeverity.High : MemoryPressureSeverity.Elevated,
                75,
                "Elevated nonpaged kernel pool",
                $"Nonpaged pool is {ToGb(memory.KernelNonPagedBytes):F2} GB. A single snapshot does not prove a driver leak; sustained growth must be confirmed over time."));
        }

        ulong unattributedThreshold = Math.Max(4 * GiB, (ulong)(memory.CommitUsedBytes * 0.25));
        bool hasMemoryPressure = memory.PhysicalUsagePercent >= 80 || memory.CommitUsagePercent >= 80;

        if (unattributedCommit >= unattributedThreshold && hasMemoryPressure)
        {
            findings.Add(new MemoryRootCauseFinding(
                MemoryFindingKind.UnattributedCommit,
                commitSeverity >= MemoryPressureSeverity.High ? MemoryPressureSeverity.High : MemoryPressureSeverity.Elevated,
                70,
                "Large commit gap outside observed process private bytes",
                $"{ToGb(unattributedCommit):F2} GB of current commit is not explained by observed process private bytes. The gap can include kernel/system allocations, VM memory, shared components, drivers, or protected processes."));
        }

        MemoryPressureSeverity overall = Max(
            physicalSeverity,
            commitSeverity,
            findings.Count == 0 ? MemoryPressureSeverity.Healthy : findings.Max(x => x.Severity));

        if (findings.Count == 0)
        {
            findings.Add(new MemoryRootCauseFinding(
                MemoryFindingKind.PhysicalPressure,
                MemoryPressureSeverity.Healthy,
                95,
                "No significant memory pressure detected",
                $"Physical usage is {memory.PhysicalUsagePercent:F1}% and commit usage is {memory.CommitUsagePercent:F1}%."));
        }

        return new MemoryRootCauseReport(
            memory.Timestamp,
            overall,
            observedPrivate,
            unattributedCommit,
            groups.Take(10).ToArray(),
            findings.OrderByDescending(x => x.Severity).ThenByDescending(x => x.ConfidencePercent).ToArray());
    }

    private static MemoryPressureSeverity SeverityForPercent(double percent) => percent switch
    {
        >= 95 => MemoryPressureSeverity.Critical,
        >= 90 => MemoryPressureSeverity.High,
        >= 80 => MemoryPressureSeverity.Elevated,
        _ => MemoryPressureSeverity.Healthy
    };

    private static MemoryPressureSeverity Max(params MemoryPressureSeverity[] values) => values.Max();

    private static ulong SaturatingSum(IEnumerable<ulong> values)
    {
        ulong total = 0;
        foreach (ulong value in values)
        {
            if (ulong.MaxValue - total < value)
                return ulong.MaxValue;
            total += value;
        }
        return total;
    }

    private static double ToGb(ulong bytes) => bytes / 1024d / 1024d / 1024d;
}
