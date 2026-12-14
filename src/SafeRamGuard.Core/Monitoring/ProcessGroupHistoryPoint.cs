namespace SafeRamGuard.Core.Monitoring;

public sealed record ProcessGroupHistoryPoint(
    DateTimeOffset Timestamp,
    string ProcessName,
    int InstanceCount,
    ulong PrivateBytes,
    ulong WorkingSetBytes);

public sealed record ProcessGrowthFinding(
    string ProcessName,
    int SampleCount,
    TimeSpan ObservedDuration,
    double FirstPrivateGb,
    double CurrentPrivateGb,
    double NetGrowthGb,
    double GrowthGbPerHour,
    double TrendR2,
    int SuspicionScore,
    string Level,
    string Explanation);
