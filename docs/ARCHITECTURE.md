# Architecture

SafeRamGuard is split into three production layers plus tests.

## SafeRamGuard.Core

Platform-independent models and decision logic:

- physical/commit pressure and root-cause classification;
- Analyze My PC calibration and recommendation confidence;
- session and persistent process-growth analysis;
- 72-hour memory forecasting and nonpaged-pool growth suspicion;
- remediation planning and process candidate protection;
- cleanup effectiveness scoring and exponential backoff.

Core logic does not perform Windows actions directly, which keeps decision rules deterministic and unit-testable.

## SafeRamGuard.Diagnostics

Windows-specific data collection and local persistence:

- `GetPerformanceInfo`-based physical/commit/cache/kernel memory sampling;
- per-process private/working-set snapshots;
- current foreground process lookup;
- guarded `EmptyWorkingSet` execution;
- JSONL incident storage;
- persistent 72-hour system-memory history;
- persistent top process-group history.

## SafeRamGuard.App

WPF desktop application and user integration:

- simplified Home / Analyze My PC / History / Settings tabs;
- local settings persistence;
- current-user Start with Windows registration;
- notification-area/tray mode;
- protected-app management;
- runtime SHA-256 artifact verification;
- background process-history collection.

Windows Forms is enabled only to use the notification-area icon/context menu while the primary application remains WPF.

## SafeRamGuard.Tests

Deterministic MSTest coverage for calibration, root-cause findings, leak suspicion, remediation refusal/protection, cleanup effectiveness, forecasting, and persistent process-growth scoring.

## Design rule

SafeRamGuard follows:

> **Detect → Explain → Remediate → Measure**

A high RAM percentage alone is not proof that cleanup is useful. Commit pressure, kernel pools, process-private memory, persistent history, and remediation effectiveness are evaluated before repeated actions.

## Sampling and retention

- Physical/commit/kernel summary displayed: approximately once per second.
- Per-process snapshot for live UI/root cause: approximately every 5 seconds.
- System history persisted: every 30 seconds.
- Top process-group history persisted: once per minute.
- Persistent history window: up to 72 hours.

The stores are newline-delimited JSON so partial data remains inspectable and machine-readable without requiring an external database.

## Forecasting

Time-to-pressure is not a simple extrapolation of two points. The analyzer requires a minimum sample count/duration, positive sustained slope, and minimum regression quality (R²) before it returns a forecast.

Nonpaged-pool growth is treated similarly: a single large value can create a root-cause finding, but a stronger possible driver/kernel-leak suspicion requires sustained growth across time.

## Remediation boundary

Decision and execution remain separate.

The current executor only performs a gentle working-set trim on planner-approved background processes. The planner can return `DiagnoseOnly` when the evidence says trimming is the wrong layer.

SafeRamGuard currently does not terminate applications automatically, modify page-file settings, disable security controls, install drivers/services, delete user data, or fetch executable cleanup content.

## Background operation

When the user enables close-to-tray, closing the main window hides it while monitoring continues. Start with Windows uses the current executable path and launches with `--background`, causing the app to initialize monitoring and hide to tray.

Because startup points to the current path, users should extract the release into a permanent directory before enabling it.
