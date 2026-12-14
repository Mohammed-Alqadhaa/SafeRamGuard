namespace SafeRamGuard.Core.Monitoring;

public static class MemoryProjectionAnalyzer
{
    public static MemoryProjection Analyze(IReadOnlyList<MemoryHistoryPoint> samples)
    {
        if (samples.Count < 10)
            return Empty("Collecting history. SafeRamGuard needs more samples before forecasting.");

        var ordered = samples.OrderBy(x => x.Timestamp).ToArray();
        TimeSpan duration = ordered[^1].Timestamp - ordered[0].Timestamp;
        if (duration < TimeSpan.FromMinutes(10))
            return Empty("Collecting history. At least 10 minutes of observations are required.");

        var physical = Regression(ordered, x => x.PhysicalUsagePercent);
        var commit = Regression(ordered, x => x.CommitUsagePercent);
        var nonPaged = Regression(ordered, x => x.KernelNonPagedBytes / 1024d / 1024d / 1024d);

        MemoryHistoryPoint last = ordered[^1];
        bool reliable = (physical.R2 >= 0.50 && physical.Slope > 0.10) ||
                        (commit.R2 >= 0.50 && commit.Slope > 0.10) ||
                        (nonPaged.R2 >= 0.70 && nonPaged.Slope > 0.10);

        TimeSpan? to90Physical = Forecast(last.PhysicalUsagePercent, 90, physical.Slope, physical.R2);
        TimeSpan? to95Physical = Forecast(last.PhysicalUsagePercent, 95, physical.Slope, physical.R2);
        TimeSpan? to95Commit = Forecast(last.CommitUsagePercent, 95, commit.Slope, commit.R2);

        bool kernelSuspicious = duration >= TimeSpan.FromMinutes(30) && nonPaged.Slope >= 0.25 && nonPaged.R2 >= 0.70;

        string summary;
        if (kernelSuspicious)
            summary = $"Nonpaged kernel memory is growing about {nonPaged.Slope:F2} GB/hour with a consistent trend. Investigate a possible driver/kernel leak.";
        else if (to95Commit is { } commitTime && commitTime <= TimeSpan.FromHours(24))
            summary = $"At the current sustained trend, commit may reach 95% in {Format(commitTime)}.";
        else if (to90Physical is { } ramTime && ramTime <= TimeSpan.FromHours(24))
            summary = $"At the current sustained trend, physical RAM may reach 90% in {Format(ramTime)}.";
        else if (reliable)
            summary = "Memory is trending upward, but no critical threshold is projected within the next 24 hours.";
        else
            summary = "No reliable sustained upward memory trend is currently detected.";

        return new MemoryProjection(reliable, physical.Slope, commit.Slope, nonPaged.Slope, physical.R2, commit.R2, nonPaged.R2, to90Physical, to95Physical, to95Commit, kernelSuspicious, summary);
    }

    private static MemoryProjection Empty(string summary) => new(false, 0, 0, 0, 0, 0, 0, null, null, null, false, summary);

    private static TimeSpan? Forecast(double current, double target, double slopePerHour, double r2)
    {
        if (current >= target) return TimeSpan.Zero;
        if (slopePerHour <= 0.10 || r2 < 0.50) return null;
        double hours = (target - current) / slopePerHour;
        if (hours < 0 || hours > 24 * 30) return null;
        return TimeSpan.FromHours(hours);
    }

    private static (double Slope, double R2) Regression(IReadOnlyList<MemoryHistoryPoint> samples, Func<MemoryHistoryPoint, double> selector)
    {
        DateTimeOffset origin = samples[0].Timestamp;
        double[] x = samples.Select(s => (s.Timestamp - origin).TotalHours).ToArray();
        double[] y = samples.Select(selector).ToArray();
        double meanX = x.Average();
        double meanY = y.Average();
        double ssX = 0;
        double covariance = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double dx = x[i] - meanX;
            ssX += dx * dx;
            covariance += dx * (y[i] - meanY);
        }
        if (ssX <= double.Epsilon) return (0, 0);
        double slope = covariance / ssX;
        double intercept = meanY - slope * meanX;
        double ssTotal = 0;
        double ssResidual = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double predicted = intercept + slope * x[i];
            double totalError = y[i] - meanY;
            double residual = y[i] - predicted;
            ssTotal += totalError * totalError;
            ssResidual += residual * residual;
        }
        double r2 = ssTotal <= double.Epsilon ? 1.0 : Math.Clamp(1.0 - ssResidual / ssTotal, 0.0, 1.0);
        return (slope, r2);
    }

    private static string Format(TimeSpan value)
    {
        if (value <= TimeSpan.Zero) return "now";
        if (value.TotalHours >= 1) return $"{(int)value.TotalHours}h {value.Minutes}m";
        return $"{Math.Max(1, value.Minutes)}m";
    }
}
