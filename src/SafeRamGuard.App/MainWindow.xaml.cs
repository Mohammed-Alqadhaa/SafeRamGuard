using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using SafeRamGuard.Core.Calibration;
using SafeRamGuard.Core.Events;
using SafeRamGuard.Core.Memory;
using SafeRamGuard.Core.Monitoring;
using SafeRamGuard.Core.Processes;
using SafeRamGuard.Core.Remediation;
using SafeRamGuard.Diagnostics.Windows;

namespace SafeRamGuard.App;

public partial class MainWindow : Window
{
    private readonly WindowsMemorySnapshotProvider _memoryProvider = new();
    private readonly WindowsProcessMemorySnapshotProvider _processProvider = new();
    private readonly WindowsForegroundProcessProvider _foregroundProvider = new();
    private readonly WindowsWorkingSetTrimmer _trimmer = new();
    private readonly LocalJsonIncidentStore _incidentStore = new();
    private readonly LocalMemoryHistoryStore _memoryHistoryStore = new();
    private readonly LocalAppSettingsStore _settingsStore = new();
    private readonly RemediationEffectivenessTracker _effectiveness = new();
    private readonly ProcessHistoryTracker _processHistory = new();
    private readonly DispatcherTimer _timer;
    private readonly List<MemorySnapshot> _calibrationSamples = new();

    private Forms.NotifyIcon? _trayIcon;
    private AppSettings _settings = AppSettings.Default;
    private DateTimeOffset? _calibrationStartedAt;
    private DateTimeOffset? _lastRemediationAt;
    private DateTimeOffset? _lastHistoryPersistAt;
    private CalibrationRecommendation? _lastCalibrationRecommendation;
    private MemorySnapshot? _latestMemory;
    private MemoryRootCauseReport? _latestRootCause;
    private MemoryPressureSeverity? _lastLoggedSeverity;
    private string? _lastDecisionSummary;
    private int _ticks;
    private bool _refreshBusy;
    private bool _remediationBusy;
    private bool _loaded;
    private bool _exitRequested;
    private IReadOnlyList<ProcessMemorySnapshot> _latestProcesses = Array.Empty<ProcessMemorySnapshot>();

    public MainWindow()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += async (_, _) => await RefreshAsync();
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        Closed += (_, _) => { _timer.Stop(); _trayIcon?.Dispose(); };
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _settings = _settingsStore.Load();
        ApplySettingsToUi();
        InitializeTray();
        RefreshRecentIncidents();
        RefreshIntegrity();
        _loaded = true;
        await RefreshAsync(true);
        _timer.Start();

