namespace SafeRamGuard.Core.Processes;

public sealed record ProcessMemoryTrend(
    int ProcessId,
    string ProcessName,
    DateTimeOffset? ProcessStartTime,
    int SampleCount,
    TimeSpan ObservedDuration,
    ulong FirstPrivateBytes,
    ulong LastPrivateBytes,
    long PrivateGrowthBytes,
    double PrivateGrowthGbPerHour,
    ulong FirstWorkingSetBytes,
    ulong LastWorkingSetBytes,
    long WorkingSetGrowthBytes);
