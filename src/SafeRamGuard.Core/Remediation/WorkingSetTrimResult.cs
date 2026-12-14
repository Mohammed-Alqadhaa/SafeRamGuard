namespace SafeRamGuard.Core.Remediation;

public sealed record WorkingSetTrimResult(
    int ProcessId,
    string ProcessName,
    bool Success,
    ulong BeforeWorkingSetBytes,
    ulong AfterWorkingSetBytes,
    string? Error)
{
    public ulong ReclaimedBytes => Success && BeforeWorkingSetBytes > AfterWorkingSetBytes
        ? BeforeWorkingSetBytes - AfterWorkingSetBytes
        : 0;
}
