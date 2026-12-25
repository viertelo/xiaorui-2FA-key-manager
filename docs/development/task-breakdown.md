# Task Breakdown & Acceptance Test Matrix (EGM Phase 6)

> **Governance Mode**: EGM Mode B — Phase 6  
> **Rule**: Every task touches **1–3 related modules**, carries a unique `TASK-ID`, traces directly to `REQ-*`/`GF-*`/`ADR-*`, and defines concrete acceptance & test criteria.

---

## Pre-`M0` Gate

### `TASK-000`: Align `.NET SDK` Toolchain (`OQ-001`)
- **Milestone**: Pre-`M0`
- **Traces**: `REQ-FIX-009`, `RISK-001`, `OQ-001`
- **Modules (1)**: Root (`global.json` or host SDK installation)
- **Dependencies**: User decision on `OQ-001`
- **Scope**: Either install `.NET 10.0.x` SDK on host (keeping `global.json` unchanged) OR update `global.json` `rollForward` to `latestMajor` (and verify `net10.0` + WinUI publish cleanly on SDK 11).
- **Acceptance Criteria**: `dotnet build SecureAuthenticator/SecureAuthenticator.slnx -c Release` and `SecureAuthenticator.Tests.dll` execute and pass baseline checks.

---

## Milestone `M0`: Core Reliability, Concurrency & Data Integrity

### `TASK-001`: Implement Strict DTOs, `StrictJson` MaxLength, `AppPreferences`, and `ClipboardGuard` in `Core`
- **Milestone**: `M0`
- **Traces**: `REQ-FIX-002`, `REQ-FIX-003`, `REQ-FIX-004`, `ADR-002`, `ADR-003`, `GF-003`, `GF-004`, `GF-006`, `GF-008`
- **Modules (1)**: `SecureAuthenticator.Core`
- **Target Files**:
  - `src/SecureAuthenticator.Core/Models/EntryRecordDto.cs` (new: `EntryRecordDto` & `BackupEntryDto` with `[JsonRequired]`, `[JsonUnmappedMemberHandling(Disallow)]`, non-null guards, `ToModel()`/`FromModel()`)
  - `src/SecureAuthenticator.Core/StrictJson.cs` (add `int maxLength = CapacityLimits.MaximumJsonCharacters`)
  - `src/SecureAuthenticator.Core/AppPreferences.cs` (new: relocated from `WinUI`, with `Load(string? pathOverride = null)`, `Save(string? pathOverride = null)`, `Clone()`, `try/catch` `.tmp` cleanup)
  - `src/SecureAuthenticator.Core/ClipboardGuard.cs` (new: monotonic `Environment.TickCount64`, explicit `bool _owned`, `RecordCopy`, `ClearIfExpired`, `ClearOnLock`, synchronous `ClearOnClose(3, 50)`)
- **Dependencies**: `TASK-000`
- **Acceptance Criteria**: Compiles cleanly on `net10.0`; zero WinUI dependencies in `Core`.

### `TASK-002`: Wire Strict DTO & 65 MiB Envelope Parsing in `BackupService` + Cancellation in `CsvImportService`
- **Milestone**: `M0`
- **Traces**: `REQ-FIX-001`, `REQ-FIX-002`, `ADR-001`, `ADR-002`, `GF-004`, `GF-008`, `GF-012`
- **Modules (2)**: `SecureAuthenticator.Backup`, `SecureAuthenticator.Core`
- **Target Files**:
  - `src/SecureAuthenticator.Backup/BackupService.cs` (serialize/deserialize via `BackupEntryDto`, clear `dto.Secret = ""` in `finally`, `[JsonUnmappedMemberHandling(Disallow)]` + non-null guards on `BackupEnvelope`, pass `CapacityLimits.MaximumFileBytes` to `StrictJson.Parse` for outer `.sav`)
  - `src/SecureAuthenticator.Backup/CsvImportService.cs` (add `CancellationToken cancellationToken = default` checked per row; existing `catch` zeroes secrets)
- **Dependencies**: `TASK-001`
- **Acceptance Criteria**: Missing/`null`/unmapped fields in `.sav` v1 throw `FormatException`; valid 48–65 MiB `.sav` envelope passes outer JSON parse; `XiaoruiBackup` remains untouched and functional.

