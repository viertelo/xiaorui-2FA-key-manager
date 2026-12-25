# Independent Code Quality & Test Coverage Report (EGM Phase 10)

> **Governance Mode**: EGM Mode B — Phase 10 (Independent Code Quality Review)  
> **Review Method**: 2 parallel fresh-context read-only subagents (`egm-codebase-details` & `egm-design`) auditing the implemented Phase 8 (`M0` + `M1`) codebase (`v0.2.2`).  
> **Code Edits Made**: Zero (strictly read-only review).  
> **Coverage Policy**: Exact file/symbol test inventory only — **zero invented percentages**.

---

## 1. Executive Summary

| Severity | Count | Summary |
| :--- | :---: | :--- |
| **Critical** | **0** | None |
| **High** | **2** | `CQ-001` Post-lock plaintext repopulation race in `Reload()` / `GetEntriesAsync()`; `CQ-002` `Qr_Click()` pre-start `Task.Run` cancellation skipping `ZeroMemory(pixels)` |
| **Medium** | **4** | `CQ-003` `ClipboardGuard.ClearOnLock()` retry delayed up to 30s; `CQ-004` `Package-ProtectedInstaller.ps1` `-SkipThemida`/parity/README link bugs; `CQ-005` `Verify-Portable.ps1` default `0.2.1`; `CQ-006` missing Vault v2 negative DTO tests |
| **Low** | **5** | `CQ-007` `BackupService` non-string `"format"` check; `CQ-008` `BrowserBridge` raw IPC `byte[]` zeroing; `CQ-009` `popup.js` `try/finally` pixel zeroing; `CQ-010` `NativeSecurity` subclass rollback; `CQ-011` pre-Phase-8 doc drift |
| **Total** | **11** | Deduplicated from 2 independent reviewers |

---

## 2. 15-Dimension Engineering Quality Assessment

| # | Dimension | Verdict | Evidence Summary |
| :-: | :--- | :---: | :--- |
| 1 | **Correctness & Edge Cases** | **Good (Minor Gaps)** | RFC 6238 TOTP, Base32, Vault v2 key rotation, legacy migration, CSV/Xiaorui parsing are solid. Minor edge case: `BackupService.cs:46-50` `format.GetString()` without `ValueKind` check (`CQ-007`). |
| 2 | **Concurrency & Thread Safety** | **Good (2 High Gaps)** | `_keyLock`/`CopyKey`/`TrySetKey`/`_dbGate` and non-blocking `Lock()` are sound; 2 subtle races remain in `Reload()`/`GetEntriesAsync()` (`CQ-001`) and `Qr_Click` pre-start cancel (`CQ-002`). |
| 3 | **Security & Crypto Hygiene** | **Strong** | Argon2id (64 MiB/3/4) + random 32B Vault key + AES-256-GCM fresh 12B nonces; `FixedTimeEquals`; `CurrentUserOnly` Named Pipe; zero telemetry; minimal MV3 permissions (`nativeMessaging`, `activeTab`). |
| 4 | **Input Validation & Schema Strictness** | **Strong** | `StrictJson` (max length, depth 16, dup-key reject); `[JsonRequired]` + `Disallow` unmapped + explicit null guards across `EntryRecordDto`, `BackupEntryDto`, `VaultHeader`, `BackupEnvelope`; unified `CapacityLimits`. |
| 5 | **Error Handling & Rollback Safety** | **Strong** | Guarded `ROLLBACK` in `WriteTransaction.Dispose()`; guarded `.tmp` cleanup in `AppPreferences.Save` & `Export_Click`; `OperationCanceledException` suppressed on lock; `Settings_Click` `InfoBarSeverity.Warning`. Minor: `NativeSecurity` partial-init rollback (`CQ-010`). |
| 6 | **Resource & Memory Cleanup** | **Good (3 Gaps)** | Core byte arrays & DTO secrets cleared in `finally`. Gaps: `Qr_Click` pre-start cancel (`CQ-002`), `BrowserBridge` raw IPC `body` (`CQ-008`), `popup.js` `try/finally` (`CQ-009`). |
| 7 | **Performance & Allocations** | **Good** | `EntryRow` static `TotpGenerator` + `long? _cachedStep` eliminates per-second HMAC churn; `VaultService` serialized `_dbGate` bounded by `CapacityLimits`. |
| 8 | **Modularity & Layering** | **Good** | `Core` has zero external/WinUI deps and hosts `AppPreferences`, `ClipboardGuard`, `CapacityLimits`, `StrictJson`, `BrowserProtocol`, and strict DTOs. `MainWindow.xaml.cs` remains a single code-behind class (`TASK-OPT-006`). |
| 9 | **Testability & Real Test Coverage** | **Moderate** | 144 `.NET` checks + `Verify-Qr.cjs` + live `Verify-Portable.ps1`/`Verify-BrowserHost.ps1`. Missing: Vault v2 negative DTO tests (`CQ-006`) and automated UI/extension tests (see Section 3). |
| 10 | **Build & Packaging Integrity** | **Good (Script Gaps)** | `Package-Portable.ps1` passes full `0.2.2` build/test/parity/offline-link/ZIP checks. Gaps in `Package-ProtectedInstaller.ps1` (`CQ-004`) and `Verify-Portable.ps1` default version (`CQ-005`). |
| 11 | **CI & Supply-Chain Hygiene** | **Strong** | `.github/workflows/build.yml` pins all 4 Actions to full commit SHAs, sets `permissions: { contents: read }`, `timeout-minutes: 20`, `concurrency`, `npm audit --omit=dev --audit-level=high`, `-RequireNode`, and MSBuild `NuGetAudit` (`WarningsAsErrors`). |
| 12 | **IPC & Browser Boundary Safety** | **Strong** | 64 KiB frame cap, allowlisted `ping`/`get_status`/`add_otp`, `CurrentUserOnly` Named Pipe, mandatory desktop confirmation, `BrowserBridge` `UnauthorizedAccessException` backoff & non-blocking dispose. |
| 13 | **Platform / WinUI Lifecycle Safety** | **Good** | Synchronous `App.Vault.Lock()` in WndProc + `DispatcherQueue.TryEnqueue(LockVault)`; synchronous `ClearOnClose(3, 50)` on `Closed`. Minor: `ClearOnLock()` retry delay (`CQ-003`). |
| 14 | **Documentation & Version Parity** | **Needs Sync** | Code/extension/installer aligned at `0.2.2`, `PORTABLE.md`/`IMPORT.md` updated to `65 MiB`; stale `0.2.1`/pre-Phase-8 notes remain in `README.md` and directory READMEs (`CQ-011`). |
| 15 | **Maintainability & Diff Hygiene** | **Good** | C# 14 / `Nullable=enable` / `Deterministic=true`, clean scoped diffs, dead `Class1.cs`/`nav.log`/`screenshot.png` removed. |

