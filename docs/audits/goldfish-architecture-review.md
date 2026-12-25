# Independent Goldfish Architecture Review (EGM Phase 4)

> **Governance Mode**: EGM Mode B — Phase 4 (Independent Goldfish Architecture Review)  
> **Review Method**: 3 parallel fresh-context read-only subagents (`egm-design`, `egm-codebase-details`, `egm-implementation-readiness`) cross-checking `docs/architecture/*` and `docs/adr/ADR-001..004` against actual source code (`603f092`).  
> **Edits Made**: Zero edits to existing documents or source code (strictly read-only review).

---

## Executive Summary

| Severity | Count | Key Themes |
| :--- | :---: | :--- |
| **Critical** | **3** | Concurrent `_key` use-after-zero & post-lock resurrection in `VaultService`; broken `installer.iss` browser-registration task (`-Browser All`); `AppPreferences` trapped in `WinUI` untestable from `Tests` |
| **High** | **7** | `StrictJson.Parse` 48 MiB vs 65 MiB `.sav` import mismatch; `UnlockAsync` cancellation contract & `ROLLBACK` masking; `ClipboardGuard` Lock-vs-Close split & WndProc re-entrancy; `Settings_Click` missing `_session` guard; `[JsonRequired]` `null`-value bypass; CI vulnerability gate non-blocking & `-RequireNode` wiring; `Package-ProtectedInstaller.ps1` broken offline doc links & stale `4 MiB` docs |
| **Medium** | **3** | `BrowserBridge.Dispose()` UI deadlock & `UnauthorizedAccessException` listener exit; `ZXing`/`CsvImportService` background cancellation & `pixels` zeroing race; `ADR-004` path/version/link-validator precision |
| **Low** | **1** | `EntryRow` `long? _cachedStep` & `Progress` reset, `HandleBrowser` null-URI error code, Phase 8 test matrix & `OQ-001` gate |
| **Total** | **14** | Deduplicated from 3 independent reviewer reports |

---

## Critical Findings

### `GF-001` [Critical] Concurrent `_key` Use-After-Zero & Post-Lock Key Resurrection in `VaultService`
- **Reviewers**: `egm-design`, `egm-codebase-details`, `egm-implementation-readiness` (unanimous)
- **References**: `ADR-001` (Decisions 1–4), `system-architecture.md` §2.2, `SecureAuthenticator/src/SecureAuthenticator.Vault/VaultService.cs:16-18, 88-90, 129-130, 215-225, 256`
- **Root Cause**:
  1. Splitting `_sync` into `_keyLock` and `_dbGate` allows `Lock()` to zero `_key` in-place under `_keyLock` while a background worker inside `_dbGate` is mid-`AesGcm` encrypt/decrypt using a direct reference to `_key`.
  2. `SetupVaultAsync`, `UnlockAsync`, and `ChangeMasterPasswordAsync` call `SetKey(...)` *after* `tx.Commit()`. If `Lock()` fires during disk commit flush, `SetKey` resurrects `_key` after `Lock()` returned.
- **Impact**: Corrupted encryption / spurious `CryptographicException`, or `VaultService.IsUnlocked` silently flipping back to `true` while the UI shows the Lock screen (allowing `BrowserBridge` to treat the vault as unlocked).
- **Recommended Fix**:
  1. Never expose `_key` outside `_keyLock`. Add `CopyKey(int expectedGeneration)` that verifies `_generation == expectedGeneration && _key != null` under `_keyLock` and returns a cloned `byte[32]`; every worker operation zeroes its local copy in `finally`.
  2. Replace `SetKey` with atomic `TrySetKey(byte[] newKey, int expectedGeneration)` checked inside `_keyLock`; if stale, `SecureClear(newKey)` and leave `_key = null`.

### `GF-002` [Critical] Broken Installer Browser-Registration Task (`installer.iss` vs. `Register-BrowserHost.ps1`)
- **Reviewers**: `egm-codebase-details`
- **References**: `SecureAuthenticator/scripts/installer.iss:85, 95`, `SecureAuthenticator/scripts/Register-BrowserHost.ps1:1-5, 11-12`, `ADR-004`
- **Root Cause**: `installer.iss:95` runs `Register-BrowserHost.ps1 -Browser All` with `Flags: runhidden` when the user checks `registerbrowser`. However, `Register-BrowserHost.ps1` declares `[ValidateSet('Chrome','Edge','Firefox')][string]$Browser` and `[Parameter(Mandatory)][string]$ExtensionId`. Both `-Browser All` and the missing `-ExtensionId` cause immediate silent failure.
- **Impact**: Checking "Register Native Messaging" in the Windows installer always fails silently with no user feedback.
- **Recommended Fix**: Remove the broken `registerbrowser` `[Tasks]`/`[Run]` entry from `installer.iss` (since Chrome/Edge extension IDs are only known after sideloading, per `docs/PORTABLE.md:27-35`) and direct users to the registration guide instead.

