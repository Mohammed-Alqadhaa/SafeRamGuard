# SafeRamGuard User Guide

SafeRamGuard is designed so you can use the **Home** tab without understanding Windows memory internals.

## First run

1. Extract the complete SafeRamGuard ZIP to a permanent folder before enabling **Start with Windows**.
2. Run `SafeRamGuard.exe`.
3. Leave **Automatic protection** off for the first few minutes and confirm the RAM/commit numbers look reasonable compared with Task Manager.
4. Run **Analyze My PC** before deciding on your long-term RAM trigger.

## Home

Home answers four questions:

- **Memory health** — is Windows currently healthy, elevated, high pressure, or critical?
- **RAM / Commit** — how much physical and committed memory is in use?
- **Forecast** — is there a reliable sustained growth trend that could become critical?
- **What is using memory?** — which process groups currently account for the most private memory?

### Automatic protection

When enabled, SafeRamGuard periodically evaluates memory pressure. It does **not** automatically clean just because RAM crosses one number.

The decision engine can refuse cleanup when working-set trimming would not address the real problem, including critical commit pressure or suspicious kernel/nonpaged-pool pressure.

The currently active application is protected. SafeRamGuard also protects sibling processes with the same process name, Windows-critical processes, and any app names you add in Settings.

### Safe Clean Now

`Safe Clean Now` asks the same safety planner for an immediate cleanup pass. It is not an unrestricted purge button. If no safe eligible action exists, SafeRamGuard explains why it did not act.

## Analyze My PC

Use this when you want SafeRamGuard to recommend settings for your actual workload.

1. Click **Start analysis**.
2. Open and use the applications you normally run together: browser, Discord, games, emulator, work tools, etc.
3. Click **Stop & calculate**.
4. Review the confidence score and recommendation.
5. Click **Use recommendation** to apply it.

### How long should analysis run?

There is no magic duration, because workload variety matters more than time alone.

- **10–30 minutes:** useful as a quick initial sample, normally lower confidence.
- **1–2 hours:** better when it includes a representative mix of your normal apps and heavier activity.
- **Long-term:** the History tab continues collecting evidence over up to 72 hours and is better for detecting gradual growth that a short calibration cannot see.

Calibration uses measured percentiles, peaks, commit behavior, sample count, duration, and workload volatility. It does not choose a threshold simply because the PC has 16/32/64 GB RAM, and RAM clock speed is not used as a made-up percentage multiplier.

## History

History is stored locally under `%LOCALAPPDATA%\SafeRamGuard`.

### System trend

SafeRamGuard keeps RAM, commit, and nonpaged-pool samples for up to 72 hours. A future-pressure estimate is only shown when sustained positive growth and regression quality are strong enough to make the estimate meaningful.

### Programs growing over time

SafeRamGuard stores the largest process groups once per minute and looks for sustained growth in private memory. A **suspicion score is not proof of a memory leak**. It is an evidence-based signal that a process deserves investigation.

### Recent incidents

The incident timeline records meaningful pressure transitions, planned/completed remediation, calibration completion, and cleanup actions that were deliberately suppressed.

## Settings

### Start SafeRamGuard with Windows

Registers SafeRamGuard for the current Windows user. No administrator privileges are required for the startup entry.

**Important:** move/extract SafeRamGuard to its permanent folder before enabling this option. The startup entry points to the current executable path.

### Keep running in tray

When enabled, closing the window hides SafeRamGuard to the notification area so monitoring can continue. Double-click the tray icon to reopen it. Use **Exit** from the tray menu to stop it completely.

### Memory policy

You can manually change:

- RAM trigger
- Critical RAM
- Commit warning
- Critical commit
- Cooldown

The recommended path is to use **Analyze My PC**, then adjust only if you have a specific reason.

### Protected apps

Enter process names separated by commas, for example:

`RobloxPlayerBeta, blender, MyRenderTool`

`.exe` is optional. Foreground/active-app protection is automatic even if this box is empty.

## Build integrity

Official CI artifacts contain `SafeRamGuard.exe` and `SHA256SUMS.txt`. The Settings tab calculates the executable SHA-256 and checks it against that file.

A matching SHA-256 confirms that the EXE matches the artifact checksum. It is **not a replacement for Authenticode publisher signing**. Until a trusted code-signing certificate is configured, Windows SmartScreen can still warn that a new build is unsigned or uncommon.

## Local files

SafeRamGuard production data remains local:

```text
%LOCALAPPDATA%\SafeRamGuard\settings.json
%LOCALAPPDATA%\SafeRamGuard\logs\events-YYYYMMDD.jsonl
%LOCALAPPDATA%\SafeRamGuard\history\memory.jsonl
%LOCALAPPDATA%\SafeRamGuard\history\processes.jsonl
```

SafeRamGuard does not upload these files or send application telemetry.

## What SafeRamGuard intentionally does not do

The current safety model does not:

- terminate applications automatically;
- disable Defender or other Windows security controls;
- edit the page-file configuration;
- delete user files;
- download third-party cleanup tools;
- claim that every large process is leaking;
- claim that every high RAM percentage should be reduced.

Its goal is **Detect → Explain → Remediate**, using the least disruptive action that matches the evidence.