### `TASK-003`: Refactor `VaultService` to Serialized Background Worker, `CopyKey`/`TrySetKey`, Non-Blocking `Lock()` & Strict DTOs
- **Milestone**: `M0`
- **Traces**: `REQ-FIX-001`, `REQ-FIX-002`, `REQ-FIX-007`, `ADR-001`, `ADR-002`, `GF-001`, `GF-005`, `GF-008`, `GF-011`
- **Modules (2)**: `SecureAuthenticator.Vault`, `SecureAuthenticator.Core`
- **Target Files**:
  - `src/SecureAuthenticator.Vault/VaultService.cs`
- **Scope**:
  - Split `_keyLock` + `Interlocked` `_generation` + `_sessionCts` from `SemaphoreSlim _dbGate = new(1, 1)`.
  - Implement `CopyKey(int expectedGeneration)` (worker-local 32B clone zeroed in `finally`) and atomic `TrySetKey(byte[] newKey, int expectedGeneration)` inside `_keyLock`.
  - Offload all SQLite work to `Task.Run` guarded by `_dbGate` (never held across `DeriveKeyAsync`), with `c.DefaultTimeout = 5` and `SQLITE_BUSY`/`SQLITE_LOCKED` translated to `InvalidOperationException("数据库正忙，请稍后重试。")`.
  - Preserve `UnlockAsync` → `false` on lock cancel; mutating/read ops → `InvalidOperationException("操作已因锁定取消。")`; `InitializeAsync`/`HasVaultAsync` unaffected.
  - Guard `WriteTransaction.Dispose()` `ROLLBACK` with `try/catch (SqliteException)`; do not dispose `_dbGate` in `Dispose()`.
  - Serialize/deserialize Vault v2 via `EntryRecordDto` (clearing `dto.Secret = ""` in `finally`); add `[JsonUnmappedMemberHandling(Disallow)]` + non-null `Salt`/`WrappedKey` validation on `VaultHeader`.
  - Wrap `GetEntryAsync(int id)` in `try/finally` clearing `Secret` on all non-matching entries (including not-found path).
- **Dependencies**: `TASK-001`
- **Acceptance Criteria**: `Lock()` returns immediately even while external SQLite lock is held; zero key-zeroing races; existing Vault v2 & legacy migration tests pass.

### `TASK-004`: Harden `WinUI` (`MainWindow`, `NativeSecurity`, `BrowserBridge`, `EntryRow`)
- **Milestone**: `M0`
- **Traces**: `REQ-FIX-001`, `REQ-FIX-003`, `REQ-FIX-004`, `REQ-FIX-007`, `ADR-001`, `ADR-003`, `GF-003`, `GF-005`–`GF-007`, `GF-011`, `GF-012`, `GF-014`
- **Modules (2)**: `SecureAuthenticator.WinUI`, `SecureAuthenticator.Core`
- **Target Files**:
  - `src/SecureAuthenticator.WinUI/MainWindow.xaml.cs` (use `Core.AppPreferences` & `Core.ClipboardGuard`; remove duplicate `AppPreferences` class; add session CTS cancelled on `LockVault()`/`Closed`; suppress `OperationCanceledException` & post-lock banners in `Run()`; offload `CsvImportService.Parse` & `ZXing.Decode` to `Task.Run` with `pixels` zeroed inside lambda `finally`; capture `int session = _session` in `Settings_Click`, clear password boxes immediately after DB commit, add `InfoBarSeverity.Warning` to `Show(...)`, swap `_preferences` only after disk save; wrap `Export_Click` temp delete in `try/catch`)
  - `src/SecureAuthenticator.WinUI/NativeSecurity.cs` (invoke `App.Vault.Lock()` synchronously in WndProc and dispatch UI cleanup via callback/DispatcherQueue)
  - `src/SecureAuthenticator.WinUI/BrowserBridge.cs` (non-blocking continuation disposal of `_stop`; catch `UnauthorizedAccessException` with 250ms backoff in `Listen()`)
  - `src/SecureAuthenticator.WinUI/EntryRow.cs` (static `TotpGenerator`, `long? _cachedStep`, always update `Countdown`/`Progress`, reset `_cachedStep = null` & `Progress = 0` in `Clear()`)
- **Dependencies**: `TASK-002`, `TASK-003`
- **Acceptance Criteria**: `SecureAuthenticator.WinUI` compiles with 0 warnings/errors on `x64 Release`.

