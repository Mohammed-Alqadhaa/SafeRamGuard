using System.Text.Json;
using SafeRamGuard.Core.Memory;
using SafeRamGuard.Core.Monitoring;

namespace SafeRamGuard.Diagnostics.Windows;

public sealed class LocalMemoryHistoryStore
{
    private readonly string _path;
    private readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);

    public LocalMemoryHistoryStore(string? path = null)
    {
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SafeRamGuard", "history");
        _path = path ?? Path.Combine(root, "memory.jsonl");
    }

    public void Append(MemorySnapshot snapshot)
    {
        string? directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
        var point = new MemoryHistoryPoint(snapshot.Timestamp, snapshot.PhysicalUsagePercent, snapshot.CommitUsagePercent, snapshot.KernelNonPagedBytes);
        File.AppendAllText(_path, JsonSerializer.Serialize(point, _options) + Environment.NewLine);
        PruneIfNeeded(snapshot.Timestamp);
    }

    public IReadOnlyList<MemoryHistoryPoint> ReadRecent(TimeSpan window)
    {
        if (!File.Exists(_path)) return Array.Empty<MemoryHistoryPoint>();
        DateTimeOffset cutoff = DateTimeOffset.Now - window;
        var result = new List<MemoryHistoryPoint>();
        foreach (string line in File.ReadLines(_path))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                MemoryHistoryPoint? point = JsonSerializer.Deserialize<MemoryHistoryPoint>(line, _options);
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
            if (!info.Exists || info.Length < 4 * 1024 * 1024) return;
            DateTimeOffset cutoff = now - TimeSpan.FromHours(72);
            string[] keep = File.ReadLines(_path).Where(line =>
            {
                try
                {
                    MemoryHistoryPoint? point = JsonSerializer.Deserialize<MemoryHistoryPoint>(line, _options);
                    return point is not null && point.Timestamp >= cutoff;
                }
                catch { return false; }
            }).ToArray();
            File.WriteAllLines(_path, keep);
        }
        catch { }
    }
}
