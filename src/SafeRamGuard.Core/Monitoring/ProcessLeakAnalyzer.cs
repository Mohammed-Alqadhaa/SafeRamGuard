using SafeRamGuard.Core.Processes;

namespace SafeRamGuard.Core.Monitoring;

public static class ProcessLeakAnalyzer
{
    public static ProcessLeakAssessment Analyze(IReadOnlyList<ProcessMemorySnapshot> samples)
    {
        if (samples.Count == 0)
            throw new ArgumentException("At least one sample is required.", nameof(samples));

        var ordered = samples.OrderBy(x => x.Timestamp).ToArray();
        var first = ordered[0];
        var last = ordered[^1];
        TimeSpan duration = last.Timestamp - first.Timestamp;
        double currentGb = ToGb(last.PrivateBytes);
        double netGrowthGb = SignedGb(last.PrivateBytes, first.PrivateBytes);
        var regression = CalculateRegression(ordered);

        int positiveSteps = 0;
        int meaningfulSteps = 0;
        const long meaningfulDeltaBytes = 16L * 1024 * 1024;

        for (int i = 1; i < ordered.Length; i++)
        {
            long delta = SignedDelta(ordered[i].PrivateBytes, ordered[i - 1].PrivateBytes);
            if (Math.Abs(delta) < meaningfulDeltaBytes)
                continue;

            meaningfulSteps++;
            if (delta > 0)
                positiveSteps++;
        }

        double positiveStepRatio = meaningfulSteps == 0 ? 0 : (double)positiveSteps / meaningfulSteps;
        int score = 0;
        var reasons = new List<string>();

        if (ordered.Length >= 6) score += 5;
        if (ordered.Length >= 12) score += 5;
        if (duration >= TimeSpan.FromMinutes(10)) score += 5;
        if (duration >= TimeSpan.FromMinutes(30)) score += 10;
        if (duration >= TimeSpan.FromHours(2)) score += 10;

        if (netGrowthGb >= 0.5)
        {
            score += 10;
            reasons.Add($"Private memory grew by {netGrowthGb:F2} GB.");
        }
        if (netGrowthGb >= 1.5) score += 10;
        if (netGrowthGb >= 4.0) score += 10;

        if (regression.SlopeGbPerHour >= 0.10)
        {
            score += 5;
            reasons.Add($"Sustained trend is +{regression.SlopeGbPerHour:F2} GB/hour.");
        }
        if (regression.SlopeGbPerHour >= 0.50) score += 10;
        if (regression.SlopeGbPerHour >= 1.50) score += 10;

        if (positiveStepRatio >= 0.70)
        {
            score += 10;
            reasons.Add($"{positiveStepRatio:P0} of meaningful memory changes were upward.");
        }
        if (positiveStepRatio >= 0.90) score += 5;

        if (regression.R2 >= 0.70)
        {
            score += 10;
            reasons.Add($"Growth trend consistency is high (R² {regression.R2:F2}).");
        }
        if (regression.R2 >= 0.90) score += 5;
        if (currentGb >= 4.0) score += 5;
        if (currentGb >= 10.0) score += 5;

        if (netGrowthGb <= 0 || regression.SlopeGbPerHour <= 0)
        {
            score = Math.Min(score, 15);
            reasons.Clear();
            reasons.Add("No sustained positive private-memory growth was observed.");
        }

        if (duration < TimeSpan.FromMinutes(10)) score = Math.Min(score, 35);
        if (duration < TimeSpan.FromMinutes(30)) score = Math.Min(score, 55);
        score = Math.Clamp(score, 0, 100);

        LeakSuspicionLevel level = score switch
        {
            >= 75 => LeakSuspicionLevel.High,
            >= 50 => LeakSuspicionLevel.Medium,
            >= 25 => LeakSuspicionLevel.Low,
            _ => LeakSuspicionLevel.None
        };

        if (reasons.Count == 0)
            reasons.Add("Insufficient evidence of sustained abnormal growth.");

        return new ProcessLeakAssessment(
            last.ProcessId,
            last.ProcessName,
            last.ProcessStartTime,
            ordered.Length,
            duration,
            currentGb,
            netGrowthGb,
            regression.SlopeGbPerHour,
            regression.R2,
            positiveStepRatio,
            score,
            level,
            reasons);
    }

    private static (double SlopeGbPerHour, double R2) CalculateRegression(IReadOnlyList<ProcessMemorySnapshot> samples)
    {
        if (samples.Count < 2)
            return (0, 0);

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

        if (ssX <= double.Epsilon)
            return (0, 0);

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

        double r2 = ssTotal <= double.Epsilon ? 1.0 : Math.Clamp(1.0 - (ssResidual / ssTotal), 0.0, 1.0);
        return (slope, r2);
    }

    private static double ToGb(ulong bytes) => bytes / 1024d / 1024d / 1024d;
    private static double SignedGb(ulong newer, ulong older) => SignedDelta(newer, older) / 1024d / 1024d / 1024d;

    private static long SignedDelta(ulong newer, ulong older)
    {
        if (newer >= older)
        {
            ulong delta = newer - older;
            return delta > long.MaxValue ? long.MaxValue : (long)delta;
        }

        ulong deltaDown = older - newer;
        return deltaDown > (ulong)long.MaxValue ? long.MinValue : -(long)deltaDown;
    }
}
