using SafeRamGuard.Core.Memory;

namespace SafeRamGuard.Core.Calibration;

public static class CalibrationAnalyzer
{
    public static CalibrationRecommendation Analyze(IReadOnlyList<MemorySnapshot> samples)
    {
        if (samples.Count < 2)
            throw new ArgumentException("At least two samples are required.", nameof(samples));

        var ordered = samples.OrderBy(x => x.Timestamp).ToArray();
        TimeSpan duration = ordered[^1].Timestamp - ordered[0].Timestamp;

        double[] physical = ordered.Select(x => x.PhysicalUsagePercent).Order().ToArray();
        double[] commit = ordered.Select(x => x.CommitUsagePercent).Order().ToArray();

        double p50 = Percentile(physical, 0.50);
        double p95 = Percentile(physical, 0.95);
        double p99 = Percentile(physical, 0.99);
        double peak = physical[^1];
        double commitP95 = Percentile(commit, 0.95);
        double commitP99 = Percentile(commit, 0.99);
        double minimumAvailableGb = ordered.Min(x => x.PhysicalAvailableBytes) / 1024d / 1024d / 1024d;

        // Start above normal high-load behavior while preserving headroom. Other pressure signals
        // can move this earlier, but never later, when Windows shows that waiting is expensive.
        double headroomAboveP95 = Math.Clamp((100.0 - p95) * 0.25, 4.0, 10.0);
        double triggerRaw = Math.Max(p50 + 10.0, p95 + headroomAboveP95);

        var reasons = new List<string>
        {
            $"Normal high-load memory (P95) was {p95:F1}% during this run.",
            $"Peak observed physical usage was {peak:F1}% with at least {minimumAvailableGb:F2} GB available."
        };

        // High commit pressure means waiting for a very high physical-RAM percentage is unsafe.
        if (commitP95 >= 80)
        {
            triggerRaw -= 3.0;
            reasons.Add($"Commit P95 was elevated at {commitP95:F1}%, so the physical trigger was moved earlier by 3 points.");
        }

        // PDH paging counters provide a direct Windows signal that memory pressure is causing
        // disk-backed page-ins. Page Faults/sec alone is not used as a trigger because it includes
        // soft faults that do not require disk I/O.
        MemorySnapshot[] pagingAvailable = ordered.Where(x => x.PagingMetricsAvailable).ToArray();
        double pagingCoverage = (double)pagingAvailable.Length / ordered.Length;
        bool pagingTelemetryUsable = pagingCoverage >= 0.80;

        if (pagingTelemetryUsable)
        {
            double pagesInputP95 = Percentile(pagingAvailable.Select(x => x.PagesInputPerSecond).Order().ToArray(), 0.95);
            double pageReadsP95 = Percentile(pagingAvailable.Select(x => x.PageReadsPerSecond).Order().ToArray(), 0.95);
            double pageFaultsP95 = Percentile(pagingAvailable.Select(x => x.PageFaultsPerSecond).Order().ToArray(), 0.95);

            // Require both meaningful page-in volume and disk read operations, correlate them with
            // elevated RAM/commit, and require persistence. This avoids reacting to one application
            // launch or file-backed page-fault burst.
            MemorySnapshot[] diskPressure = pagingAvailable.Where(x =>
                    x.PagesInputPerSecond >= 128 &&
                    x.PageReadsPerSecond >= 8 &&
                    (x.PhysicalUsagePercent >= 70 || x.CommitUsagePercent >= 75))
                .ToArray();

            int requiredPressureSamples = Math.Max(5, (int)Math.Ceiling(pagingAvailable.Length * 0.03));
            if (diskPressure.Length >= requiredPressureSamples)
            {
                double[] pressurePhysical = diskPressure.Select(x => x.PhysicalUsagePercent).Order().ToArray();
                double pressureOnsetP25 = Percentile(pressurePhysical, 0.25);
                double pagingAwareTrigger = pressureOnsetP25 - 3.0;

                if (pagingAwareTrigger < triggerRaw)
                {
                    triggerRaw = pagingAwareTrigger;
                    reasons.Add($"Sustained disk-backed paging appeared around {pressureOnsetP25:F1}% RAM, so the trigger was placed about 3 points before that observed pressure region.");
                }
                else
                {
                    reasons.Add($"Sustained paging was observed, but it began above the workload-derived trigger (paging-region P25 {pressureOnsetP25:F1}%), so it did not move the recommendation later.");
                }
            }
            else
            {
                reasons.Add($"No sustained disk-backed paging correlated with high memory was detected (Pages Input/sec P95 {pagesInputP95:F0}, Page Reads/sec P95 {pageReadsP95:F1}).");
            }

            reasons.Add($"Page Faults/sec P95 was {pageFaultsP95:F0}; this is informational because Windows counts both soft and hard faults in that counter.");
        }
        else
        {
            reasons.Add($"Windows paging telemetry was available for only {pagingCoverage:P0} of samples, so it was not used to move the trigger. Run calibration again if this persists.");
        }

        int trigger = RoundAndClamp(triggerRaw, 60, 88);
        int criticalPhysical = RoundAndClamp(Math.Max(trigger + 8.0, p99 + 3.0), 85, 96);
        int criticalCommit = RoundAndClamp(Math.Max(90.0, commitP99 + 3.0), 90, 97);

        double standardDeviation = StandardDeviation(physical);
        int cooldownSeconds = standardDeviation >= 8.0 ? 90 : 60;
        reasons.Add(standardDeviation >= 8.0
            ? $"Memory usage was volatile (σ {standardDeviation:F1}), so a 90-second cooldown is recommended to avoid repeated reactions to short spikes."
            : $"Memory usage was relatively stable (σ {standardDeviation:F1}); a 60-second cooldown is sufficient.");

        int confidence = Confidence(samples.Count, duration);
        if (!pagingTelemetryUsable)
            confidence = Math.Min(confidence, 85);

        if (duration < TimeSpan.FromMinutes(20))
            reasons.Add("Run longer than 20 minutes and exercise your normal apps/games to improve confidence.");
        else if (duration < TimeSpan.FromHours(1))
            reasons.Add("The run is usable, but a 60+ minute mixed workload gives a stronger recommendation.");
        else
            reasons.Add("The observation window is long enough to provide a strong workload-based recommendation.");

        return new CalibrationRecommendation(
            samples.Count,
            duration,
            p50,
            p95,
            p99,
            peak,
            commitP95,
            commitP99,
            minimumAvailableGb,
            trigger,
            criticalPhysical,
            criticalCommit,
            5,
            cooldownSeconds,
            confidence,
            reasons);
    }

