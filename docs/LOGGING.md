# Incident logging

SafeRamGuard keeps an append-only local incident history in newline-delimited JSON (JSONL).

Default path:

`%LOCALAPPDATA%\SafeRamGuard\logs\events-YYYYMMDD.jsonl`

No incident data is uploaded by the application.

## Event IDs

- **1001** — memory pressure state transition
- **1002** — remediation planned
- **1003** — remediation completed, including measured before/after RAM and effectiveness/backoff data
- **1101** — Analyze My PC calibration completed
- **1301** — remediation deliberately suppressed because the planner considered cleanup the wrong action

The UI shows the most recent incidents, while JSONL remains machine-readable for future reporting and portfolio/demo evidence.

## Cleanup effectiveness and backoff

After a trim, SafeRamGuard waits briefly and re-samples physical memory. It records both the measured RAM percentage drop and the immediate working-set reduction. Repeated actions that recover less than 1 percentage point of physical RAM and less than 1% of total RAM in working sets are treated as low effectiveness.

Consecutive low-effectiveness actions increase the cooldown multiplier: x1 → x2 → x4 → x8. This prevents the application from repeatedly disturbing workloads when trimming is not solving the pressure.
