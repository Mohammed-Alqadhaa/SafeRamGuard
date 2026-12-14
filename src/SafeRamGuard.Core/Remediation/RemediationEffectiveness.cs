using SafeRamGuard.Core.Memory;

namespace SafeRamGuard.Core.Remediation;

public sealed record RemediationOutcome(
    DateTimeOffset Timestamp,
    ulong PhysicalTotalBytes,
    double BeforePhysicalPercent,
    double AfterPhysicalPercent,
    ulong ReclaimedWorkingSetBytes,
    int SuccessfulProcesses);

public sealed record RemediationEffectivenessReport(
    int OutcomeCount,
    double AveragePhysicalDropPoints,
    double AverageReclaimedPercentOfRam,
    int EffectivenessScore,
    int LowEffectivenessStreak,
    int RecommendedBackoffMultiplier,
    bool LowEffectiveness);

public sealed class RemediationEffectivenessTracker
{
    private readonly int _capacity;
    private readonly Queue<RemediationOutcome> _outcomes = new();

    public RemediationEffectivenessTracker(int capacity = 20)
    {
        _capacity = Math.Clamp(capacity, 3, 100);
    }

    public void Record(MemorySnapshot before, MemorySnapshot after, ulong reclaimedWorkingSetBytes, int successfulProcesses)
    {
        _outcomes.Enqueue(new RemediationOutcome(
            after.Timestamp,
            before.PhysicalTotalBytes,
            before.PhysicalUsagePercent,
            after.PhysicalUsagePercent,
            reclaimedWorkingSetBytes,
            successfulProcesses));

        while (_outcomes.Count > _capacity)
            _outcomes.Dequeue();
    }

    public RemediationEffectivenessReport Analyze()
    {
        if (_outcomes.Count == 0)
            return new RemediationEffectivenessReport(0, 0, 0, 100, 0, 1, false);

        var recent = _outcomes.TakeLast(Math.Min(5, _outcomes.Count)).ToArray();
        double averageDrop = recent.Average(x => Math.Max(0, x.BeforePhysicalPercent - x.AfterPhysicalPercent));
        double averageReclaimedPercent = recent.Average(x => x.PhysicalTotalBytes == 0 ? 0 : (double)x.ReclaimedWorkingSetBytes / x.PhysicalTotalBytes * 100.0);

        int lowStreak = 0;
        foreach (var outcome in _outcomes.Reverse())
        {
            double drop = Math.Max(0, outcome.BeforePhysicalPercent - outcome.AfterPhysicalPercent);
            double reclaimedPercent = outcome.PhysicalTotalBytes == 0 ? 0 : (double)outcome.ReclaimedWorkingSetBytes / outcome.PhysicalTotalBytes * 100.0;
            if (drop >= 1.0 || reclaimedPercent >= 1.0)
                break;
            lowStreak++;
        }

        double dropScore = Math.Clamp(averageDrop / 5.0 * 100.0, 0, 100);
        double reclaimScore = Math.Clamp(averageReclaimedPercent / 5.0 * 100.0, 0, 100);
        int effectiveness = (int)Math.Round(Math.Max(dropScore, reclaimScore));
        int backoff = 1 << Math.Min(lowStreak, 3);

        return new RemediationEffectivenessReport(
            _outcomes.Count,
            averageDrop,
            averageReclaimedPercent,
            effectiveness,
            lowStreak,
            backoff,
            lowStreak >= 2);
    }
}
