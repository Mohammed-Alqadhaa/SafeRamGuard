using SafeRamGuard.Core.Remediation;

namespace SafeRamGuard.Core.Abstractions;

public interface IWorkingSetTrimmer
{
    WorkingSetTrimResult Trim(int processId, string processName, ulong beforeWorkingSetBytes);
}