---

## 3. Exact File / Symbol Test Coverage Inventory (Factual — Zero Invented `%`)

| Active Production File | Status | Tested Symbols (`Program.cs` / `Verify-*.ps1` / `Verify-Qr.cjs`) | Zero-Test / Uncovered Symbols & Paths |
| :--- | :---: | :--- | :--- |
| `src/SecureAuthenticator.Core/AppPaths.cs` | Partially Tested | `ResolveDataDirectory`, `DataDirectory`, `VaultPath` (default/portable) | `SECUREAUTHENTICATOR_VAULT_PATH` env override |
| `src/SecureAuthenticator.Core/AppPreferences.cs` | Partially Tested | `Save`, `Load` roundtrip + directory-target fault injection & `.tmp` cleanup | `Clone()`, corrupt/invalid-value `Load` fallback, default path |
| `src/SecureAuthenticator.Core/BrowserProtocol.cs` | Partially Tested | `WriteAsync`, `ReadAsync` (roundtrip/fragmented/truncated/oversized), `PipeName`, `JsonOptions` | `WriteAsync` oversized payload; `ReadAsync` EOF / `length <= 0` |
| `src/SecureAuthenticator.Core/CapacityLimits.cs` | Partially Tested | `MaximumEntries`, `MaximumFileBytes` | Exact 48 MiB / 64 MiB boundary values |
| `src/SecureAuthenticator.Core/ClipboardGuard.cs` | Tested | `RecordCopy`, `ClearIfExpired`, `ClearOnLock`, `ClearOnClose`, `IsOwned` | `ClearOnClose` returning `false` after all retries fail; default `Thread.Sleep` |
| `src/SecureAuthenticator.Core/StrictJson.cs` | Partially Tested | `Parse` duplicate keys, custom `maxLength` reject/accept | `MaxDepth > 16` direct rejection; BOM strip |
| `src/SecureAuthenticator.Core/Models/AuthenticatorEntry.cs` | Tested | Properties & `Copy()` | None |
| `src/SecureAuthenticator.Core/Models/EntryRecordDto.cs` | Partially Tested | `EntryRecordDto` happy paths; `BackupEntryDto` happy + missing/null/unmapped rejection | `EntryRecordDto` negative paths (missing/null/unmapped in Vault v2) |
| `src/SecureAuthenticator.Core/Models/VaultConfig.cs` | **Zero-Test** | None | Entire class (unused legacy model) |
| `src/SecureAuthenticator.Crypto/CryptoService.cs` | Partially Tested | `DeriveKeyAsync`, `DeriveCompatibleKeyAsync` (valid + hostile memory), `Encrypt`, `Decrypt` (tamper), `SecureClear` | >1024 password, invalid salt length, >64 MiB encrypt/decrypt, <28B envelope |
| `src/SecureAuthenticator.Totp/TotpGenerator.cs` | Partially Tested | `GenerateCode` (18 RFC 6238 SHA1/256/512 vectors + 6-digit), `GetRemainingSeconds` | Invalid digits/period/algorithm/negative timestamp |
| `src/SecureAuthenticator.Totp/Base32Encoding.cs` | Partially Tested | `ToBytes` (valid + 6 noncanonical rejections), `FromBytes` | Null/whitespace input, valid `=` padded input |
| `src/SecureAuthenticator.Totp/OtpAuthParser.cs` | Partially Tested | `Parse` (valid + 6 malformed URIs), `Validate` | >8192 URI, `UserInfo`/`Fragment`/port, <80-bit secret, >256 field, >2048 secret |
| `src/SecureAuthenticator.Vault/VaultService.cs` | Partially Tested | `InitializeAsync`, `HasVaultAsync`, `SetupVaultAsync`, `UnlockAsync` (v2/legacy/6000-entry/lock-cancel), `ChangeMasterPasswordAsync`, `Lock` (non-blocking under `BEGIN EXCLUSIVE`), `GetEntriesAsync`, `GetEntryAsync`, `Add/Update/Delete/ImportEntriesAsync`, `Dispose` | `VaultHeader.Validate()` negative cases, `SQLITE_BUSY` 5s timeout translation, `UpdateEntryAsync` conflict/missing id, `SetupVaultAsync` mid-setup lock |
| `src/SecureAuthenticator.Backup/BackupService.cs` | Partially Tested | `ExportAsync` (>4 MiB, >10,000 reject), `ImportAsync` (roundtrip, wrong pwd, bad version, tamper, strict DTO/Envelope, Xiaorui) | Invalid export pwd length, >65 MiB import, non-string `"format"`, unmapped `BackupEnvelope`, 48–65 MiB roundtrip |
| `src/SecureAuthenticator.Backup/CsvImportService.cs` | Partially Tested | `Parse` (CSV/TSV/semicolon/BOM/quoted/Bitwarden/URI/8 bad cases/redaction/cancellation) | >65 MiB input, empty CSV, >128 cols, >10,000 rows, `favorite` column |
| `src/SecureAuthenticator.Backup/XiaoruiBackup.cs` | Partially Tested | `ImportAsync` (Unicode pwd, wrong pwd, hostile memory, bad version, tamper) | Invalid nonce/tag length, empty ciphertext, >10,000 entries |
| `src/SecureAuthenticator.Backup/ImportFile.cs` | Partially Tested | `ReadAsync` (UTF-16 LE BOM, invalid UTF-8, >65 MiB reject, large stream) | UTF-16 BE BOM, UTF-8 BOM, mid-read cancellation |
| `src/SecureAuthenticator.License/MockLicenseClient.cs` | **Zero-Test** | None | Obsolete unreferenced shim |
| `src/SecureAuthenticator.BrowserHost/Program.cs` | Partially Tested | Live `get_status`, locked `add_otp`, `get_codes` rejection, EOF (`Verify-BrowserHost.ps1`) | `ping`, unlocked `add_otp`, `INVALID_REQUEST`, `DESKTOP_UNAVAILABLE` |
| `src/SecureAuthenticator.WinUI/App.xaml.cs` | Partially Tested | Live launch & clean exit (`Verify-Portable.ps1`) | Second-instance mutex exit; `UnhandledException` |
| `src/SecureAuthenticator.WinUI/MainWindow.xaml.cs` | Minimally Tested | Startup, locked `HandleBrowser`, `Closed` (`Verify-Portable.ps1`) | All interactive UI event handlers (`Unlock`, `Add/Edit/Delete`, `Qr`, `Export/Import`, `Settings`, `Copy`, `Tick`, `LockVault`) |
| `src/SecureAuthenticator.WinUI/BrowserBridge.cs` | Partially Tested | Live pipe accept, dispatch, `Dispose()` | `UnauthorizedAccessException` backoff loop, 2-min timeout |
| `src/SecureAuthenticator.WinUI/NativeSecurity.cs` | Minimally Tested | Constructor & `Dispose()` | `WTS_SESSION_LOCK`, `PBT_APMSUSPEND`, `IdleMilliseconds` |
| `src/SecureAuthenticator.WinUI/EntryRow.cs` | **Zero-Test** | None | Constructor, `Refresh`, `_cachedStep` caching, `Clear` |
| `extension/vendor/jsQR.js` | Tested | `jsQR(...)` TOTP QR fixture decode (`Verify-Qr.cjs`) | Third-party library |
| `extension/popup.js` / `popup.html` | **Zero-Test** | None | `#send` and `#scan` handlers |

