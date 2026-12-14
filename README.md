# SafeRamGuard

**Windows Memory Intelligence & Safe Auto-Remediation**

SafeRamGuard is a Windows memory-health utility built around one rule: **detect and explain memory pressure before trying to clean it**.

Traditional RAM cleaners often react to a percentage. SafeRamGuard distinguishes physical RAM pressure from commit pressure, cache, kernel pools, process growth, and conditions where working-set trimming would be the wrong fix.

> Status: release candidate. Core monitoring, diagnostics, calibration, guarded remediation, 72-hour history, tray/startup behavior, local incident logs, and CI packaging are implemented. Hardware-specific validation is still expected before calling a build stable.

## Highlights

- **Simple Home screen** — health, RAM, commit, forecast, top consumers, Automatic protection, and Safe Clean Now.
- **Analyze My PC** — records a representative workload and recommends thresholds from measured P50/P95/P99/peak RAM, commit pressure, sample count, duration, and volatility.
- **Root-cause analysis** — distinguishes physical pressure, commit pressure, dominant processes, kernel/nonpaged-pool pressure, and unexplained commit.
- **Guarded auto-remediation** — optional background working-set trimming only when the decision engine considers it appropriate.
- **Active-app protection** — protects the foreground process and sibling processes with the same process name; Windows-critical processes are protected as well.
- **Protected-app list** — users can explicitly protect additional process names.
- **Cleanup effectiveness + backoff** — measures before/after results and increases cooldown x1/x2/x4/x8 when repeated cleanup is ineffective.
- **72-hour system history** — persistent local RAM, commit, and nonpaged-pool trends.
- **Time-to-pressure forecasting** — only shown when regression quality and sustained growth are strong enough to support a forecast.
- **Kernel/driver suspicion** — sustained nonpaged-pool growth can be flagged for investigation; a single large snapshot is never called a driver leak.
- **Persistent process growth history** — stores the top process groups once per minute and scores sustained private-memory growth across SafeRamGuard restarts.
- **Incident history** — local JSONL events explain what happened while the PC was unattended.
- **Tray + Start with Windows** — keeps monitoring unobtrusively in the background using the current-user startup entry; no administrator rights are required for startup registration.
- **Local build integrity check** — verifies `SafeRamGuard.exe` against the adjacent `SHA256SUMS.txt` when the CI artifact is used.
- **No telemetry** — production code does not upload memory history, process history, settings, or incident logs.

## Safety model

SafeRamGuard intentionally does **not** treat all high-memory states as cleanup problems.

It suppresses automatic working-set trimming when, for example:

- commit usage is critical;
- commit is high while physical RAM is below the cleanup trigger;
- elevated kernel/nonpaged-pool usage is part of the pressure;
- a large unexplained commit gap suggests the pressure is not ordinary process working sets;
- no eligible background processes remain after foreground/system/user protections;
- cleanup is still inside its cooldown/backoff window.

The current remediation action does not terminate processes, edit the page file, disable Windows security, purge files, or download cleanup utilities.

## Easy workflow

1. Open **Home** and leave Automatic protection off while you inspect the current state.
2. Open **Analyze My PC**, click **Start analysis**, then use your normal apps/games/workload.
3. Click **Stop & calculate** and review the confidence score and recommendation.
4. Click **Use recommendation**.
5. Enable **Automatic protection** if you want SafeRamGuard to act automatically.
6. Keep **Start with Windows** and **close to tray** enabled for unattended monitoring.

See [User Guide](docs/USER_GUIDE.md).

## Project layout

```text
src/
  SafeRamGuard.Core/         Models, calibration, analysis, forecasting and policy
  SafeRamGuard.Diagnostics/  Windows collectors and local persistent stores
  SafeRamGuard.App/          WPF desktop application, tray, settings and startup
tests/
  SafeRamGuard.Tests/        Deterministic unit tests
docs/
  ARCHITECTURE.md
  CALIBRATION.md
  LOGGING.md
  REMEDIATION.md
  SECURITY.md
  USER_GUIDE.md
  PORTFOLIO_CASE_STUDY.md
```

## Build and test

Requirements: Windows and .NET 10 SDK.

```powershell
dotnet test tests/SafeRamGuard.Tests/SafeRamGuard.Tests.csproj --configuration Release
dotnet publish src/SafeRamGuard.App/SafeRamGuard.App.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=None --output artifacts/win-x64
```

GitHub Actions performs the same test/publish flow and uploads a self-contained Windows x64 artifact with `SHA256SUMS.txt`.

## Accuracy philosophy

A large allocation is not automatically a memory leak. SafeRamGuard uses observation duration, sample count, net growth, growth rate, direction/trend consistency, and regression quality. Short observations have intentionally limited confidence.

Forecasting follows the same principle: the UI only predicts time-to-pressure when sustained positive growth and regression quality meet minimum evidence thresholds.

Calibration recommendations are based on measured workload behavior. RAM clock speed may be recorded as device context in the future, but it is not used as a fake multiplier for a cleanup threshold; memory capacity, workload distribution, commit headroom, paging behavior, and observed pressure matter more.

## Local data

SafeRamGuard stores data under `%LOCALAPPDATA%\SafeRamGuard`:

- `settings.json` — user settings;
- `logs\events-YYYYMMDD.jsonl` — incident events;
- `history\memory.jsonl` — system memory history;
- `history\processes.jsonl` — top process-group history.

No application telemetry is sent by production code.

## Security and signing

CI artifacts include SHA-256 verification. Release signing is intentionally separate because trustworthy Authenticode signing requires a protected code-signing certificate/private key. Do not add a private signing key to the repository.

Until an Authenticode certificate is configured, Windows SmartScreen may warn about a new/unsigned build even when its checksum is correct.

See [Security](docs/SECURITY.md).

## License

MIT License.
