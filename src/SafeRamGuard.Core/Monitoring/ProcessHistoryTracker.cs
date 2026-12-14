using SafeRamGuard.Core.Processes;

namespace SafeRamGuard.Core.Monitoring;

public sealed class ProcessHistoryTracker
{
    private readonly TimeSpan _retention;
    private readonly TimeSpan _minimumSampleInterval;
    private readonly Dictionary<ProcessKey, List<ProcessMemorySnapshot>> _history = new();

    public ProcessHistoryTracker(TimeSpan? retention = null, TimeSpan? minimumSampleInterval = null)
    {
        _retention = retention ?? TimeSpan.FromHours(72);
        _minimumSampleInterval = minimumSampleInterval ?? TimeSpan.FromSeconds(30);
    }

    public int TrackedProcessInstances => _history.Count;

    public void AddSamples(IEnumerable<ProcessMemorySnapshot> samples)
    {
        DateTimeOffset newestTimestamp = DateTimeOffset.MinValue;

        foreach (var sample in samples)
        {
            if (sample.Timestamp > newestTimestamp)
                newestTimestamp = sample.Timestamp;

            var key = new ProcessKey(sample.ProcessId, sample.ProcessStartTime?.UtcTicks ?? 0);

            if (!_history.TryGetValue(key, out var points))
            {
                points = new List<ProcessMemorySnapshot>();
                _history[key] = points;
            }

            if (points.Count > 0 && sample.Timestamp - points[^1].Timestamp < _minimumSampleInterval)
                continue;

            points.Add(sample);
        }

        if (newestTimestamp != DateTimeOffset.MinValue)
            Prune(newestTimestamp);
    }

    public IReadOnlyList<ProcessMemoryTrend> GetTrends(TimeSpan? minimumObservedDuration = null, int minimumSamples = 3)
    {
        var minDuration = minimumObservedDuration ?? TimeSpan.FromMinutes(1);
        var trends = new List<ProcessMemoryTrend>();

        foreach (var points in _history.Values)
        {
            if (points.Count < minimumSamples)
                continue;

            var first = points[0];
            var last = points[^1];
            var duration = last.Timestamp - first.Timestamp;

            if (duration < minDuration || duration.TotalHours <= 0)
                continue;

            long privateGrowth = SignedDelta(last.PrivateBytes, first.PrivateBytes);
            long workingSetGrowth = SignedDelta(last.WorkingSetBytes, first.WorkingSetBytes);

            trends.Add(new ProcessMemoryTrend(
                last.ProcessId,
                last.ProcessName,
                last.ProcessStartTime,
                points.Count,
                duration,
                first.PrivateBytes,
                last.PrivateBytes,
                privateGrowth,
                privateGrowth / 1024d / 1024d / 1024d / duration.TotalHours,
                first.WorkingSetBytes,
                last.WorkingSetBytes,
                workingSetGrowth));
        }

        return trends.OrderByDescending(x => x.PrivateGrowthGbPerHour).ToArray();
    }

    private void Prune(DateTimeOffset now)
    {
        var cutoff = now - _retention;
        var emptyKeys = new List<ProcessKey>();

        foreach (var entry in _history)
        {
            entry.Value.RemoveAll(x => x.Timestamp < cutoff);
            if (entry.Value.Count == 0)
                emptyKeys.Add(entry.Key);
        }

        foreach (var key in emptyKeys)
            _history.Remove(key);
    }

    private static long SignedDelta(ulong newer, ulong older)
    {
        if (newer >= older)
        {
            ulong delta = newer - older;
            return delta > long.MaxValue ? long.MaxValue : (long)delta;
        }

        ulong negativeDelta = older - newer;
        return negativeDelta > (ulong)long.MaxValue ? long.MinValue : -(long)negativeDelta;
    }

    private readonly record struct ProcessKey(int ProcessId, long StartTimeUtcTicks);
}
