using SafeRamGuard.Core.Calibration;

namespace SafeRamGuard.Core.Remediation;

public sealed record MemoryPolicySettings(
    bool Enabled,
    int PhysicalTriggerPercent,
    int CriticalPhysicalPercent,
    int CommitTriggerPercent,
    int CriticalCommitPercent,
    TimeSpan Cooldown,
    ulong MinimumWorkingSetBytes,
    int MaximumProcessesPerPass)
{
    public static MemoryPolicySettings StarterDefault => new(
        Enabled: false,
        PhysicalTriggerPercent: 70,
        CriticalPhysicalPercent: 95,
        CommitTriggerPercent: 85,
        CriticalCommitPercent: 97,
        Cooldown: TimeSpan.FromSeconds(60),
        MinimumWorkingSetBytes: 256UL * 1024UL * 1024UL,
        MaximumProcessesPerPass: 6);

    public static MemoryPolicySettings FromCalibration(CalibrationRecommendation recommendation, bool enabled = false) => new(
        enabled,
        recommendation.RecommendedAutoRemediationTriggerPercent,
        recommendation.RecommendedCriticalPhysicalPercent,
        Math.Min(90, recommendation.RecommendedCriticalCommitPercent - 7),
        recommendation.RecommendedCriticalCommitPercent,
        TimeSpan.FromSeconds(recommendation.RecommendedCooldownSeconds),
        256UL * 1024UL * 1024UL,
        6);
}