### `GF-003` [Critical] `AppPreferences` Resides in `SecureAuthenticator.WinUI` (Untestable from `SecureAuthenticator.Tests`)
- **Reviewers**: `egm-implementation-readiness`, `egm-codebase-details`
- **References**: `data-and-contracts.md` §5.2, `ADR-003`, `SecureAuthenticator/src/SecureAuthenticator.WinUI/MainWindow.xaml.cs:376-397`, `SecureAuthenticator/tests/SecureAuthenticator.Tests/SecureAuthenticator.Tests.csproj:1-10`
- **Root Cause**: `data-and-contracts.md` §5.2 specifies unit-testing `AppPreferences.Save(string? pathOverride = null)` in Phase 8, but `AppPreferences` is defined in `SecureAuthenticator.WinUI` (`net10.0-windows10.0.26100.0`), which `SecureAuthenticator.Tests` (`net10.0`) does not reference.
- **Impact**: Phase 8 unit tests for `AppPreferences.Save` cannot compile without moving the class.
- **Recommended Fix**: Relocate `AppPreferences` to `SecureAuthenticator.Core` (`AppPreferences.cs`) with `Load(string? pathOverride = null)`, `Save(string? pathOverride = null)`, `Clone()`, and `try/catch` `.tmp` cleanup in `finally`.

---

## High Findings

### `GF-004` [High] `StrictJson.Parse` 48 MiB Cap Breaks Valid 48–65 MiB `.sav` Backup Imports
- **Reviewers**: `egm-codebase-details`
- **References**: `data-and-contracts.md` §3, `SecureAuthenticator/src/SecureAuthenticator.Backup/BackupService.cs:34-35`, `SecureAuthenticator/src/SecureAuthenticator.Core/StrictJson.cs:7`, `CapacityLimits.cs:21-34`
- **Root Cause**: `BackupService.ImportAsync:34` permits `.sav` files up to `CapacityLimits.MaximumFileBytes` (`65 MiB`), then passes the outer JSON envelope (containing up to `64 Mi` chars of Base64 ciphertext) to `StrictJson.Parse(content)`, which hardcodes `CapacityLimits.MaximumJsonCharacters` (`48 Mi` chars).
- **Impact**: Valid exported `.sav` backups between 48 MiB and 65 MiB fail to import with `"JSON 文件过大。"`, violating the documented capacity contract.
- **Recommended Fix**: Add `int maxLength = CapacityLimits.MaximumJsonCharacters` to `StrictJson.Parse(...)` and pass `CapacityLimits.MaximumFileBytes` for outer envelope parsing in `BackupService.ImportAsync:35` (keeping `MaximumJsonCharacters` for the decrypted inner JSON payload).

### `GF-005` [High] `ADR-001` Lock-Cancellation Contract, `OperationCanceledException` Handling & `WriteTransaction.Dispose()` Masking
- **Reviewers**: `egm-design`, `egm-codebase-details`, `egm-implementation-readiness`
- **References**: `ADR-001`, `system-architecture.md` §2.1–2.2, `VaultService.cs:77, 111, 191, 271-278`, `MainWindow.xaml.cs:83-100`, `Tests/Program.cs:299-300`
- **Root Cause**:
  1. `system-architecture.md` §2.2 claims all stale operations throw `InvalidOperationException("操作已因锁定取消。")`, contradicting `UnlockAsync`'s `return false` contract verified by `Tests/Program.cs:299-300`, and omitting that `InitializeAsync`/`HasVaultAsync` are generation-independent.
  2. `MainWindow.Run()` does not catch `OperationCanceledException` (showing a generic red error banner on the Lock screen when locking cancels an operation).
  3. `WriteTransaction.Dispose()` calls `ROLLBACK` unconditionally without `try/catch (SqliteException)`, masking primary `SQLITE_BUSY`/`SQLITE_FULL` errors.
  4. `SqliteConnection.DefaultTimeout = 5` produces `SqliteException`, which `MainWindow.Run()` currently drops into the generic file-permission error; `VaultService.Dispose()` disposing `_dbGate` while workers exit risks `ObjectDisposedException`.
