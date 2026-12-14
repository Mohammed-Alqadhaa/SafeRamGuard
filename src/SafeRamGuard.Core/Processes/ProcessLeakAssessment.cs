namespace SafeRamGuard.Core.Processes;

public enum LeakSuspicionLevel
{
    None,
    Low,
    Medium,
    High
}

public sealed record ProcessLeakAssessment(
    int ProcessId,
    string ProcessName,
    DateTimeOffset? ProcessStartTime,
    int SampleCount,
    TimeSpan ObservedDuration,
    double CurrentPrivateGb,
    double NetGrowthGb,
    double GrowthGbPerHour,
    double TrendR2,
    double PositiveStepRatio,
    int SuspicionScore,
    LeakSuspicionLevel Level,
    IReadOnlyList<string> Reasons);
