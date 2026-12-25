# Requirements Analysis (EGM Phase 1)

> **Governance Mode**: EGM Mode B — Phase 1 (Requirements Analysis)  
> **Baseline Commit**: `603f092` (`main`)  
> **Status**: Draft — Pending User Confirmation  
> **Execution Strategy**: Collect and converge all confirmed defect fixes and hardening requirements across Phases 1–7, then execute in one controlled, verified pass in Phase 8 (no piecemeal code edits).

---

## 1. Scope & Governance Objectives

`Secure Authenticator` is an open-source, local-first, offline-capable Windows 2FA/TOTP desktop authenticator built on **.NET 10 / C# 14 / WinUI 3 (Windows App SDK 1.8)** with a companion **Manifest V3 browser extension** and **Native Messaging Host**.

This Phase 1 specification separates:
1. **Confirmed Baseline Requirements (`REQ-BASE-*`)**: Core product behavior already implemented and verified in Phase 0 that must be preserved without regression.
2. **Confirmed Remediation & Hardening Requirements (`REQ-FIX-*`)**: Evidence-backed defects and engineering gaps identified in the 2026-09-15 audit (`A02`–`A08`, noting `A01` was addressed in `65aff1c`) plus Phase 0 repository/toolchain findings, queued for unified remediation in Phase 8.
3. **Proposed / Unapproved Requirements (`REQ-PROP-*`)**: Future product capabilities from the original design spec not yet approved for this governance cycle.

---

## 2. Confirmed Baseline Requirements (`REQ-BASE-*`)

| ID | Category | Requirement | Status | Verification Source |
| :--- | :--- | :--- | :---: | :--- |
| `REQ-BASE-001` | Crypto & Vault | Master password (12–1024 chars) derives a 32-byte KEK via Argon2id (`64 MiB`, 3 passes, 4 lanes, 32-byte salt) wrapping a random 32-byte Vault key via AES-256-GCM. Entire entry set is encrypted in a single-row SQLite `SecureVault` table. | Confirmed | `VaultService.cs`, `CryptoService.cs` |
| `REQ-BASE-002` | Key Rotation | Changing the master password must verify the current password, generate a fresh random 32-byte Vault key, and re-encrypt the payload atomically in one transaction so any captured old data key cannot decrypt the new payload. | Confirmed | `VaultService.cs`, `Tests/Program.cs` |
| `REQ-BASE-003` | Legacy Migration | First valid unlock of a legacy prototype database (`Configs`/`Entries`) must transactionally migrate all valid entries to Vault v2 while honoring unified `CapacityLimits`, rolling back completely on any failure. | Confirmed | `VaultService.cs`, `CapacityLimits.cs` |
| `REQ-BASE-004` | TOTP Engine | Support RFC 6238 TOTP with `SHA1`/`SHA256`/`SHA512`, `6`/`8` digits, `30`/`60`s period, strict canonical Base32 decoding, and strict `otpauth://totp/` URI validation. | Confirmed | `TotpGenerator.cs`, `Base32Encoding.cs`, `OtpAuthParser.cs` |
| `REQ-BASE-005` | Free Tier Limit | Enforce the offline Free cap (max 10 accounts on add/merge import) at the service layer while allowing read/edit/delete/export of existing accounts. | Confirmed | `VaultService.cs`, `MainWindow.xaml.cs` |
| `REQ-BASE-006` | Backup & Import | Support encrypted `.sav` v1 export/import with independent backup password (12–1024 chars), atomic temp-file export, atomic merge import (rejecting duplicates or cap overflow as a whole), plus CSV/TSV (incl. Bitwarden TOTP) and legacy Xiaorui `.sav` import. | Confirmed | `BackupService.cs`, `CsvImportService.cs`, `XiaoruiBackup.cs`, `ImportFile.cs` |
| `REQ-BASE-007` | Desktop Security | Auto-lock on Windows session lock (`WTS_SESSION_LOCK`), suspend (`PBT_APMSUSPEND`), and configurable idle timeout (`1`/`5`/`15`/`30` min or never); clear copied OTP after 30s without clobbering newer clipboard content (`IsAllowedInHistory=false`, `IsRoamable=false`). | Confirmed | `NativeSecurity.cs`, `MainWindow.xaml.cs` |
| `REQ-BASE-008` | QR & Browser Bridge | Support local QR image import (`ZXing.Net`, ≤20 MiB / ≤25 MP) and user-triggered MV3 extension local QR scan (`jsQR`) → Native Messaging (`BrowserHost`) → `CurrentUserOnly` Named Pipe (`≤64 KiB` frames) → mandatory desktop confirmation (`ping`/`get_status`/`add_otp` only). | Confirmed | `extension/popup.js`, `BrowserHost/Program.cs`, `BrowserBridge.cs`, `MainWindow.xaml.cs` |
| `REQ-BASE-009` | Delivery Modes | Support self-contained x64 Portable ZIP (`portable.mode` → `./Data`) and Inno Setup 6 installer (`%LOCALAPPDATA%\SecureAuthenticator`, preserving user data on upgrade, optional Themida protection via gitignored `build.secrets.local.json`). | Confirmed | `AppPaths.cs`, `Package-Portable.ps1`, `Package-ProtectedInstaller.ps1`, `installer.iss` |
| `REQ-BASE-010` | Privacy & Zero-Leak | Zero telemetry, zero cloud sync, zero plaintext secrets/passwords/URIs in logs, and strict `.gitignore` isolation for `*.local.json` / `*.local.md` build secrets. | Confirmed | `SECURITY.md`, `.gitignore` |

