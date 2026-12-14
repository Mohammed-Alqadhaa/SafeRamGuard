# Analyze My PC calibration

SafeRamGuard does not assume that a fixed RAM percentage is appropriate for every PC.

## What the calibration measures

During a user-controlled run, SafeRamGuard records memory snapshots and derives:

- P50 (median) physical usage;
- P95 normal high-load physical usage;
- P99 tail usage;
- observed physical peak;
- P95/P99 commit pressure;
- minimum observed available RAM;
- workload volatility (standard deviation);
- Windows `Pages Input/sec`;
- Windows `Page Reads/sec`;
- Windows `Page Faults/sec` for context;
- run duration and sample count.

The paging counters are collected through the documented Windows Performance Data Helper (PDH) API using English counter paths, avoiding a dependency on localized Performance Monitor counter names.

## Recommendation method

The initial remediation trigger is placed **above measured P95 workload behavior** with a headroom margin that decreases as the workload approaches saturation. The recommendation is bounded to prevent absurd values.

Other evidence can move the trigger **earlier**, not later:

- Elevated commit P95 moves the physical trigger earlier because commit exhaustion can happen before an arbitrary physical-RAM threshold looks critical.
- Sustained disk-backed paging can move the trigger earlier when the paging is correlated with elevated RAM/commit pressure.

Paging logic deliberately avoids reacting to one application-launch burst. A paging-pressure region must contain both meaningful Pages Input/sec and Page Reads/sec, must occur with elevated memory/commit, and must persist across a minimum fraction/number of samples. When that evidence exists, the recommendation is placed before the observed paging region.

`Page Faults/sec` is reported as context but is not used alone to move the trigger because that Windows counter includes soft faults that do not necessarily require disk I/O.

Critical physical and commit levels are derived separately. Cooldown increases for volatile workloads to reduce repeated reactions to temporary spikes.

## Confidence

The result includes a confidence score based primarily on observation duration and sample count. A short run is intentionally low-confidence.

If paging telemetry is unavailable for most of the run, SafeRamGuard does not pretend it observed paging behavior: it omits paging from the decision, explains the missing signal, and caps maximum confidence for that run.

A representative workload matters as much as time. The user should exercise normal apps, games, emulators, browser activity, and other common heavy workloads during calibration.

## What RAM speed does and does not mean

Memory capacity and configured speed are useful hardware context, but RAM MHz/MT/s is **not** treated as a direct reason to choose a higher or lower utilization threshold.

A fast DDR5 kit can still run out of capacity, and a slower kit can still have healthy memory pressure. Threshold selection therefore remains driven by measured workload distribution, commit headroom, and actual paging/pressure behavior rather than a made-up RAM-speed multiplier.

## Remaining interpretation limits

Paging counters show disk-backed memory activity, not user-perceived latency by themselves. SafeRamGuard uses them as one pressure signal among several and does not claim that every page-in is harmful.

Likewise, calibration is a recommendation, not an immutable rule. A later representative run can produce a different recommendation if the user's workload changes.