### `TASK-005`: Add Full `M0` Automated Regression & Fault-Injection Tests
- **Milestone**: `M0`
- **Traces**: `GF-014` (L1 Test Matrix), `ADR-001`–`ADR-003`
- **Modules (1)**: `SecureAuthenticator.Tests`
- **Target Files**: `tests/SecureAuthenticator.Tests/Program.cs`
- **Required New Test Cases**:
  1. **Concurrency & Lock Contention (`ADR-001`)**: Hold external `BEGIN EXCLUSIVE` lock on temp `vault.db` → start `DeleteEntryAsync` (verify caller thread is NOT blocked) → call `Lock()` (verify returns `< 100ms`) → release external lock → verify queued write aborts with `InvalidOperationException` and entry remains intact.
  2. **Unlock Cancellation (`GF-005`)**: Confirm existing `UnlockAsync` returns `false` on concurrent `Lock()`.
  3. **Strict DTO Rejection & 48–65 MiB `.sav` (`ADR-002`, `GF-004`, `GF-008`)**: Reject missing, `null`, wrong-type, and unmapped properties in both Vault v2 and `.sav` v1 payloads; verify v0.2.0/v0.2.1 full-property fixtures pass; verify outer `StrictJson.Parse` accepts >48 MiB envelope when passed `CapacityLimits.MaximumFileBytes`.
  4. **`ClipboardGuard` (`ADR-003`, `GF-006`)**: Simulated monotonic clock tick (unaffected by UTC), user sequence change stops clear, `ClearOnLock()` retains ownership on transient exception for next `ClearIfExpired()`/`Tick()`, `ClearOnClose(3, 50)` retries up to 3× and aborts immediately if sequence changes mid-retry.
  5. **`AppPreferences` Fault Injection (`ADR-003`, `GF-003`, `GF-007`)**: Atomic save succeeds, and simulated write failure preserves existing file with zero `.tmp` files left behind.
  6. **Cleanup & Cancellation (`GF-011`, `GF-012`)**: `GetEntryAsync` (found & not-found paths) does not leak secrets; `CsvImportService.Parse` honors pre-cancelled `CancellationToken`.
- **Dependencies**: `TASK-004`
- **Acceptance Criteria**: All 109+ existing tests and all new `M0` tests pass with exit code `0`.

---

## Milestone `M1`: Supply Chain, Packaging Consistency, Installer Fix & Hygiene

### `TASK-006`: Single Version Source (`0.2.2`), MSBuild `NuGetAudit` & Extension Manifest Alignment
- **Milestone**: `M1`
- **Traces**: `REQ-FIX-005`, `REQ-FIX-006`, `REQ-FIX-008`, `ADR-004`, `GF-009`, `GF-013`
- **Modules (2)**: Solution root (`Directory.Build.props`), `SecureAuthenticator/extension/`
- **Target Files**:
  - `SecureAuthenticator/Directory.Build.props` (`<Version>0.2.2</Version>`, `<NuGetAudit>true</NuGetAudit>`, `<NuGetAuditMode>all</NuGetAuditMode>`, `<WarningsAsErrors>NU1901;NU1902;NU1903;NU1904</WarningsAsErrors>`)
  - `SecureAuthenticator/extension/manifest.json` (`version: "0.2.2"`, remove unused `"scripting"` permission)
  - `SecureAuthenticator/extension/package.json` & `package-lock.json` (align version to `0.2.2`)
- **Dependencies**: `M0` Gate Passed
- **Acceptance Criteria**: `dotnet build` passes with `NuGetAudit` active; `extension/manifest.json` has only `["nativeMessaging", "activeTab"]`.

### `TASK-007`: Fix `installer.iss`, Update Stale Docs (`65 MiB`), & Add Offline Doc Bundling + Link Validator
- **Milestone**: `M1`
- **Traces**: `REQ-FIX-006`, `ADR-004`, `GF-002`, `GF-010`, `GF-013`
- **Modules (2)**: `SecureAuthenticator/scripts/`, `docs/`
- **Target Files**:
  - `SecureAuthenticator/scripts/installer.iss` (remove broken `registerbrowser` `[Tasks]`/`[Run]` entry; align fallback `#define MyAppVersion "0.2.2"`)
  - `SecureAuthenticator/scripts/Package-Portable.ps1` (read default `<Version>` from `Directory.Build.props`; assert parity with `extension/manifest.json`; bundle `docs/IMPORT.md` & `docs/SECURITY-REVIEW-2026-09-14.md`; adjust `使用说明.md` relative links if needed; run automated relative `.md` link validator)
  - `SecureAuthenticator/scripts/Package-ProtectedInstaller.ps1` (read default `<Version>` from `Directory.Build.props`; bundle `docs/IMPORT.md` & `docs/SECURITY-REVIEW-2026-09-14.md`; run relative `.md` link validator)
  - `docs/PORTABLE.md` & `docs/IMPORT.md` (update stale `4 MiB` → `65 MiB`)
