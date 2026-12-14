using SafeRamGuard.Core.Processes;

namespace SafeRamGuard.Core.Abstractions;

public interface IProcessMemorySnapshotProvider
{
    IReadOnlyList<ProcessMemorySnapshot> Capture();
}
