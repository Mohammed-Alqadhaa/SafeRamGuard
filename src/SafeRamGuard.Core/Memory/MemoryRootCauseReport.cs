namespace SafeRamGuard.Core.Memory;

public enum MemoryPressureSeverity
{
    Healthy,
    Elevated,
    High,
    Critical
}

public enum MemoryFindingKind
{
    PhysicalPressure,
    CommitPressure,
    DominantProcess,
    KernelPoolPressure,
    UnattributedCommit
}

public sealed record ProcessMemoryGroup(string ProcessName, int InstanceCount, ulong PrivateBytes, ulong WorkingSetBytes);

public sealed record MemoryRootCauseFinding(
    MemoryFindingKind Kind,
    MemoryPressureSeverity Severity,
    int ConfidencePercent,
    string Title,
    string Details);

public sealed record MemoryRootCauseReport(
    DateTimeOffset Timestamp,
    MemoryPressureSeverity OverallSeverity,
    ulong ObservedProcessPrivateBytes,
    ulong EstimatedUnattributedCommitBytes,
    IReadOnlyList<ProcessMemoryGroup> TopProcessGroups,
    IReadOnlyList<MemoryRootCauseFinding> Findings);
