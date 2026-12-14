# Safe auto-remediation

SafeRamGuard deliberately separates **decision** from **execution**.

## Current action

The current remediation action is a gentle Windows working-set trim (`EmptyWorkingSet`) applied only to selected background processes.

It does **not**:

- terminate the process;
- reduce the process's committed private allocation;
- edit the page file;
- purge user files;
- disable Windows security.

That distinction matters: trimming can make physical pages reclaimable, but an active application can fault them back into RAM. SafeRamGuard therefore re-measures memory after the action and tracks whether cleanup is actually useful.

## Protected by default

The planner excludes:

- the current foreground process;
- every sampled process with the same process name as the active foreground process, protecting multi-process games/apps as a group;
- SafeRamGuard itself;
- process IDs 0–4;
- core Windows/session/security processes such as System, Registry, Memory Compression, csrss, wininit, winlogon, services, lsass, svchost, dwm, explorer, and Microsoft Defender;
- process names the user explicitly protects in Settings;
- working sets smaller than the configured eligibility minimum.

## When SafeRamGuard refuses to clean

Automatic working-set trimming is suppressed when:

- commit is at the configured critical level;
- physical RAM is below its trigger and only commit is elevated;
- elevated kernel/nonpaged-pool usage is a significant root-cause finding;
- a large high-severity commit gap suggests allocations outside ordinary process-private memory;
- cooldown/backoff is active;
- no safe background candidates remain after protection filters.

In these cases the correct behavior is **DiagnoseOnly**, not pretending that lowering a physical RAM percentage fixed the root cause.

## Editable threshold

The starter policy shows 70% physical RAM because that was the original requested default. It is **not universal**.

`Analyze My PC` can replace it with a workload-derived recommendation based on actual observations. The user can then override it manually if desired.

Auto-remediation is disabled by default until the user enables Automatic protection.

## Effectiveness and backoff

After a remediation pass, SafeRamGuard captures another memory snapshot and records:

- before/after physical RAM percentage;
- immediate working-set reduction reported by eligible processes;
- number of successful trims.

Repeated low-effectiveness passes increase the cooldown multiplier:

`x1 → x2 → x4 → x8`

This prevents the tool from repeatedly disturbing workloads when working-set trimming is not solving the pressure.

## Game / active-app behavior

SafeRamGuard does not try to guess every game executable from a hard-coded list. Instead it applies a more general safety rule: the active foreground process and all sampled sibling processes with the same process name are protected automatically.

Users can add additional executables to **Protected apps** for tools that should never be trimmed even while in the background.

This provides a deterministic protection baseline without pretending that foreground detection alone proves an application is in a loading screen, menu, match, render, or idle state.

## Future privileged actions

If a future feature genuinely needs administrator privileges, it should use a narrow privileged broker/service with explicit validated commands. The entire WPF UI should not be elevated by default.
