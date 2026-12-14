namespace SafeRamGuard.Core.Memory;

public sealed record MemorySnapshot(
    DateTimeOffset Timestamp,
    ulong PhysicalTotalBytes,
    ulong PhysicalAvailableBytes,
    ulong PhysicalUsedBytes,
    double PhysicalUsagePercent,
    ulong CommitUsedBytes,
    ulong CommitLimitBytes,
    ulong CommitPeakBytes,
    double CommitUsagePercent,
    ulong SystemCacheBytes,
    ulong KernelTotalBytes,
    ulong KernelPagedBytes,
    ulong KernelNonPagedBytes,
    uint ProcessCount,
    uint ThreadCount,
    uint HandleCount,
    double PagesInputPerSecond = 0,
    double PageReadsPerSecond = 0,
    double PageFaultsPerSecond = 0,
    bool PagingMetricsAvailable = false);
