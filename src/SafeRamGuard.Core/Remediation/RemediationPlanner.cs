using SafeRamGuard.Core.Memory;

namespace SafeRamGuard.Core.Remediation;

public static class RemediationPlanner
{
    private static readonly HashSet<string> BuiltInProtectedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Registry", "Memory Compression", "Idle", "Secure System",
        "smss", "csrss", "wininit", "winlogon", "services", "lsass", "svchost",
        "dwm", "explorer", "fontdrvhost", "sihost", "taskhostw", "MsMpEng"
    };

    public static RemediationDecision Plan(RemediationContext context)
    {
        MemoryPolicySettings settings = context.Settings;
        if (!settings.Enabled)
            return None("Auto-remediation is disabled.");

        int multiplier = Math.Clamp(context.BackoffMultiplier, 1, 8);
        TimeSpan effectiveCooldown = TimeSpan.FromTicks(settings.Cooldown.Ticks * multiplier);
        if (context.LastRemediationAt is not null && context.Now - context.LastRemediationAt.Value < effectiveCooldown)
        {
            TimeSpan remaining = effectiveCooldown - (context.Now - context.LastRemediationAt.Value);
            return None($"Cooldown/backoff active for another {Math.Ceiling(remaining.TotalSeconds):F0}s (x{multiplier}).");
        }

        bool physicalPressure = context.Memory.PhysicalUsagePercent >= settings.PhysicalTriggerPercent;
        bool commitPressure = context.Memory.CommitUsagePercent >= settings.CommitTriggerPercent;
        if (!physicalPressure && !commitPressure)
            return None("Memory pressure is below configured triggers.");

        bool kernelConcern = context.RootCause.Findings.Any(x => x.Kind == MemoryFindingKind.KernelPoolPressure && x.Severity >= MemoryPressureSeverity.Elevated);
        bool unattributedConcern = context.RootCause.Findings.Any(x => x.Kind == MemoryFindingKind.UnattributedCommit && x.Severity >= MemoryPressureSeverity.High);

        if (context.Memory.CommitUsagePercent >= settings.CriticalCommitPercent)
            return Diagnose("Critical commit pressure detected. Working-set trimming does not reduce committed private memory, so automatic trimming is suppressed while SafeRamGuard diagnoses the real consumer.", RemediationRiskLevel.High);

        if (kernelConcern || unattributedConcern)
            return Diagnose(kernelConcern
                ? "Memory pressure includes elevated kernel/nonpaged-pool usage. Process working-set trimming is unlikely to address the root cause."
                : "A large portion of commit is not explained by normal process private bytes. Automatic trimming is suppressed to avoid treating the wrong layer.", RemediationRiskLevel.Medium);

        if (commitPressure && !physicalPressure)
            return Diagnose("Commit pressure is elevated while physical RAM is below the cleanup trigger. Trimming working sets would not reduce commit usage.", RemediationRiskLevel.Medium);

        IReadOnlyList<ProcessTrimCandidate> candidates = SelectCandidates(context);
        if (candidates.Count == 0)
            return Diagnose("Physical memory pressure is elevated, but no safe background working sets are eligible for trimming.", RemediationRiskLevel.Low);

        bool criticalPhysical = context.Memory.PhysicalUsagePercent >= settings.CriticalPhysicalPercent;
        string summary = criticalPhysical
            ? $"Critical physical-memory pressure: gently trim up to {candidates.Count} safe background working set(s), then re-measure before any further action."
            : $"Physical-memory trigger reached: gently trim up to {candidates.Count} safe background working set(s), then re-measure effectiveness.";

        return new RemediationDecision(RemediationDecisionKind.GentleTrim, criticalPhysical ? RemediationRiskLevel.Medium : RemediationRiskLevel.Low, true, summary, candidates);
    }

    private static IReadOnlyList<ProcessTrimCandidate> SelectCandidates(RemediationContext context)
    {
        var settings = context.Settings;
        string? foregroundName = context.ForegroundProcessId is int foregroundPid
            ? context.Processes.FirstOrDefault(p => p.ProcessId == foregroundPid)?.ProcessName
            : null;

        return context.Processes
            .Where(p => p.WorkingSetBytes >= settings.MinimumWorkingSetBytes)
            .Where(p => p.PrivateBytes >= 64UL * 1024UL * 1024UL)
            .Where(p => p.ProcessId > 4)
            .Where(p => context.ForegroundProcessId != p.ProcessId)
            .Where(p => string.IsNullOrWhiteSpace(foregroundName) || !p.ProcessName.Equals(foregroundName, StringComparison.OrdinalIgnoreCase))
            .Where(p => !context.ProtectedProcessIds.Contains(p.ProcessId))
            .Where(p => !BuiltInProtectedNames.Contains(p.ProcessName))
            .Where(p => !context.ProtectedProcessNames.Contains(p.ProcessName))
            .OrderByDescending(p => p.WorkingSetBytes)
            .Take(Math.Clamp(settings.MaximumProcessesPerPass, 1, 12))
            .Select(p => new ProcessTrimCandidate(p.ProcessId, p.ProcessName, p.WorkingSetBytes, p.PrivateBytes, "Large background working set; not part of the active app and not protected."))
            .ToArray();
    }

    private static RemediationDecision None(string summary) => new(RemediationDecisionKind.None, RemediationRiskLevel.None, false, summary, Array.Empty<ProcessTrimCandidate>());
    private static RemediationDecision Diagnose(string summary, RemediationRiskLevel risk) => new(RemediationDecisionKind.DiagnoseOnly, risk, false, summary, Array.Empty<ProcessTrimCandidate>());
}