        if (Environment.GetCommandLineArgs().Any(x => x.Equals("--background", StringComparison.OrdinalIgnoreCase)))
            HideToTray();
    }

    private async Task RefreshAsync(bool forceProcessScan = false)
    {
        if (_refreshBusy) return;
        _refreshBusy = true;
        try
        {
            MemorySnapshot memory = _memoryProvider.Capture();
            _latestMemory = memory;

            if (_calibrationStartedAt is not null)
            {
                _calibrationSamples.Add(memory);
                TimeSpan elapsed = memory.Timestamp - _calibrationStartedAt.Value;
                CalibrationStatusText.Text = $"Running {elapsed:hh\\:mm\\:ss} • {_calibrationSamples.Count:N0} samples. Keep using the PC normally.";
            }

            if (_lastHistoryPersistAt is null || memory.Timestamp - _lastHistoryPersistAt >= TimeSpan.FromSeconds(30))
            {
                _memoryHistoryStore.Append(memory);
                _lastHistoryPersistAt = memory.Timestamp;
                UpdateHistoryAndForecast();
            }

            _ticks++;
            if (forceProcessScan || _ticks >= 5 || _latestProcesses.Count == 0)
            {
                _latestProcesses = _processProvider.Capture();
                _processHistory.AddSamples(_latestProcesses);
                _ticks = 0;
            }

            MemoryRootCauseReport root = MemoryRootCauseAnalyzer.Analyze(memory, _latestProcesses);
            _latestRootCause = root;
            UpdateHome(memory, root);
            LogPressureTransition(memory, root);
            if (_ticks == 0) await EvaluateAutoRemediationAsync(memory, root);
        }
        catch (Exception ex)
        {
            HeaderStatusText.Text = "Monitoring error";
            HealthText.Text = "Unavailable";
            HealthExplanationText.Text = ex.Message;
        }
        finally { _refreshBusy = false; }
    }

    private void UpdateHome(MemorySnapshot memory, MemoryRootCauseReport report)
    {
        string health = report.OverallSeverity switch
        {
            MemoryPressureSeverity.Healthy => "Healthy",
            MemoryPressureSeverity.Elevated => "Elevated",
            MemoryPressureSeverity.High => "High pressure",
            MemoryPressureSeverity.Critical => "Critical",
            _ => report.OverallSeverity.ToString()
        };

        HealthText.Text = health;
        HeaderStatusText.Text = _settings.AutoRemediationEnabled ? $"Protected • {health}" : $"Monitoring • {health}";
        PhysicalProgress.Value = memory.PhysicalUsagePercent;
        PhysicalPercentText.Text = $"{memory.PhysicalUsagePercent:F1}%";
        CommitPercentText.Text = $"{memory.CommitUsagePercent:F1}%";
        RamSecondaryText.Text = $"{Gb(memory.PhysicalAvailableBytes):F1} GB available";
        CommitText.Text = $"{Gb(memory.CommitUsedBytes):F1} / {Gb(memory.CommitLimitBytes):F1} GB";
        PhysicalDetailsText.Text = $"{Gb(memory.PhysicalUsedBytes):F1} GB used of {Gb(memory.PhysicalTotalBytes):F1} GB • {Gb(memory.PhysicalAvailableBytes):F1} GB available";

        MemoryRootCauseFinding primary = report.Findings.First();
        HealthExplanationText.Text = primary.Details;
        PolicySummaryText.Text = $"Automatic action at {_settings.PhysicalTriggerPercent}% RAM when cleanup is appropriate. Active/foreground apps are always protected.";

        var top = new StringBuilder();
        foreach (var group in report.TopProcessGroups.Take(5))
            top.Append(group.ProcessName.PadRight(23)).Append(Gb(group.PrivateBytes).ToString("F2").PadLeft(7)).AppendLine(" GB private");
        TopProcessesText.Text = top.Length == 0 ? "No process data available." : top.ToString().TrimEnd();

        var findings = new StringBuilder();
        foreach (var finding in report.Findings.Take(5))
            findings.Append("• ").Append(finding.Title).Append(" — ").AppendLine(finding.Details);
        FindingsText.Text = findings.ToString().TrimEnd();
        AdvancedMemoryText.Text = $"Cache {Gb(memory.SystemCacheBytes):F2} GB • Paged pool {Mb(memory.KernelPagedBytes):N0} MB • Nonpaged pool {Mb(memory.KernelNonPagedBytes):N0} MB • Commit gap {Gb(report.EstimatedUnattributedCommitBytes):F2} GB";
    }

    private void UpdateHistoryAndForecast()
    {
        try
        {
            IReadOnlyList<MemoryHistoryPoint> points = _memoryHistoryStore.ReadRecent(TimeSpan.FromHours(72));
            MemoryProjection projection = MemoryProjectionAnalyzer.Analyze(points);
            ForecastTitleText.Text = projection.KernelPoolGrowthSuspicious ? "Check drivers" : projection.HasReliableTrend ? "Trend detected" : "Stable / learning";
            ForecastText.Text = projection.Summary;

            var history = new StringBuilder();
            history.AppendLine(projection.Summary);
            if (points.Count > 0)
            {
                history.AppendLine();
                history.AppendLine($"Samples stored: {points.Count:N0} • window: {(points[^1].Timestamp - points[0].Timestamp).TotalHours:F1} hours");
                history.AppendLine($"RAM trend: {projection.PhysicalSlopePercentPerHour:+0.00;-0.00;0.00}%/hour (R² {projection.PhysicalTrendR2:F2})");
                history.AppendLine($"Commit trend: {projection.CommitSlopePercentPerHour:+0.00;-0.00;0.00}%/hour (R² {projection.CommitTrendR2:F2})");
                history.AppendLine($"Nonpaged pool trend: {projection.NonPagedGrowthGbPerHour:+0.00;-0.00;0.00} GB/hour (R² {projection.NonPagedTrendR2:F2})");
            }

            var processTrends = _processHistory.GetTrends(TimeSpan.FromMinutes(5), 3).Where(x => x.PrivateGrowthGbPerHour > 0.05).Take(5).ToArray();
            if (processTrends.Length > 0)
            {
                history.AppendLine().AppendLine("Fastest-growing processes this session:");
                foreach (var trend in processTrends)
                    history.AppendLine($"• {trend.ProcessName}: {trend.PrivateGrowthGbPerHour:+0.00;-0.00} GB/hour over {trend.ObservedDuration.TotalMinutes:F0} min");
            }
            HistoryTrendText.Text = history.ToString().TrimEnd();
        }
        catch { ForecastText.Text = "History is temporarily unavailable."; }
    }

    private async Task EvaluateAutoRemediationAsync(MemorySnapshot memory, MemoryRootCauseReport root)
    {
        if (_remediationBusy || !_settings.AutoRemediationEnabled) return;
        var effectiveness = _effectiveness.Analyze();
        MemoryPolicySettings policy = BuildPolicy(true);
        RemediationDecision decision = RemediationPlanner.Plan(BuildContext(memory, root, policy, _lastRemediationAt, effectiveness.RecommendedBackoffMultiplier));
        RemediationStatusText.Text = decision.Summary;

        if (decision.Summary != _lastDecisionSummary && decision.Kind == RemediationDecisionKind.DiagnoseOnly)
        {
            _lastDecisionSummary = decision.Summary;
            RecordEvent(new SafeRamEvent(1301, DateTimeOffset.Now, "RemediationSuppressed", decision.Risk.ToString(), decision.Summary));
        }
        if (decision.ShouldExecute) await ExecuteDecisionAsync(decision, memory);
    }

    private RemediationContext BuildContext(MemorySnapshot memory, MemoryRootCauseReport root, MemoryPolicySettings settings, DateTimeOffset? last, int backoff)
    {
        var protectedNames = new HashSet<string>(_settings.ProtectedProcessNames.Select(NormalizeProcessName), StringComparer.OrdinalIgnoreCase);
        return new RemediationContext(memory, root, _latestProcesses, _foregroundProvider.GetForegroundProcessId(), new HashSet<int> { Environment.ProcessId }, protectedNames, last, DateTimeOffset.Now, settings, backoff);
    }

    private async Task ExecuteDecisionAsync(RemediationDecision decision, MemorySnapshot beforeMemory)
    {
        if (_remediationBusy || decision.Candidates.Count == 0) return;
        _remediationBusy = true;
        try
        {
            RecordEvent(new SafeRamEvent(1002, DateTimeOffset.Now, "RemediationPlanned", decision.Risk.ToString(), decision.Summary));
            WorkingSetTrimResult[] results = await Task.Run(() => decision.Candidates.Select(c => _trimmer.Trim(c.ProcessId, c.ProcessName, c.WorkingSetBytes)).ToArray());
            int successCount = results.Count(x => x.Success);
            ulong reclaimed = results.Aggregate<WorkingSetTrimResult, ulong>(0, (total, item) => ulong.MaxValue - total < item.ReclaimedBytes ? ulong.MaxValue : total + item.ReclaimedBytes);
            await Task.Delay(1200);
            MemorySnapshot after = _memoryProvider.Capture();
            if (successCount > 0) _lastRemediationAt = DateTimeOffset.Now;
            _effectiveness.Record(beforeMemory, after, reclaimed, successCount);
            var effectiveness = _effectiveness.Analyze();
            RemediationStatusText.Text = $"{successCount}/{results.Length} background apps trimmed • RAM {beforeMemory.PhysicalUsagePercent:F1}% → {after.PhysicalUsagePercent:F1}% • {Mb(reclaimed):N0} MB immediate WS reduction • effectiveness {effectiveness.EffectivenessScore}%.";
            RecordEvent(new SafeRamEvent(1003, DateTimeOffset.Now, "RemediationCompleted", effectiveness.LowEffectiveness ? "LowEffectiveness" : "Success", RemediationStatusText.Text));
        }
        finally { _remediationBusy = false; }
    }

    private async void CleanNow_Click(object sender, RoutedEventArgs e)
    {
        if (_latestMemory is null || _latestRootCause is null || _remediationBusy) return;
        MemoryPolicySettings policy = BuildPolicy(true) with { PhysicalTriggerPercent = 0, CommitTriggerPercent = 0, Cooldown = TimeSpan.Zero };
        RemediationDecision decision = RemediationPlanner.Plan(BuildContext(_latestMemory, _latestRootCause, policy, null, 1));
        RemediationStatusText.Text = decision.Summary;
        if (decision.ShouldExecute) await ExecuteDecisionAsync(decision, _latestMemory);
    }

    private void GoToAnalyze_Click(object sender, RoutedEventArgs e) => AnalyzeTab.IsSelected = true;

    private void StartCalibration_Click(object sender, RoutedEventArgs e)
    {
        _calibrationSamples.Clear();
        _calibrationStartedAt = DateTimeOffset.Now;
        _lastCalibrationRecommendation = null;
        StartCalibrationButton.IsEnabled = false;
        StopCalibrationButton.IsEnabled = true;
        ApplyRecommendationButton.IsEnabled = false;
        CalibrationRecommendationText.Text = string.Empty;
        CalibrationStatusText.Text = "Analysis started. Use the PC normally.";
    }

    private void StopCalibration_Click(object sender, RoutedEventArgs e)
    {
        _calibrationStartedAt = null;
        StartCalibrationButton.IsEnabled = true;
        StopCalibrationButton.IsEnabled = false;
        if (_calibrationSamples.Count < 2)
        {
            CalibrationStatusText.Text = "Not enough data. Run the analysis longer.";
            return;
        }

        CalibrationRecommendation result = CalibrationAnalyzer.Analyze(_calibrationSamples);
        _lastCalibrationRecommendation = result;
        ApplyRecommendationButton.IsEnabled = true;
        CalibrationStatusText.Text = $"Done • {result.SampleCount:N0} samples • {result.ObservedDuration:hh\\:mm\\:ss} • confidence {result.ConfidencePercent}%";
        CalibrationRecommendationText.Text = $"Recommended RAM trigger: {result.RecommendedAutoRemediationTriggerPercent}%\nCritical RAM: {result.RecommendedCriticalPhysicalPercent}%\nCritical commit: {result.RecommendedCriticalCommitPercent}%\nCooldown: {result.RecommendedCooldownSeconds}s\n\nObserved workload: P50 {result.PhysicalP50Percent:F1}% • P95 {result.PhysicalP95Percent:F1}% • P99 {result.PhysicalP99Percent:F1}% • Peak {result.PhysicalPeakPercent:F1}%\n\n" + string.Join(Environment.NewLine, result.Reasons.Select(x => "• " + x));
        RecordEvent(new SafeRamEvent(1101, DateTimeOffset.Now, "CalibrationCompleted", result.ConfidencePercent >= 80 ? "HighConfidence" : "LowConfidence", $"Recommended RAM trigger {result.RecommendedAutoRemediationTriggerPercent}% with {result.ConfidencePercent}% confidence."));
    }

    private void ApplyRecommendation_Click(object sender, RoutedEventArgs e)
    {
        if (_lastCalibrationRecommendation is null) return;
        MemoryPolicySettings recommendation = MemoryPolicySettings.FromCalibration(_lastCalibrationRecommendation, _settings.AutoRemediationEnabled);
        _settings = _settings with
        {
            PhysicalTriggerPercent = recommendation.PhysicalTriggerPercent,
            CriticalPhysicalPercent = recommendation.CriticalPhysicalPercent,
            CommitTriggerPercent = recommendation.CommitTriggerPercent,
            CriticalCommitPercent = recommendation.CriticalCommitPercent,
            CooldownSeconds = (int)recommendation.Cooldown.TotalSeconds
        };
        ApplySettingsToUi();
        SaveSettings();
        CalibrationStatusText.Text += " • Recommendation applied.";
    }

    private void SettingsChanged_Click(object sender, RoutedEventArgs e)
    {
        if (!_loaded) return;
        if (ReferenceEquals(sender, AutoRemediationCheckBox)) SettingsAutoRemediationCheckBox.IsChecked = AutoRemediationCheckBox.IsChecked;
        if (ReferenceEquals(sender, SettingsAutoRemediationCheckBox)) AutoRemediationCheckBox.IsChecked = SettingsAutoRemediationCheckBox.IsChecked;
        CaptureSettingsFromUi();
        SaveSettings();
    }

    private void CaptureSettingsFromUi()
    {
        int trigger = ParsePercent(PhysicalTriggerTextBox.Text, _settings.PhysicalTriggerPercent);
        int criticalRam = Math.Max(trigger + 1, ParsePercent(CriticalPhysicalTextBox.Text, _settings.CriticalPhysicalPercent));
        int commitWarn = ParsePercent(CommitTriggerTextBox.Text, _settings.CommitTriggerPercent);
        int criticalCommit = Math.Max(commitWarn + 1, ParsePercent(CriticalCommitTextBox.Text, _settings.CriticalCommitPercent));
        int cooldown = ParseRange(CooldownTextBox.Text, _settings.CooldownSeconds, 10, 3600);
        string[] protectedNames = ProtectedAppsTextBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(NormalizeProcessName).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        _settings = new AppSettings(
            AutoRemediationCheckBox.IsChecked == true,
            StartWithWindowsCheckBox.IsChecked == true,
            CloseToTrayCheckBox.IsChecked == true,
            trigger, Math.Clamp(criticalRam, 1, 100), commitWarn, Math.Clamp(criticalCommit, 1, 100), cooldown, protectedNames);
        ApplySettingsToUi();
    }

    private void ApplySettingsToUi()
    {
        AutoRemediationCheckBox.IsChecked = _settings.AutoRemediationEnabled;
        SettingsAutoRemediationCheckBox.IsChecked = _settings.AutoRemediationEnabled;
        StartWithWindowsCheckBox.IsChecked = _settings.StartWithWindows;
        CloseToTrayCheckBox.IsChecked = _settings.CloseToTray;
        PhysicalTriggerTextBox.Text = _settings.PhysicalTriggerPercent.ToString();
        CriticalPhysicalTextBox.Text = _settings.CriticalPhysicalPercent.ToString();
        CommitTriggerTextBox.Text = _settings.CommitTriggerPercent.ToString();
        CriticalCommitTextBox.Text = _settings.CriticalCommitPercent.ToString();
        CooldownTextBox.Text = _settings.CooldownSeconds.ToString();
        ProtectedAppsTextBox.Text = string.Join(", ", _settings.ProtectedProcessNames);
        PolicySummaryText.Text = $"Automatic action at {_settings.PhysicalTriggerPercent}% RAM when cleanup is appropriate. Active/foreground apps are always protected.";
    }

    private void SaveSettings()
    {
        try
        {
            _settingsStore.Save(_settings);
            if (WindowsStartupManager.IsEnabled() != _settings.StartWithWindows)
                WindowsStartupManager.SetEnabled(_settings.StartWithWindows);
        }
        catch (Exception ex)
        {
            RemediationStatusText.Text = $"Settings saved locally, but Windows startup could not be changed: {ex.Message}";
        }
    }

    private MemoryPolicySettings BuildPolicy(bool enabled) => new(
        enabled,
        _settings.PhysicalTriggerPercent,
        _settings.CriticalPhysicalPercent,
        _settings.CommitTriggerPercent,
        _settings.CriticalCommitPercent,
        TimeSpan.FromSeconds(_settings.CooldownSeconds),
        256UL * 1024UL * 1024UL,
        6);

    private void InitializeTray()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open SafeRamGuard", null, (_, _) => RestoreFromTray());
        menu.Items.Add("Exit", null, (_, _) => { _exitRequested = true; System.Windows.Application.Current.Shutdown(); });
        _trayIcon = new Forms.NotifyIcon
        {
            Text = "SafeRamGuard",
            Icon = System.Drawing.SystemIcons.Shield,
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (_exitRequested || !_settings.CloseToTray) return;
        e.Cancel = true;
        HideToTray();
    }

    private void HideToTray()
    {
        Hide();
        ShowInTaskbar = false;
    }

    private void RestoreFromTray()
    {
        Dispatcher.Invoke(() =>
        {
            ShowInTaskbar = true;
            Show();
            WindowState = WindowState.Normal;
            Activate();
        });
    }

    private void RefreshIntegrity()
    {
        IntegrityStatus status = IntegrityVerifier.VerifyCurrentExecutable();
        IntegrityText.Text = status.Message + (status.Sha256 is null ? string.Empty : $"\nSHA-256: {status.Sha256}");
    }

    private void LogPressureTransition(MemorySnapshot memory, MemoryRootCauseReport root)
    {
        if (_lastLoggedSeverity == root.OverallSeverity) return;
        MemoryPressureSeverity? previous = _lastLoggedSeverity;
        _lastLoggedSeverity = root.OverallSeverity;
        if (root.OverallSeverity >= MemoryPressureSeverity.Elevated || (previous is not null && previous >= MemoryPressureSeverity.Elevated && root.OverallSeverity == MemoryPressureSeverity.Healthy))
            RecordEvent(new SafeRamEvent(1001, DateTimeOffset.Now, "MemoryPressure", root.OverallSeverity.ToString(), $"Memory health changed {previous?.ToString() ?? "Unknown"} → {root.OverallSeverity}. RAM {memory.PhysicalUsagePercent:F1}%, commit {memory.CommitUsagePercent:F1}%."));
    }

    private void RecordEvent(SafeRamEvent incident)
    {
        try { _incidentStore.Write(incident); RefreshRecentIncidents(); } catch { }
    }

    private void RefreshRecentIncidents()
    {
        try
        {
            var recent = _incidentStore.ReadRecent(10);
            RecentIncidentsText.Text = recent.Count == 0 ? "No incidents recorded yet." : string.Join(Environment.NewLine, recent.Select(x => $"{x.Timestamp:MM-dd HH:mm:ss}  [{x.Severity}] {x.Type}: {x.Message}"));
        }
        catch { RecentIncidentsText.Text = "Incident history is temporarily unavailable."; }
    }

    private static string NormalizeProcessName(string name) => name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name.Trim();
    private static int ParsePercent(string text, int fallback) => ParseRange(text, fallback, 1, 100);
    private static int ParseRange(string text, int fallback, int min, int max) => int.TryParse(text, out int value) ? Math.Clamp(value, min, max) : fallback;
    private static double Gb(ulong bytes) => bytes / 1024d / 1024d / 1024d;
    private static double Mb(ulong bytes) => bytes / 1024d / 1024d;
}
