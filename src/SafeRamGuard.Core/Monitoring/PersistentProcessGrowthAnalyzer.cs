namespace SafeRamGuard.Core.Monitoring;

public static class PersistentProcessGrowthAnalyzer
{
    public static IReadOnlyList<ProcessGrowthFinding> Analyze(IReadOnlyList<ProcessGroupHistoryPoint> points)
    {
        var findings = new List<ProcessGrowthFinding>();

        foreach (var group in points.GroupBy(x => x.ProcessName, StringComparer.OrdinalIgnoreCase))
        {
            var samples = group.OrderBy(x => x.Timestamp).ToArray();
            if (samples.Length < 5) continue;

            TimeSpan duration = samples[^1].Timestamp - samples[0].Timestamp;
            if (duration < TimeSpan.FromMinutes(10) || duration.TotalHours <= 0) continue;

            var regression = Regression(samples);
            double firstGb = ToGb(samples[0].PrivateBytes);
            double currentGb = ToGb(samples[^1].PrivateBytes);
            double netGrowth = currentGb - firstGb;

            int score = 0;
            if (duration >= TimeSpan.FromMinutes(30)) score += 10;
            if (duration >= TimeSpan.FromHours(2)) score += 10;
            if (samples.Length >= 12) score += 5;
            if (netGrowth >= 0.5) score += 15;
            if (netGrowth >= 1.5) score += 15;
            if (netGrowth >= 4.0) score += 10;
            if (regression.Slope >= 0.10) score += 10;
            if (regression.Slope >= 0.50) score += 10;
            if (regression.R2 >= 0.70) score += 10;
            if (regression.R2 >= 0.90) score += 5;
            if (currentGb >= 4.0) score += 5;
            if (regression.Slope <= 0 || netGrowth <= 0) score = Math.Min(score, 15);
            if (duration < TimeSpan.FromMinutes(30)) score = Math.Min(score, 45);
            score = Math.Clamp(score, 0, 100);

            string level = score switch
            {
                >= 75 => "High",
                >= 50 => "Medium",
                >= 25 => "Low",
                _ => "None"
            };

            string explanation = score >= 50
                ? $"Private memory grew {netGrowth:F2} GB at about {regression.Slope:F2} GB/hour with trend consistency R² {regression.R2:F2}. This is a suspicion signal, not proof of a leak."
                : $"Observed growth is {netGrowth:+0.00;-0.00;0.00} GB over {duration.TotalHours:F1} hours; evidence is not strong enough to call it abnormal.";

            findings.Add(new ProcessGrowthFinding(group.Key, samples.Length, duration, firstGb, currentGb, netGrowth, regression.Slope, regression.R2, score, level, explanation));
        }

        return findings
            .OrderByDescending(x => x.SuspicionScore)
            .ThenByDescending(x => x.GrowthGbPerHour)
            .ToArray();
    }

    private static (double Slope, double R2) Regression(IReadOnlyList<ProcessGroupHistoryPoint> samples)
    {
        DateTimeOffset origin = samples[0].Timestamp;
        double[] x = samples.Select(s => (s.Timestamp - origin).TotalHours).ToArray();
        double[] y = samples.Select(s => ToGb(s.PrivateBytes)).ToArray();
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

    private static double ToGb(ulong bytes) => bytes / 1024d / 1024d / 1024d;
}
