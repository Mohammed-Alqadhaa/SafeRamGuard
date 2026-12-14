using System.Text.Json;
using SafeRamGuard.Core.Abstractions;
using SafeRamGuard.Core.Events;

namespace SafeRamGuard.Diagnostics.Windows;

public sealed class LocalJsonIncidentStore : IIncidentStore
{
    private readonly string _rootDirectory;
    private readonly object _gate = new();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public LocalJsonIncidentStore(string? rootDirectory = null)
    {
        _rootDirectory = rootDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SafeRamGuard", "logs");
    }

    public void Write(SafeRamEvent incident)
    {
        lock (_gate)
        {
            Directory.CreateDirectory(_rootDirectory);
            string path = Path.Combine(_rootDirectory, $"events-{incident.Timestamp:yyyyMMdd}.jsonl");
            File.AppendAllText(path, JsonSerializer.Serialize(incident, JsonOptions) + Environment.NewLine);
        }
    }

    public IReadOnlyList<SafeRamEvent> ReadRecent(int maximumCount)
    {
        if (maximumCount <= 0 || !Directory.Exists(_rootDirectory))
            return Array.Empty<SafeRamEvent>();

        lock (_gate)
        {
            var incidents = new List<SafeRamEvent>();
            foreach (string file in Directory.GetFiles(_rootDirectory, "events-*.jsonl").OrderByDescending(x => x).Take(7))
            {
                foreach (string line in File.ReadLines(file))
                {
                    if (string.IsNullOrWhiteSpace(line))
                        continue;
                    try
                    {
                        SafeRamEvent? incident = JsonSerializer.Deserialize<SafeRamEvent>(line, JsonOptions);
                        if (incident is not null)
                            incidents.Add(incident);
                    }
                    catch (JsonException)
                    {
                        // Keep valid historical events even if one line is partially corrupted.
                    }
                }
            }

            return incidents.OrderByDescending(x => x.Timestamp).Take(maximumCount).ToArray();
        }
    }
}
