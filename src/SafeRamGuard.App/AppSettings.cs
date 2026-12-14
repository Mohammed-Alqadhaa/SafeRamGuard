namespace SafeRamGuard.App;

public sealed record AppSettings(
    bool AutoRemediationEnabled,
    bool StartWithWindows,
    bool CloseToTray,
    int PhysicalTriggerPercent,
    int CriticalPhysicalPercent,
    int CommitTriggerPercent,
    int CriticalCommitPercent,
    int CooldownSeconds,
    string[] ProtectedProcessNames)
{
    public static AppSettings Default => new(
        AutoRemediationEnabled: false,
        StartWithWindows: false,
        CloseToTray: true,
        PhysicalTriggerPercent: 70,
        CriticalPhysicalPercent: 95,
        CommitTriggerPercent: 85,
        CriticalCommitPercent: 97,
        CooldownSeconds: 60,
        ProtectedProcessNames: Array.Empty<string>());
}
