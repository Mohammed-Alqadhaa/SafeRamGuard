namespace SafeRamGuard.Core.Monitoring;

public sealed record MemoryHistoryPoint(
    DateTimeOffset Timestamp,
    double PhysicalUsagePercent,
    double CommitUsagePercent,
    ulong KernelNonPagedBytes);

public sealed record MemoryProjection(
    bool HasReliableTrend,
    double PhysicalSlopePercentPerHour,
    double CommitSlopePercentPerHour,
    double NonPagedGrowthGbPerHour,
    double PhysicalTrendR2,
    double CommitTrendR2,
    double NonPagedTrendR2,
    TimeSpan? TimeTo90PercentPhysical,
    TimeSpan? TimeTo95PercentPhysical,
    TimeSpan? TimeTo95PercentCommit,
    bool KernelPoolGrowthSuspicious,
    string Summary);
