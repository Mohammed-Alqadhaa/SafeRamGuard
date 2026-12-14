using SafeRamGuard.Core.Memory;
using SafeRamGuard.Core.Processes;

namespace SafeRamGuard.Core.Remediation;

public enum RemediationDecisionKind { None, GentleTrim, DiagnoseOnly }
public enum RemediationRiskLevel { None, Low, Medium, High }

public sealed record ProcessTrimCandidate(int ProcessId, string ProcessName, ulong WorkingSetBytes, ulong PrivateBytes, string Reason);

public sealed record RemediationDecision(
    RemediationDecisionKind Kind,
    RemediationRiskLevel Risk,
    bool ShouldExecute,
    string Summary,
    IReadOnlyList<ProcessTrimCandidate> Candidates);

public sealed record RemediationContext(
    MemorySnapshot Memory,
    MemoryRootCauseReport RootCause,
    IReadOnlyList<ProcessMemorySnapshot> Processes,
    int? ForegroundProcessId,
    IReadOnlySet<int> ProtectedProcessIds,
    IReadOnlySet<string> ProtectedProcessNames,
    DateTimeOffset? LastRemediationAt,
    DateTimeOffset Now,
    MemoryPolicySettings Settings,
    int BackoffMultiplier = 1);