- **Impact**: Breaks existing regression test, pops spurious error banners on the Lock screen, and masks real SQLite errors.
- **Recommended Fix**: Codify exact per-method cancellation contracts (`UnlockAsync` → `false`; mutating/read ops → `InvalidOperationException`; `InitializeAsync`/`HasVaultAsync` → unaffected); catch `OperationCanceledException` silently in `MainWindow.Run()` and suppress `StatusBar` when locked; guard `ROLLBACK` in `WriteTransaction.Dispose()` with `try/catch (SqliteException)`; translate `SQLITE_BUSY` to a clear busy message; never hold `_dbGate` across `DeriveKeyAsync`, and do not dispose `_dbGate` while in-flight workers may call `Release()`.

### `GF-006` [High] `ClipboardGuard` Lock-vs-Close Split, Naming Mismatch, Sync Retry & WndProc Re-entrancy
- **Reviewers**: `egm-design`, `egm-codebase-details`, `egm-implementation-readiness`
- **References**: `ADR-003` (Decision 2), `system-architecture.md` §3.1–3.2, `data-and-contracts.md` §5.1, `MainWindow.xaml.cs:45-47, 138-187`, `NativeSecurity.cs:11-15`
- **Root Cause**:
  1. Naming conflict (`ClearIfOwned()` vs `ClearOnLockOrClose(...)`) and ambiguous sync vs. async delay (`MainWindow.Closed` is synchronous `void`; async delay will not finish before process exit).
  2. Conflating Lock and Close: dropping ownership after 3 failed retries during `Lock` (app still running) stops `Tick()` from ever retrying to clear the TOTP code.
  3. `GetClipboardSequenceNumber()` can return `0` on error, colliding with `0` as an unowned sentinel without an explicit `bool _owned` flag.
  4. `NativeSecurity` invokes `LockVault()` synchronously inside WndProc (`WTS_SESSION_LOCK`/`PBT_APMSUSPEND`); sleeping or calling WinRT `Clipboard.Clear()`/`ContentDialog.Hide()` inside WndProc risks COM/STA re-entrancy.
- **Impact**: Dropped clipboard retries on close, permanently uncleared TOTP after transient lock contention, or WndProc stall/re-entrancy.
- **Recommended Fix**: Split into `ClearOnLock()` (single non-blocking attempt; keeps `_owned = true` on failure so `Tick()` retries every 1s) and `ClearOnClose(int maxRetries = 3, int retryDelayMs = 50)` (synchronous `Action<int> sleepMs`, stops immediately if sequence changes mid-retry); add explicit `bool _owned`; keep `App.Vault.Lock()` synchronous in WndProc and dispatch UI/WinRT cleanup via `DispatcherQueue.TryEnqueue`.

### `GF-007` [High] `Settings_Click` Missing `_session` Guard & Partial-Success `InfoBar` Handling
- **Reviewers**: `egm-design`, `egm-codebase-details`, `egm-implementation-readiness`
- **References**: `ADR-003` (Decision 1), `MainWindow.xaml.cs:101-105, 344-377`
- **Root Cause**: `Settings_Click` does not capture `int session = _session` across async `ChangeMasterPasswordAsync`, so locking mid-operation still mutates `_preferences`, writes `settings.json`, and displays `StatusBar` on the Lock screen. Also, `MainWindow.Show` lacks `InfoBarSeverity.Warning` support and temp-file cleanup lacks `try/catch` in `finally`.
- **Impact**: Post-lock UI state mutation and misleading status banners; temp cleanup errors masking primary save errors.
- **Recommended Fix**: Capture `int session = _session` in `Settings_Click`; clear password boxes immediately after DB commit; abort UI updates/banners if `session != _session`; extend `Show(string message, InfoBarSeverity severity = InfoBarSeverity.Success)` (8s for `Warning`/`Error`, 4s for `Success`); wrap `File.Delete(temp)` in `try/catch` inside `finally`.

