# SafeRamGuard — Portfolio Case Study

## Project summary

**SafeRamGuard** is a Windows desktop utility for memory monitoring, root-cause diagnostics, evidence-based leak suspicion, workload calibration, and guarded automatic remediation.

The project started from a practical problem: a Windows PC can remain powered on for one or more days and eventually reach extremely high memory pressure. A traditional RAM-cleaner approach can make the percentage look lower temporarily without explaining whether the actual problem is a process, commit exhaustion, a kernel/driver allocation, cache, or a workload that legitimately needs the memory.

SafeRamGuard was designed around a different workflow:

> **Detect → Explain → Remediate → Measure**

## Problem

A simplistic memory optimizer typically has one control loop:

`RAM percentage crosses threshold → clean memory`

That model has several weaknesses:

- physical RAM percentage does not describe commit pressure;
- working-set trimming does not reduce a process's committed private allocation;
- kernel/nonpaged-pool growth cannot be fixed by trimming ordinary application working sets;
- cleaning an active game or interactive application can trade a lower RAM number for page faults and stutter;
- repeatedly running an ineffective cleanup can create unnecessary performance disruption;
- a single large process allocation is not enough evidence to call something a memory leak;
- one fixed threshold cannot fit every real workload.

## Design goals

SafeRamGuard was built to:

1. measure Windows memory state accurately;
2. explain the likely layer causing pressure;
3. refuse the wrong remediation when evidence points elsewhere;
4. protect active and critical processes;
5. learn a recommended policy from the user's real workload;
6. keep enough local history to investigate unattended 24–72 hour sessions;
7. prove whether a cleanup helped by measuring before and after;
8. remain local-first, transparent, and testable.

## Architecture

The application is split into clear layers:

- **SafeRamGuard.Core** — platform-independent models and decision logic: root-cause classification, calibration, process-growth analysis, forecasting, remediation policy, and effectiveness/backoff.
- **SafeRamGuard.Diagnostics** — Windows-specific collectors and local stores: physical/commit/kernel memory sampling, process snapshots, foreground process detection, working-set trimming, incident logs, and 72-hour history.
- **SafeRamGuard.App** — WPF desktop UX, tray behavior, startup registration, settings persistence, calibration flow, and build-integrity display.
- **SafeRamGuard.Tests** — deterministic MSTest coverage for decision logic and edge cases.

## Technical highlights

### Accurate Windows memory telemetry

SafeRamGuard samples physical RAM, available memory, commit usage/limit, system cache, paged pool, and nonpaged pool. The project explicitly distinguishes **physical pressure** from **commit pressure**.

### Root-cause analysis

The analyzer can produce separate findings for:

- physical-memory pressure;
- commit pressure;
- a dominant process group;
- elevated kernel/nonpaged-pool usage;
- commit that is not explained by the process private-byte totals SafeRamGuard can observe.

The language is intentionally conservative: an unexplained gap or elevated kernel pool is a diagnostic signal, not automatic proof of a leak.

### Evidence-based process leak suspicion

Process growth is analyzed using multiple signals instead of one snapshot:

- observation duration;
- sample count;
- net private-memory growth;
- GB/hour trend;
- regression quality (R²);
- current allocation size.

Short observations have intentionally capped confidence. Persistent process-group history survives SafeRamGuard restarts and can cover up to 72 hours.

### Analyze My PC calibration

The user can run a representative workload while SafeRamGuard samples the system. Calibration derives recommended settings from measured P50/P95/P99/peak RAM, commit pressure, duration, sample count, and volatility.

The project deliberately avoids fake rules such as “32 GB RAM means 70%” or using RAM clock speed as a made-up threshold multiplier.

### Guarded auto-remediation

The initial remediation action is a gentle background working-set trim. The planner can refuse to run it when it is unlikely to solve the real pressure.

Protected categories include:

- the current foreground process;
- sibling processes with the same active process name;
- Windows-critical processes;
- SafeRamGuard itself;
- user-configured protected process names.

Automatic process termination is intentionally outside the current safety model.

### Cleanup effectiveness and backoff

Every cleanup is measured. SafeRamGuard records the RAM state before and after the action plus immediate working-set reduction.

Repeated low-value cleanup increases the cooldown multiplier:

`x1 → x2 → x4 → x8`

This prevents a runaway optimizer loop from repeatedly disturbing the workload when trimming is not solving the problem.

### 72-hour incident and trend history

SafeRamGuard stores local JSONL history for:

- system RAM/commit/nonpaged-pool trends;
- top process-group memory usage;
- meaningful incidents and remediation decisions.