---

## 4. Residual Findings (`CQ-001`–`CQ-011`)

| ID | Severity | Location | Root Cause & Impact | Concrete Fix |
| :--- | :---: | :--- | :--- | :--- |
| `CQ-001` | **High** | `MainWindow.xaml.cs:161-166`, `VaultService.cs:435-448` | `GetEntriesAsync()` does not re-check `IsGenerationCurrent(generation)` after `Load()`, and `Reload()` does not check `session == _session && App.Vault.IsUnlocked` after `await`; locking mid-`Reload()` can repopulate `_all`/`Rows` with plaintext secrets on the lock screen. | Re-check `IsGenerationCurrent(generation)` after `Load()` in `GetEntriesAsync()` (zeroing secrets on mismatch); capture `int session = _session` in `Reload()`, clear returned secrets if locked, and skip `ApplyFilter()`/`Show()`. |
| `CQ-002` | **High** | `MainWindow.xaml.cs:324-357` | Passing `sessionToken` as 2nd arg to `Task.Run(..., sessionToken)` causes TPL to skip invoking the lambda if cancelled pre-start, bypassing `finally { ZeroMemory(pixels); }`. | Remove `, sessionToken` from `Task.Run(...)` (keep `sessionToken.ThrowIfCancellationRequested()` inside `try`) so `finally` always zeroes `pixels`. |
| `CQ-003` | **Medium** | `ClipboardGuard.cs:38-50` | `ClearOnLock()` does not expire `_expiresAtTick`, so on transient contention `ClearIfExpired()` waits up to 30s instead of retrying on the next 1s `Tick()`. | Set `_expiresAtTick = _getTickMs();` in `ClearOnLock()` before calling `TryClearOnce()`. |
| `CQ-004` | **Medium** | `Package-ProtectedInstaller.ps1:14-21, 97-115, 173-249, 354-359` | Themida block `:223` is not guarded by `-not $SkipThemida` / existing `$ThemidaPath`; `ThemidaUsed` reports `$true` even on failure; missing extension version parity check; copies `README.md` with broken offline links after link validation. | Guard Themida block properly; fail or track `$themidaApplied` accurately; add extension version parity check; exclude `README.md` or bundle/validate its targets. |
| `CQ-005` | **Medium** | `Verify-Portable.ps1:1` | Default `$ZipPath` still points to `0.2.1`. | Read default `<Version>` from `../Directory.Build.props`. |
| `CQ-006` | **Medium** | `Program.cs:367-389` | Missing automated negative tests for Vault v2 `EntryRecordDto` & `VaultHeader` strict deserialization. | Add SQLite tamper tests verifying `UnlockAsync`/`GetEntriesAsync` reject missing/null/unmapped Vault v2 fields. |
| `CQ-007` | **Low** | `BackupService.cs:46-50` | `format.GetString()` called without checking `format.ValueKind == JsonValueKind.String`; `{"format":123}` throws raw `InvalidOperationException`. | Guard with `format.ValueKind == JsonValueKind.String`. |
| `CQ-008` | **Low** | `BrowserBridge.cs:31-33` | Raw IPC UTF-8 `byte[] body` containing `otpauth://` secret is not zeroed after deserialize. | Zero `body` in `try/finally` via `CryptographicOperations.ZeroMemory(body)`. |
| `CQ-009` | **Low** | `extension/popup.js:23-26` | `pixels.data.fill(0)` not wrapped in `try/finally` around `jsQR(...)`. | Wrap `jsQR` in `try/finally` clearing `pixels.data`, canvas, and `image.src`. |
| `CQ-010` | **Low** | `NativeSecurity.cs:15-16` | If `WTSRegisterSessionNotification` fails after `SetWindowSubclass`, subclass is not removed. | Split checks and call `RemoveWindowSubclass` before throwing. |
| `CQ-011` | **Low** | `README.md`, `SecureAuthenticator/{src,scripts,extension}/README.md` | Stale `0.2.1` / `0.2.0` / `Class1.cs` / `scripting` references remain in docs. | Sync during remediation or Phase 11/12. |