- **Dependencies**: `TASK-006`
- **Acceptance Criteria**: `Package-Portable.ps1` produces `0.2.2` ZIP with zero broken offline markdown links; `installer.iss` contains zero references to `-Browser All`.

### `TASK-008`: Harden `Build.ps1 -RequireNode` & CI Supply Chain (`.github/workflows/build.yml`)
- **Milestone**: `M1`
- **Traces**: `REQ-FIX-005`, `ADR-004`, `GF-009`
- **Modules (2)**: `SecureAuthenticator/scripts/`, `.github/workflows/`
- **Target Files**:
  - `SecureAuthenticator/scripts/Build.ps1` (add `[switch]$RequireNode`; throw if `node` missing when `-RequireNode` is set)
  - `SecureAuthenticator/scripts/Package-Portable.ps1` (add `[switch]$RequireNode` and forward to `Build.ps1`)
  - `.github/workflows/build.yml` (pin `actions/checkout`, `actions/setup-dotnet`, `actions/setup-node`, `actions/upload-artifact` to full commit SHAs; add `permissions: { contents: read }`, `timeout-minutes: 20`, `concurrency`; add `npm audit --omit=dev --audit-level=high` in `working-directory: SecureAuthenticator/extension`; run `./SecureAuthenticator/scripts/Package-Portable.ps1 -RequireNode`)
- **Dependencies**: `TASK-006`
- **Acceptance Criteria**: Local `Build.ps1 -RequireNode` and `npm audit --omit=dev --audit-level=high` in `SecureAuthenticator/extension/` pass; workflow YAML valid with pinned SHAs.

### `TASK-009`: Repository Hygiene Cleanup
- **Milestone**: `M1`
- **Traces**: `REQ-FIX-008`, `ADR-004`, `GF-013`
- **Modules (2)**: `SecureAuthenticator/src/`, `SecureAuthenticator/browser/`
- **Scope**: Delete 6 empty template `Class1.cs` files (`Core`, `Crypto`, `Totp`, `Vault`, `Backup`, `License`), `SecureAuthenticator/src/SecureAuthenticator.WinUI/nav.log`, `SecureAuthenticator/src/SecureAuthenticator.WinUI/screenshot.png`, and empty directory `SecureAuthenticator/browser/`.
- **Dependencies**: `TASK-007`, `TASK-008`
- **Acceptance Criteria**: Full `Package-Portable.ps1 -RequireNode` passes after cleanup; archived prototype folders & `WinUINotes/` remain untouched.

---

## Isolated Unapproved Tasks (`OPT` — Do Not Execute in Phase 8)

| Task ID | Traces | Scope | Status |
| :--- | :--- | :--- | :---: |
| `TASK-OPT-001` | `REQ-PROP-001` | Pro tier & Activation System integration | Unapproved / Deferred |
| `TASK-OPT-002` | `REQ-PROP-002` | Live camera QR scanning | Unapproved / Deferred |
| `TASK-OPT-003` | `REQ-PROP-003` | Browser domain matching & autofill | Unapproved / Deferred |
| `TASK-OPT-004` | `REQ-PROP-004` | Signed MSIX & Extension Store publishing | Unapproved / Deferred |
| `TASK-OPT-005` | `REQ-PROP-005` | Multi-language (`en-US`/`zh-CN`) UI localization | Unapproved / Deferred |
| `TASK-OPT-006` | `REQ-PROP-006` | Full `MainWindow` MVVM decomposition | Unapproved / Deferred |
| `TASK-OPT-007` | `REQ-PROP-007` | Archive/remove legacy prototype & `WinUINotes/` | Unapproved / Deferred |
| `TASK-OPT-008` | `REQ-FIX-010` (`A06`) | Authenticode signing integration (`signtool` + trusted cert) | Deferred (Disclose `NotSigned`) |
