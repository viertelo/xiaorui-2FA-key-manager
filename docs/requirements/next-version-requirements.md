# Next-Version Requirements (EGM Phase 13)

> **Governance Mode**: EGM Mode B — Phase 13 (Next-Version Iteration Planning)  
> **Baseline**: `Secure Authenticator v0.2.2` (Phases 0–12 Complete)  
> **Rule**: Strictly separated into **Bug Fixes & Maintenance**, **Enhancements**, and **RFC Architecture Change Proposals**. No item below is approved for implementation until scheduled and signed off in the next cycle.

---

## 1. Bug Fixes & Maintenance (`NEXT-BUG-*`)

Low-risk hygiene, documentation sync, and edge-case test additions carried over from Phase 9–12 findings:

| ID | Origin | Description | Priority |
| :--- | :---: | :--- | :---: |
| `NEXT-BUG-001` | `DRIFT-004`–`006` | Refresh Phase 0 baseline snapshots (`docs/SITEMAP.md`, `SecureAuthenticator/README.md`) to `v0.2.2` and promote `ADR-001..004` status headers from `Proposed` to `Accepted / Implemented`. | Low |
| `NEXT-BUG-002` | `KI-005` / `RISK-009` | Review and update repository root `LICENSE` copyright attribution (currently `Copyright (c) 2017 Microsoft Docs` from original WinUI sample). | Low |
| `NEXT-BUG-003` | Phase 10 §1.8, §1.15 | Remove unused legacy `VaultConfig` model from `Core` (or document its archive status) and delegate `VaultService` default DB path to `AppPaths.VaultPath` to eliminate path duplication. | Low |
| `NEXT-BUG-004` | Phase 10 §1.1, §3 | Guard negative Unix timestamps in `TotpGenerator.GetRemainingSeconds`, and add targeted edge-case tests for `CryptoService` bounds, `ImportFile` UTF-16 BE/UTF-8 BOM, `AppPreferences` corrupt JSON fallback, `VaultService` 5s `SQLITE_BUSY` translation, and `EntryRow` time-step caching. | Low |

---

## 2. Enhancements (`NEXT-ENH-*`)

Feature and delivery improvements that preserve the existing security model and IPC trust boundary:

| ID | Origin | Description | Priority |
| :--- | :---: | :--- | :---: |
| `NEXT-ENH-001` | `KI-001` / `A06` / `TASK-OPT-008` | Provision a trusted Authenticode code-signing certificate (`.pfx` or cloud signing service via `build.secrets.local.json` / CI OIDC) and sign `SecureAuthenticator.WinUI.exe`, `SecureAuthenticator.BrowserHost.exe`, and `Setup.exe`. | High (Pre-Public Release) |
| `NEXT-ENH-002` | `KI-003` | Execute and document the manual cross-browser acceptance matrix (Chrome, Edge, Firefox sideloading, `Register-BrowserHost.ps1`, live tab QR scan, lock rejection, cancel/timeout) and add automated unit tests for `extension/popup.js`. | Medium |
| `NEXT-ENH-003` | `KI-004` / `RISK-007` | Execute `Package-ProtectedInstaller.ps1 -RequireNode` locally and run clean Windows 10 (2004+) & Windows 11 VM smoke tests for both `-SkipThemida` and Themida `.tmd` builds. | Medium |
| `NEXT-ENH-004` | `REQ-PROP-005` | Restore multi-language UI localization (`zh-CN` / `en-US`) using `Strings/*.resw` and a clean `Localizer` helper. | Medium |
| `NEXT-ENH-005` | `REQ-PROP-002` | Add live camera QR code scanning (with explicit user camera permission and immediate frame buffer zeroing). | Low |
| `NEXT-ENH-006` | `REQ-PROP-006` | Decompose `MainWindow.xaml.cs` code-behind into testable ViewModels and services while preserving `DispatcherQueue` boundaries. | Low |
| `NEXT-ENH-007` | `REQ-PROP-007` | Decide whether to remove or move archived `WinUINotes/` and excluded prototype folders (`Views/`, `ViewModels/`, `Helpers/`, `MainPage.xaml*`) to a separate archive branch. | Low |

---

## 3. RFC Architecture Change Proposals (`RFC-*`)

> [!IMPORTANT]
> Every `RFC-*` below alters trust boundaries, external protocols, packaging models, or storage schemas. Each requires a formal ADR, threat-model review, and explicit user approval before any code is written.

| RFC ID | Origin | Proposal Summary | Architectural Impact |
| :--- | :---: | :--- | :--- |
| `RFC-001` | `REQ-PROP-001` | **Pro Tier & Zero-Knowledge Activation System**: Integrate signed offline/online license token verification (`Product`, `Plan`, `LicenseId`, `InstallationId`, `Entitlements`) while guaranteeing zero TOTP/vault data ever leaves the device. | Introduces outbound activation endpoint, asymmetric public-key verification, and removes `MockLicenseClient` stub. Requires Activation System API & pubkey spec. |
| `RFC-002` | `REQ-PROP-003` | **Browser Domain Matching, OTP Retrieval & User-Confirmed Autofill**: Extend Native Messaging IPC beyond `add_otp` to support user-confirmed single-code fill. | **Major Threat-Model Change**: Expands IPC from write-only (`add_otp`) to OTP-emitting; requires strict per-request desktop confirmation, origin binding, anti-clickjacking, and same-user process threat analysis. |
| `RFC-003` | `REQ-PROP-004` | **Signed MSIX & Browser Extension Store Publishing**: Transition or add MSIX package identity alongside unpackaged x64 deployment and publish extension to Chrome Web Store / Edge Add-ons / AMO. | Changes app identity, `%LOCALAPPDATA%` virtualization, and fixed extension IDs (simplifying `Register-BrowserHost.ps1`). |
| `RFC-004` | Audit §5 | **Per-Record Encrypted Storage / Chunked Backup Pagination**: If Pro users exceed `CapacityLimits.MaximumEntries` (`10,000`) or large-vault latency becomes noticeable, design Vault v3 per-record encryption with schema migration. | Breaking storage format upgrade (`Vault v2` → `Vault v3`); requires full migration, rollback, and multi-hardware KDF benchmarks. |
