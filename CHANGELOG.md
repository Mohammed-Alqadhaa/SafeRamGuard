# Changelog

All notable SafeRamGuard changes are documented here.

## [1.0.0-rc.1] - 2026-08-26

### Added

- Accurate Windows physical RAM, available RAM, commit, cache, paged-pool, and nonpaged-pool sampling.
- PDH-based `Pages Input/sec`, `Page Reads/sec`, and `Page Faults/sec` telemetry.
- Root-cause findings that distinguish physical pressure, commit pressure, process-private memory, kernel pool, and unexplained commit.
- Per-process and persistent process-group memory-growth analysis with evidence-based suspicion scores.
- `Analyze My PC` calibration using workload percentiles, commit pressure, volatility, duration/sample confidence, and sustained disk-backed paging evidence.
- Guarded automatic working-set remediation with configurable policy.
- Foreground process and same-name active-app group protection.
- Built-in Windows critical-process protection and user-defined protected apps.
- Before/after cleanup effectiveness measurement and x1/x2/x4/x8 cooldown backoff.
- Persistent 72-hour RAM/commit/nonpaged-pool history and time-to-pressure forecasting.
- Persistent top-process history across SafeRamGuard restarts.
- Local JSONL incident timeline.
- Four-tab simplified UI: Home, Analyze My PC, History, Settings.
- Notification-area tray mode and current-user Start with Windows integration.
- Local JSON settings persistence.
- Runtime SHA-256 comparison against CI `SHA256SUMS.txt`.
- GitHub Actions Windows CI for tests, self-contained x64 single-file publish, checksum generation, and artifacts.
- Tag-triggered GitHub Release workflow.
- Architecture, calibration, remediation, logging, security, user-guide, and portfolio documentation.

### Safety behavior

- Automatic protection is off by default.
- Automatic process termination is not implemented.
- SafeRamGuard suppresses working-set trimming for critical commit and relevant kernel/unexplained-commit conditions.
- Active applications and protected process groups are excluded from cleanup.
- No production telemetry or in-app network updater.

### Release candidate note

The implementation is feature-complete for the initial release scope and passes automated Windows CI before merge. Final stable `1.0.0` promotion should follow real Windows 11 smoke testing of the release artifact, including Task Manager telemetry comparison, calibration, tray/startup, and genuine memory-pressure behavior.