---

## 3. Confirmed Remediation & Hardening Requirements (`REQ-FIX-*`)

All items below are confirmed defects or engineering gaps queued for unified resolution in Phase 8 (after architecture design & Goldfish review):

| ID | Origin | Priority | Requirement | Acceptance Criteria |
| :--- | :---: | :---: | :--- | :--- |
| `REQ-FIX-001` | `A02` | **P2 (High)** | Eliminate UI-thread blocking caused by synchronous SQLite I/O (`VaultService`) and heavy parsing/decoding (`CsvImportService`, `ZXing.Net`). Use a serialized background work queue with bounded busy timeout and lock-generation cancellation so lock requests immediately invalidate queued writes. | Under simulated 2s SQLite write lock or large CSV/QR decode, UI thread remains responsive; lock clears UI immediately and prevents queued writes from committing. |
| `REQ-FIX-002` | `A03` | **P2 (High)** | Introduce strict persistence/backup DTOs with `[JsonRequired]` for `Algorithm`, `Digits`, and `Period` in Vault v2 and `.sav` v1 backups, eliminating silent fallback to default TOTP parameters on missing fields. Preserve explicit default-filling only for legacy migration and CSV import. | Missing, `null`, wrong-type, or malformed `algorithm`/`digits`/`period` in `.sav` v1 or Vault v2 payload is rejected atomically; legacy migration & CSV still pass. |
| `REQ-FIX-003` | `A04` | **P2 (High)** | Separate master password change from preference persistence (or report partial-success outcome explicitly), clear password controls immediately upon password change success, and update in-memory `_preferences` only after atomic disk write succeeds. | Injected `settings.json` write failure after password change reports exact partial state; new password unlocks vault; in-memory preferences match persisted state. |
| `REQ-FIX-004` | `A05` | **P2 (High)** | Replace wall-clock `DateTimeOffset.UtcNow` clipboard expiry with monotonic clock (`Environment.TickCount64`), add bounded short retry on window close while re-checking `ClipboardSequence`, and abstract clock/clipboard behind testable interfaces. | Simulated UTC clock jump does not extend 30s expiry; transient clipboard contention on close retries within bound without overwriting newer user clipboard content. |
| `REQ-FIX-005` | `A07` | **P3 (Medium)** | Harden CI workflow (`.github/workflows/build.yml`) and supply-chain verification: pin GitHub Actions to full commit SHAs, declare minimal `permissions: { contents: read }`, add timeout/concurrency, ensure Node.js is installed so `Verify-Qr.cjs` is mandatory (fail if missing in release/CI), and integrate NuGet/npm vulnerability audit checks. | CI workflow runs with pinned SHAs, minimal permissions, mandatory QR verification, and automated dependency audit gate. |
| `REQ-FIX-006` | `A08` + Phase 0 | **P3 (Medium)** | Establish a single source of truth for product version (`0.2.x`) across `Directory.Build.props`, `Package-Portable.ps1`, `Package-ProtectedInstaller.ps1`, and `installer.iss` (explicitly documenting extension versioning), bundle all docs referenced by `SECURITY.md` into the Portable ZIP, and verify offline internal links. | All version metadata aligns to one source; every markdown link inside packaged `SECURITY.md` / `使用说明.md` resolves cleanly offline. |
| `REQ-FIX-007` | Audit §5 | **P3 (Medium)** | Improve runtime efficiency and defensive cleanup: cache TOTP code per time-step in `EntryRow.Refresh` (only recomputing on step boundary/copy/clock change), ensure all temporary `AuthenticatorEntry` copies and `ImportFile` buffers are cleared across all error paths, and add observable shutdown completion to `BrowserBridge`. | Benchmark/unit tests verify time-step caching without extending secret lifetime; `BrowserBridge.Dispose` cleanly terminates listener; error paths zero sensitive copies. |
| `REQ-FIX-008` | Phase 0 + Audit §5 | **P3 (Medium)** | Clean up repository & manifest hygiene: remove unused `"scripting"` permission from `extension/manifest.json` (if confirmed unused), remove leftover template `Class1.cs` files, `src/SecureAuthenticator.WinUI/nav.log`, `screenshot.png`, and empty `SecureAuthenticator/browser/`. | Clean manifest permissions; zero dead template/debug files in `src/`; all builds and tests pass. |
| `REQ-FIX-009` | Phase 0 | **P2 (Env)** | Resolve `.NET SDK` toolchain alignment (`global.json` requests `10.0.300` with `rollForward: latestFeature` vs. host `.NET 11.0.101`) so local build and regression tests run reliably without manual workarounds. | `dotnet build` and `SecureAuthenticator.Tests` execute cleanly on the developer host and CI. |
| `REQ-FIX-010` | `A06` | **P2 (Release)** | Establish Authenticode code-signing integration for `SecureAuthenticator.WinUI.exe`, `SecureAuthenticator.BrowserHost.exe`, and installer `.exe` (or formally document waiver/deferral if no signing certificate is provisioned yet). | Either clean-machine Authenticode verification succeeds, or `GO/NO-GO` release checklist explicitly discloses `NotSigned` status. |

