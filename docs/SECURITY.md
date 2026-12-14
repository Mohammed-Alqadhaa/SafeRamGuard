# Security and privacy

SafeRamGuard is designed as a local-first Windows diagnostic and remediation utility.

## Current security properties

- No application telemetry.
- No network calls in production code.
- No automatic process termination.
- No request to disable Microsoft Defender or create antivirus exclusions.
- No page-file modification, file cleanup, driver installation, or downloaded cleanup executable.
- User settings and history remain under `%LOCALAPPDATA%\SafeRamGuard`.
- Start-with-Windows uses the current user's `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` entry and does not require administrator privileges.
- The current remediation action uses a guarded background `EmptyWorkingSet` operation; it is allowed only after the policy engine approves candidates.
- Foreground process IDs, sibling processes sharing the active process name, Windows-critical processes, SafeRamGuard itself, and explicit user-protected names are excluded from remediation.
- Critical commit and relevant kernel/nonpaged-pool findings cause remediation refusal rather than blind cleanup.
- Every meaningful remediation/pressure decision is written to a local JSONL incident history.
- GitHub Actions creates self-contained Windows builds and generates `SHA256SUMS.txt`.
- The app can calculate the running executable SHA-256 and compare it with the adjacent CI checksum.

## Local data

Default locations:

```text
%LOCALAPPDATA%\SafeRamGuard\settings.json
%LOCALAPPDATA%\SafeRamGuard\logs\events-YYYYMMDD.jsonl
%LOCALAPPDATA%\SafeRamGuard\history\memory.jsonl
%LOCALAPPDATA%\SafeRamGuard\history\processes.jsonl
```

These files can contain process names and local memory measurements. SafeRamGuard does not upload them.

## Hashing vs. code signing

SHA-256 and Authenticode solve different problems.

- **SHA-256 artifact verification** checks that `SafeRamGuard.exe` matches the checksum shipped with that build artifact.
- **Authenticode signing** establishes a cryptographic publisher identity trusted by Windows when the certificate chain is trusted.

A signing private key must never be committed to the repository. Until a trusted signing certificate is configured through a protected release environment, a valid SafeRamGuard build may still receive a Windows SmartScreen warning because it is unsigned or has low reputation.

## Privilege model

The current feature set intentionally avoids actions that require a permanent elevated service. This reduces attack surface. If future remediation capabilities genuinely require elevation, they should be implemented through a narrow privileged broker/service with explicit command validation rather than running the entire UI as administrator.

## Integrity limitations

An adjacent checksum is useful for detecting an altered or mismatched executable, but it cannot defend against an attacker that has already compromised the machine and can replace both the executable and checksum file. Trusted code signing and operating-system security remain important defense layers.

## Dependency and update policy

Production application projects currently rely on the .NET/Windows platform and do not implement an in-app network updater. Release artifacts are built by GitHub Actions. Future dependency additions should be reviewed for necessity and supply-chain impact.

## Reporting vulnerabilities

Do not publish sensitive exploit details in a normal issue. Until a dedicated private security-reporting workflow is configured, open a minimal issue requesting a private contact path without including exploit details.