    private static int Confidence(int sampleCount, TimeSpan duration)
    {
        double durationMinutes = Math.Max(0, duration.TotalMinutes);
        int durationScore = (int)Math.Round(Math.Clamp(durationMinutes / 60.0, 0, 1) * 65.0);
        int sampleScore = (int)Math.Round(Math.Clamp(sampleCount / 600.0, 0, 1) * 25.0);
        const int baseline = 10;
        return Math.Clamp(baseline + durationScore + sampleScore, 10, 100);
    }

    private static int RoundAndClamp(double value, int min, int max) =>
        Math.Clamp((int)Math.Round(value, MidpointRounding.AwayFromZero), min, max);

    private static double Percentile(double[] sorted, double percentile)
    {
        if (sorted.Length == 0)
            return 0;
        if (sorted.Length == 1)
            return sorted[0];

        double position = (sorted.Length - 1) * percentile;
        int lower = (int)Math.Floor(position);
        int upper = (int)Math.Ceiling(position);
        if (lower == upper)
            return sorted[lower];

        double weight = position - lower;
        return sorted[lower] + (sorted[upper] - sorted[lower]) * weight;
    }

    private static double StandardDeviation(double[] values)
    {
        if (values.Length < 2)
            return 0;
        double mean = values.Average();
        double variance = values.Sum(x => (x - mean) * (x - mean)) / values.Length;
        return Math.Sqrt(variance);
    }
}