---

## 4. Proposed / Unapproved Requirements (`REQ-PROP-*`)

> [!IMPORTANT]
> The items below are **Proposed** only. They will NOT be designed into mandatory milestones or implemented unless explicitly approved by the user.

| ID | Feature | Source | Current State |
| :--- | :--- | :--- | :--- |
| `REQ-PROP-001` | Pro tier & Activation System integration (unlimited accounts, signed token verification, zero-knowledge license protocol) | Original design doc §3–§4, `DEVELOPMENT.md` | `MockLicenseClient` stub only; requires server API/pubkey spec |
| `REQ-PROP-002` | Live camera QR code scanning | Original design doc, `README.md` | Not implemented |
| `REQ-PROP-003` | Browser domain matching, OTP retrieval, and user-confirmed autofill | `DEVELOPMENT.md` | Not implemented (IPC intentionally read-free today) |
| `REQ-PROP-004` | Signed MSIX packaging & Browser Extension Store distribution | `README.md`, `DEVELOPMENT.md` | Unpackaged x64 self-contained only |
| `REQ-PROP-005` | Multi-language UI localization (`zh-CN` / `en-US`) restoration | `Strings/*.resw`, excluded `Helpers/Localizer.cs` | Excluded from compilation; `MainWindow.xaml.cs` is hardcoded Chinese |
| `REQ-PROP-006` | Decompose `MainWindow.xaml.cs` monolith into testable ViewModels / Services | Audit §5 | Deferred unless required by `REQ-FIX-001`–`004` |
| `REQ-PROP-007` | Archive/remove legacy prototype files (`Views/`, `ViewModels/`, `Helpers/`, `MainPage.xaml*`) and `WinUINotes/` | `README.md`, Audit §5 | Retained for reference, excluded from build |