Forecasts such as time-to-90%-RAM or time-to-95%-commit are only shown when sustained positive growth and regression quality meet minimum evidence thresholds.

### Security and privacy

Production code is local-first:

- no telemetry upload;
- no account requirement;
- no third-party cleaner download;
- no instruction to disable Defender;
- per-user Windows startup registration;
- CI artifacts include a SHA-256 checksum;
- the app verifies the adjacent checksum at runtime when available.

Authenticode signing is intentionally treated as a separate production concern because a trustworthy signing private key must not be committed to source control.

## Engineering workflow

The repository uses GitHub pull requests and Windows GitHub Actions. CI:

1. checks out the repository;
2. installs/uses .NET 10;
3. runs automated tests;
4. publishes a self-contained Windows x64 single-file build;
5. generates `SHA256SUMS.txt`;
6. uploads the build artifact.

A failed build is treated as a defect to diagnose rather than bypass. For example, enabling Windows Forms for the tray initially introduced an `Application` type ambiguity with WPF; CI exposed the issue and the WPF application type was explicitly qualified.

## User-experience redesign

The early development UI exposed almost every metric and control on one long screen. The later UX redesign moved the application to four simple tabs:

- **Home** — health, protection, RAM, commit, forecast, top consumers;
- **Analyze My PC** — guided calibration;
- **History** — 72-hour trends, process growth, incidents;
- **Settings** — startup, tray, policy, protected apps, integrity.

Advanced Windows memory details are hidden behind an expander so a normal user can operate the tool without understanding paged pool or commit accounting.

## Testing strategy

Automated tests cover examples such as:

- stable processes not being classified as high-confidence leaks;
- sustained large private-memory growth receiving high suspicion;
- short observation windows having capped confidence;
- falling memory not being classified as a leak;
- critical commit pressure being recognized separately;
- kernel-pool pressure not being called a proven driver leak from one snapshot;
- stable memory not generating a time-to-pressure forecast;
- sustained RAM growth producing a forecast;
- sustained nonpaged-pool growth generating a kernel/driver suspicion signal;
- foreground applications and same-name sibling processes being protected from remediation;
- cooldown/backoff preventing repeated trims.

## Current validation status

The codebase is designed to pass automated Windows CI before merge. Final hardware validation should still confirm the user-facing behavior on a real Windows 11 system, including:

- comparing memory readings with Task Manager;
- testing calibration with a representative workload;
- verifying tray/startup behavior;
- observing cleanup effectiveness on genuine memory pressure;
- collecting a 24–72 hour unattended-session dataset.

**Do not invent benchmark results.** Screenshots and quantitative before/after results should be added to the portfolio only after real-device validation.

## CV-ready description

**SafeRamGuard — Windows Memory Intelligence & Auto-Remediation Utility**  
Developed a .NET/WPF Windows utility that monitors physical and committed memory, analyzes process and kernel memory trends, calibrates workload-specific thresholds, and performs guarded background remediation with active-process protection and measured effectiveness/backoff. Implemented 72-hour local diagnostic history, evidence-based memory-leak suspicion, Windows startup/tray integration, automated MSTest coverage, and GitHub Actions CI for self-contained Windows builds with SHA-256 verification.

## Short CV bullets

- Built a Windows memory-monitoring and diagnostics utility in **C#/.NET 10 + WPF** using Windows memory/process telemetry.
- Designed an explainable remediation policy that distinguishes physical RAM pressure from commit and kernel-pool conditions before acting.
- Implemented workload calibration, 72-hour process/memory trend analysis, leak-suspicion scoring, time-to-pressure forecasting, and cleanup effectiveness backoff.
- Added GitHub Actions CI, automated tests, portable self-contained Windows builds, local JSONL diagnostics, startup/tray support, and SHA-256 artifact verification.

## Interview discussion points

Useful technical topics to explain in an interview:

- why “free RAM” is not automatically better;
- the difference between working set, private memory, physical RAM, and commit;
- why working-set trimming cannot repair a true committed-memory leak;
- how regression/R² and observation duration reduce false-positive leak claims;
- why foreground process-group protection matters for games and interactive apps;
- why automatic remediation needs cooldown, effectiveness measurement, and refusal paths;
- why code signing and file hashing solve different trust problems;
- how CI caught cross-framework namespace ambiguity after adding tray support.

## Next evidence to add after real-device testing

- Home-screen screenshot;
- Analyze My PC recommendation screenshot;
- Task Manager comparison screenshot;
- a real 24–72 hour history example;
- one genuine memory-growth investigation;
- measured before/after cleanup case where remediation was appropriate;
- measured case where SafeRamGuard correctly refused cleanup because the pressure was commit/kernel related.
