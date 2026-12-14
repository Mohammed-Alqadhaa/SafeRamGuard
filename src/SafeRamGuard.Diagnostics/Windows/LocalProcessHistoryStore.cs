using System.Text.Json;
using SafeRamGuard.Core.Monitoring;
using SafeRamGuard.Core.Processes;

namespace SafeRamGuard.Diagnostics.Windows;

public sealed class LocalProcessHistoryStore
{
    private readonly string _path;
    private readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);

    public LocalProcessHistoryStore(string? path = null)
    {
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SafeRamGuard", "history");
        _path = path ?? Path.Combine(root, "processes.jsonl");
    }

    public void AppendTopGroups(IReadOnlyList<ProcessMemorySnapshot> processes, DateTimeOffset timestamp, int limit = 25)
    {
        string? directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);

        var groups = processes
            .GroupBy(x => x.ProcessName, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ProcessGroupHistoryPoint(
                timestamp,
                g.Key,
                g.Count(),
                SaturatingSum(g.Select(x => x.PrivateBytes)),
                SaturatingSum(g.Select(x => x.WorkingSetBytes))))
            .OrderByDescending(x => x.PrivateBytes)
            .Take(Math.Clamp(limit, 1, 100))
            .ToArray();

        using var writer = File.AppendText(_path);
        foreach (var point in groups)
            writer.WriteLine(JsonSerializer.Serialize(point, _options));

        PruneIfNeeded(timestamp);
    }

    public IReadOnlyList<ProcessGroupHistoryPoint> ReadRecent(TimeSpan window)
    {
        if (!File.Exists(_path)) return Array.Empty<ProcessGroupHistoryPoint>();
        DateTimeOffset cutoff = DateTimeOffset.Now - window;
        var result = new List<ProcessGroupHistoryPoint>();
        foreach (string line in File.ReadLines(_path))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                ProcessGroupHistoryPoint? point = JsonSerializer.Deserialize<ProcessGroupHistoryPoint>(line, _options);
                if (point is not null && point.Timestamp >= cutoff) result.Add(point);
            }
            catch { }
        }
        return result.OrderBy(x => x.Timestamp).ToArray();
    }

    private void PruneIfNeeded(DateTimeOffset now)
    {
        try
        {
            var info = new FileInfo(_path);
            if (!info.Exists || info.Length < 12 * 1024 * 1024) return;
            DateTimeOffset cutoff = now - TimeSpan.FromHours(72);
            string[] keep = File.ReadLines(_path).Where(line =>
            {
                try
                {
                    ProcessGroupHistoryPoint? point = JsonSerializer.Deserialize<ProcessGroupHistoryPoint>(line, _options);
                    return point is not null && point.Timestamp >= cutoff;
                }
                catch { return false; }
            }).ToArray();
            File.WriteAllLines(_path, keep);
        }
        catch { }
    }

    private static ulong SaturatingSum(IEnumerable<ulong> values)
    {
        ulong total = 0;
        foreach (ulong value in values)
        {
            if (ulong.MaxValue - total < value) return ulong.MaxValue;
            total += value;
        }
        return total;
    }
}
