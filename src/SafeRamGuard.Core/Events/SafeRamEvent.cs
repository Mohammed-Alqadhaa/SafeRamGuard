namespace SafeRamGuard.Core.Events;

public sealed record SafeRamEvent(
    int EventId,
    DateTimeOffset Timestamp,
    string Type,
    string Severity,
    string Message,
    IReadOnlyDictionary<string, string>? Data = null);
