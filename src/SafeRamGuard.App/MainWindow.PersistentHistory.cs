using System.Text;
using System.Windows.Threading;
using SafeRamGuard.Core.Monitoring;
using SafeRamGuard.Diagnostics.Windows;

namespace SafeRamGuard.App;

public partial class MainWindow
{
    private readonly LocalProcessHistoryStore _persistentProcessHistoryStore = new();
    private DispatcherTimer? _persistentHistoryUiTimer;

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        if (_persistentHistoryUiTimer is not null) return;

        RefreshPersistentProcessHistory();
        _persistentHistoryUiTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _persistentHistoryUiTimer.Tick += (_, _) => RefreshPersistentProcessHistory();
        _persistentHistoryUiTimer.Start();
        Closed += (_, _) => _persistentHistoryUiTimer?.Stop();
    }

    private void RefreshPersistentProcessHistory()
    {
        try
        {
            IReadOnlyList<ProcessGroupHistoryPoint> points = _persistentProcessHistoryStore.ReadRecent(TimeSpan.FromHours(72));
            IReadOnlyList<ProcessGrowthFinding> findings = PersistentProcessGrowthAnalyzer.Analyze(points);
            ProcessGrowthFinding[] interesting = findings.Where(x => x.SuspicionScore >= 25 || x.GrowthGbPerHour >= 0.10).Take(6).ToArray();

            if (points.Count == 0)
            {
                PersistentProcessHistoryText.Text = "Collecting process history. The first snapshot is saved shortly after startup and then once per minute.";
                return;
            }

            if (interesting.Length == 0)
            {
                DateTimeOffset first = points.Min(x => x.Timestamp);
                DateTimeOffset last = points.Max(x => x.Timestamp);
                PersistentProcessHistoryText.Text = $"No suspicious sustained process growth detected yet. {points.Count:N0} process-group samples cover {(last - first).TotalHours:F1} hours.";
                return;
            }

            var text = new StringBuilder();
            foreach (ProcessGrowthFinding finding in interesting)
            {
                text.Append('•').Append(' ')
                    .Append(finding.ProcessName)
                    .Append(" — ")
                    .Append(finding.Level)
                    .Append(" suspicion ")
                    .Append(finding.SuspicionScore)
                    .Append("/100 — ")
                    .Append(finding.CurrentPrivateGb.ToString("F2"))
                    .Append(" GB now, ")
                    .Append(finding.GrowthGbPerHour.ToString("+0.00;-0.00;0.00"))
                    .AppendLine(" GB/hour");
                text.Append("  ").AppendLine(finding.Explanation);
            }
            PersistentProcessHistoryText.Text = text.ToString().TrimEnd();
        }
        catch
        {
            PersistentProcessHistoryText.Text = "Persistent process history is temporarily unavailable.";
        }
    }
}
