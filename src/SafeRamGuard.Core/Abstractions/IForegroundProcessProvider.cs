namespace SafeRamGuard.Core.Abstractions;

public interface IForegroundProcessProvider
{
    int? GetForegroundProcessId();
}