### `GF-008` [High] `ADR-002` Strict DTO `null`-Value Bypass, Unmapped Properties & Write-Path Enforcement
- **Reviewers**: `egm-design`, `egm-implementation-readiness`
- **References**: `ADR-002`, `data-and-contracts.md` §1–2, `VaultService.cs:160, 213, 255, 330-334`, `BackupService.cs:17, 44`
- **Root Cause**:
  1. `[JsonRequired]` in `System.Text.Json` only verifies key presence, not non-null values (`"Algorithm": null` or `"Salt": null` passes and throws `NullReferenceException`/`ArgumentNullException` instead of `FormatException`). `VaultHeader.Validate()` also omits `WrappedKey` null/empty check.
  2. Unmapped properties are not disallowed (`[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]`).
  3. Write paths (`Migrate`, `ChangeMasterPasswordAsync`, `Modify`, `ExportAsync`) are not explicitly mandated to serialize via DTOs and clear `dto.Secret = ""` in `finally`.
- **Impact**: Raw framework exceptions on crafted `null` JSON; silent acceptance of unknown fields; lingering plaintext secrets in DTOs.
- **Recommended Fix**: Place `EntryRecordDto` and `BackupEntryDto` (with optional `int Id` on `BackupEntryDto`) in `SecureAuthenticator.Core.Models`; add `[JsonUnmappedMemberHandling(Disallow)]` to DTOs, `VaultHeader`, and `BackupEnvelope`; add explicit non-null guards throwing `FormatException`; serialize via DTOs on all v1/v2 write paths and clear `dto.Secret = ""` in `finally`; explicitly exclude `XiaoruiBackup`.

### `GF-009` [High] `ADR-004` CI Vulnerability Gate Non-Blocking, Wrong `npm audit` Directory & `-RequireNode` Not Wired
- **Reviewers**: `egm-design`, `egm-implementation-readiness`, `egm-codebase-details`
- **References**: `ADR-004` (Decision 3), `.github/workflows/build.yml:11-13`, `Package-Portable.ps1:5`, `Build.ps1:10-13`, `SecureAuthenticator/extension/package.json`
- **Root Cause**:
  1. `dotnet list package --vulnerable --include-transitive` exits `0` even when vulnerabilities exist.
  2. `package.json` / `package-lock.json` live in `SecureAuthenticator/extension/`, not repo root.
  3. `build.yml` invokes `Package-Portable.ps1` (which calls `Build.ps1` without `-RequireNode`), so `-RequireNode` on `Build.ps1` alone is never active in CI.
- **Impact**: Vulnerable NuGet packages never fail CI; `npm audit` fails with `ENOLOCK` at repo root; `Verify-Qr.cjs` remains skippable in CI.
- **Recommended Fix**: Enable MSBuild `<NuGetAudit>true</NuGetAudit>`, `<NuGetAuditMode>all</NuGetAuditMode>`, `<WarningsAsErrors>NU1901;NU1902;NU1903;NU1904</WarningsAsErrors>` in `Directory.Build.props` (or parse `--format json` in CI); run `npm audit --omit=dev` in `working-directory: SecureAuthenticator/extension`; add `-RequireNode` to `Package-Portable.ps1` forwarding to `Build.ps1`, and pass `-RequireNode` in `build.yml`.

### `GF-010` [High] `Package-ProtectedInstaller.ps1` Ships Broken Offline `SECURITY.md` Links & Stale `4 MiB` Docs
- **Reviewers**: `egm-codebase-details`
- **References**: `ADR-004` (Decision 2), `Package-ProtectedInstaller.ps1:81-88`, `SECURITY.md:48`, `docs/PORTABLE.md:41`, `docs/IMPORT.md:3`, `CapacityLimits.cs:34`
- **Root Cause**: `ADR-004` only bundles `docs/IMPORT.md` and `docs/SECURITY-REVIEW-2026-09-14.md` in `Package-Portable.ps1`, missing `Package-ProtectedInstaller.ps1` (which also copies `SECURITY.md`). Additionally, `docs/PORTABLE.md:41` and `docs/IMPORT.md:3` still document a stale `4 MiB` import limit instead of `65 MiB`.
- **Impact**: Windows Installer ships broken offline links; user docs contradict the real 65 MiB cap.
- **Recommended Fix**: Apply the same doc-bundling and offline link-check step to `Package-ProtectedInstaller.ps1`, and update `4 MiB` → `65 MiB` in `docs/PORTABLE.md:41` and `docs/IMPORT.md:3`.

---

## Medium Findings

