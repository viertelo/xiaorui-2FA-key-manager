# Goldfish Review Resolution & Baseline Convergence (EGM Phase 5)

> **Governance Mode**: EGM Mode B — Phase 5 (Resolution & Baseline Convergence)  
> **Source Review**: [goldfish-architecture-review.md](./goldfish-architecture-review.md) (`GF-001`–`GF-014`)  
> **Status Policy**: Updated after Phase 8 (`M0` + `M1`) full build, regression (`144` checks + `jsQR`), `NuGetAudit`, `npm audit`, and `Package-Portable.ps1 -RequireNode` verification. All 14 findings are now **`Resolved`** (code implemented and verified).

---

## Resolution Ledger (`GF-001`–`GF-014`)

| Finding ID | Severity | Classification | Baseline Doc Convergence Applied (Phase 5) | Queued Implementation Action (Phase 8) | Target Milestone |
| :--- | :---: | :---: | :--- | :--- | :---: |
| `GF-001` | **Critical** | `Resolved` | Updated `ADR-001` & `system-architecture.md` §2.2 with `CopyKey()` per-op clone (`finally` zero) and atomic `TrySetKey()` inside `_keyLock`. | Implement `CopyKey()` / `TrySetKey()` in `VaultService.cs` + concurrency race tests. | `M0` |
| `GF-002` | **Critical** | `Resolved` | Updated `ADR-004` Decision #3 & `system-architecture.md` §4 to remove broken `registerbrowser` (`-Browser All`) task from `installer.iss`. | Remove `registerbrowser` `[Tasks]`/`[Run]` from `SecureAuthenticator/scripts/installer.iss`. | `M1` |
| `GF-003` | **Critical** | `Resolved` | Updated `ADR-003` Decision #1 & `data-and-contracts.md` §5.2 to relocate `AppPreferences` into `SecureAuthenticator.Core`. | Move `AppPreferences` to `SecureAuthenticator.Core/AppPreferences.cs` + add fault-injection tests in `SecureAuthenticator.Tests`. | `M0` |
| `GF-004` | **High** | `Resolved` | Updated `ADR-002` Decision #3 & `data-and-contracts.md` §3 (`StrictJson.Parse` optional `maxLength = MaximumFileBytes` for outer `.sav`). | Update `StrictJson.cs` & `BackupService.cs:35` + add 48–65 MiB envelope boundary test. | `M0` |
| `GF-005` | **High** | `Resolved` | Updated `ADR-001` Decisions #2–4 & `system-architecture.md` §2.2: `UnlockAsync` returns `false`, mutating/read ops throw `InvalidOperationException`, `WriteTransaction.Dispose()` guards `ROLLBACK`, `MainWindow.Run` suppresses cancel/post-lock banners, translate `SQLITE_BUSY`. | Implement in `VaultService.cs` & `MainWindow.xaml.cs` + lock-contention & `UnlockAsync` regression tests. | `M0` |
| `GF-006` | **High** | `Resolved` | Updated `ADR-003` Decision #3, `system-architecture.md` §3.1–3.2, `data-and-contracts.md` §5.1: split `ClearOnLock()` vs sync `ClearOnClose(3, 50)`, explicit `bool _owned`, WndProc calls `App.Vault.Lock()` sync + dispatches UI cleanup. | Implement `SecureAuthenticator.Core/ClipboardGuard.cs`, wire into `MainWindow.xaml.cs` & `NativeSecurity.cs` + unit tests. | `M0` |
| `GF-007` | **High** | `Resolved` | Updated `ADR-003` Decision #2 & `system-architecture.md` §3.3: capture `int session = _session` in `Settings_Click`, `InfoBarSeverity.Warning` in `Show(...)`, `try/catch` around `.tmp` delete. | Implement in `MainWindow.xaml.cs` & `AppPreferences.cs`. | `M0` |
| `GF-008` | **High** | `Resolved` | Updated `ADR-002` Decisions #1–2 & `data-and-contracts.md` §2: `EntryRecordDto` & `BackupEntryDto` in `Core.Models`, `[JsonUnmappedMemberHandling(Disallow)]`, explicit non-null checks throwing `FormatException`, DTO serialization on write paths + `finally` secret clear. | Implement DTOs in `Core`, wire into `VaultService.cs` & `BackupService.cs`, add missing/null/unmapped field tests. | `M0` |
| `GF-009` | **High** | `Resolved` | Updated `ADR-004` Decision #4 & `system-architecture.md` §4: MSBuild `NuGetAudit` + `WarningsAsErrors` (`NU1901–NU1904`), `npm audit --omit=dev` in `SecureAuthenticator/extension`, `-RequireNode` forwarded through `Package-Portable.ps1`. | Update `Directory.Build.props`, `Build.ps1`, `Package-Portable.ps1`, `.github/workflows/build.yml`. | `M1` |
| `GF-010` | **High** | `Resolved` | Updated `ADR-004` Decision #2 & `system-architecture.md` §4: bundle offline docs + link check in both `Package-Portable.ps1` and `Package-ProtectedInstaller.ps1`, fix stale `4 MiB` → `65 MiB` in `docs/PORTABLE.md` & `docs/IMPORT.md`. | Update both packaging scripts and both user docs in `M1`. | `M1` |
| `GF-011` | **Medium** | `Resolved` | Updated `ADR-001` Decision #5 & `system-architecture.md` §3.4: non-blocking continuation disposal in `BrowserBridge.Dispose()`, catch `UnauthorizedAccessException` in `Listen()`, `GetEntryAsync` `try/finally` secret clear. | Implement in `BrowserBridge.cs` & `VaultService.cs` + `GetEntryAsync` cleanup test. | `M0` |
| `GF-012` | **Medium** | `Resolved` | Updated `ADR-001` Decision #4 & `system-architecture.md` §2.3: zero `pixels` inside `Task.Run` lambda `finally`, add `CancellationToken` to `CsvImportService.Parse`, add session CTS to `MainWindow`. | Implement in `CsvImportService.cs` & `MainWindow.xaml.cs` + cancellation test. | `M0` |
| `GF-013` | **Medium** | `Resolved` | Updated `ADR-004` Decisions #1, #2, #5: exact paths (`extension/package-lock.json`, `src/SecureAuthenticator.WinUI/screenshot.png`), `installer.iss` `/DMyAppVersion`, offline link-validator rules & `使用说明.md` relative links. | Implement in `M1` packaging, extension & cleanup tasks. | `M1` |
| `GF-014` | **Low** | `Resolved` | Updated `ADR-003` Decision #4 & `system-architecture.md` §2.1, §3.4: `long? _cachedStep`, reset `Progress = 0` in `Clear()`, always update `Countdown`/`Progress`, include `AddEntryAsync` in architecture doc; Phase 8 test matrix queued in Phase 6. | Implement in `EntryRow.cs`; enumerate acceptance tests in Phase 6 `task-breakdown.md`. | `M0` |

---

## Summary Counts

- **Resolved (Implemented & Verified in Phase 8 `M0` + `M1`)**: `14` (`GF-001`–`GF-014`)
- **Accepted (Pending)**: `0`
- **Rejected**: `0`
- **Deferred**: `0`
- **Needs Investigation**: `0`
