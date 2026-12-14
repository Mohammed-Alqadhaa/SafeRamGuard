namespace SafeRamGuard.Core.Processes;

public sealed record ProcessMemorySnapshot(
    DateTimeOffset Timestamp,
    int ProcessId,
    string ProcessName,
    DateTimeOffset? ProcessStartTime,
    ulong PrivateBytes,
    ulong WorkingSetBytes,
    ulong PeakWorkingSetBytes,
    int ThreadCount,
    int HandleCount);
