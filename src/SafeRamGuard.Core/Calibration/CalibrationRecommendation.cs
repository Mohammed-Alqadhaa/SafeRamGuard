namespace SafeRamGuard.Core.Calibration;

public sealed record CalibrationRecommendation(
    int SampleCount,
    TimeSpan ObservedDuration,
    double PhysicalP50Percent,
    double PhysicalP95Percent,
    double PhysicalP99Percent,
    double PhysicalPeakPercent,
    double CommitP95Percent,
    double CommitP99Percent,
    double MinimumAvailableGb,
    int RecommendedAutoRemediationTriggerPercent,
    int RecommendedCriticalPhysicalPercent,
    int RecommendedCriticalCommitPercent,
    int RecommendedCheckIntervalSeconds,
    int RecommendedCooldownSeconds,
    int ConfidencePercent,
    IReadOnlyList<string> Reasons);
