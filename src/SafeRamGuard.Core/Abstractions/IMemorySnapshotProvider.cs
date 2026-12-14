using SafeRamGuard.Core.Memory;

namespace SafeRamGuard.Core.Abstractions;

public interface IMemorySnapshotProvider
{
    MemorySnapshot Capture();
}