### `GF-011` [Medium] `BrowserBridge.Dispose()` UI-Thread Deadlock, Listener Fault Exit & `GetEntryAsync` Cleanup
- **Reviewers**: `egm-design`, `egm-implementation-readiness`, `egm-codebase-details`
- **References**: `system-architecture.md` §3.4, `BrowserBridge.cs:13-39`, `VaultService.cs:259`
- **Root Cause**: Blocking synchronously on `_loop.Wait(...)` in `MainWindow.Closed` deadlocks if `_loop` is awaiting `_handler` on `DispatcherQueue`; disposing `_stop` early risks `ObjectDisposedException`; `Listen()` does not catch `UnauthorizedAccessException` (permanently killing the listener); `VaultService.GetEntryAsync` must clear all fetched entries even on not-found throw.
- **Recommended Fix**: In `BrowserBridge.Dispose()`, cancel `_stop` and attach a fault-observing continuation on `_loop` to dispose `_stop` without deadlocking the UI thread; catch `UnauthorizedAccessException` with backoff in `Listen()`; wrap `GetEntryAsync` in `try/finally` clearing all non-matching entries (and all entries if not found).

### `GF-012` [Medium] Background `ZXing.Decode` & `CsvImportService.Parse` Cancellation & Memory Zeroing Race
- **Reviewers**: `egm-design`, `egm-implementation-readiness`
- **References**: `ADR-001` (Decision 5), `MainWindow.xaml.cs:269-289, 318-349`, `CsvImportService.cs:25-92`
- **Root Cause**: Zeroing `pixels` in `Qr_Click`'s caller `finally` races with an in-flight `Task.Run` calling `ZXing.Decode` if lock cancels early; `CsvImportService.Parse` has no `CancellationToken` parameter and `MainWindow` has no session `CancellationTokenSource`.
- **Recommended Fix**: Zero `pixels` inside the `Task.Run` lambda's own `finally` block; add `CancellationToken cancellationToken = default` to `CsvImportService.Parse` checking per row (existing `catch` zeroes secrets); add a session `CancellationTokenSource` in `MainWindow` cancelled on `LockVault()` and `Closed`.

### `GF-013` [Medium] `ADR-004` Path, Version-Sync & Offline Link-Validator Precision Gaps
- **Reviewers**: `egm-implementation-readiness`, `egm-codebase-details`
- **References**: `ADR-004` (Decisions 1, 2, 4), `system-architecture.md` §4, `extension/package-lock.json:3, 8`, `installer.iss:4, 10, 18`
- **Root Cause**: `package-lock.json` also embeds `"version": "0.2.0"`; `installer.iss` fallback `#define MyAppVersion` needs sync + `/DMyAppVersion` enforcement; `docs/PORTABLE.md` relocated to root `使用说明.md` changes relative link depth; `screenshot.png` path is `SecureAuthenticator/src/SecureAuthenticator.WinUI/screenshot.png`; link validator rules (ignoring `http(s)://`, `mailto:`, `#anchor`, stripping `#fragment`, handling source-code links) were unspecified.
- **Recommended Fix**: Fix exact paths in `ADR-004`, include `package-lock.json` and `installer.iss` in version parity check, specify link-validator rules, and adjust relative links in `使用说明.md` on copy.

---

## Low Findings

### `GF-014` [Low] `EntryRow` Cache Edge Case, `HandleBrowser` Error Code & Phase 8 Test Matrix
- **Reviewers**: `egm-design`, `egm-codebase-details`, `egm-implementation-readiness`
- **References**: `EntryRow.cs:15-24`, `MainWindow.xaml.cs:58`, `system-architecture.md` §2.1, `ADR-003`, `ADR-004`
- **Root Cause**: Using non-nullable `long _cachedStep = 0` collides with Unix epoch step `0`; `EntryRow.Clear()` leaves `Progress` non-zero; `Countdown`/`Progress` must still update every second when code is cached; `HandleBrowser` returns `UNSUPPORTED_METHOD` when `Uri == null`; `system-architecture.md` §2.1 omits `AddEntryAsync`; Phase 8 acceptance test matrix and `OQ-001` `.NET SDK` decision need explicit sign-off before execution.
- **Recommended Fix**: Use `private long? _cachedStep;` (reset to `null` and `Progress = 0` in `Clear()`); always refresh `Countdown`/`Progress` every tick; add `AddEntryAsync` to `system-architecture.md`; enumerate minimum Phase 8 regression tests in Phase 5/6.
