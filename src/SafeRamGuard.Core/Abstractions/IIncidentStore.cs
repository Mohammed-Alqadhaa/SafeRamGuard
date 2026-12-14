using SafeRamGuard.Core.Events;

namespace SafeRamGuard.Core.Abstractions;

public interface IIncidentStore
{
    void Write(SafeRamEvent incident);
    IReadOnlyList<SafeRamEvent> ReadRecent(int maximumCount);
}
