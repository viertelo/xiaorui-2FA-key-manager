# Repository SITEMAP (EGM Phase 0 Knowledge Map)

> **Governance Mode**: EGM Mode B — Synchronized to `v0.2.2` (Phases 0–13 Complete)  
> **Baseline Commit**: `603f092` (`main`) + `v0.2.2` Hardening Release  
> **Updated Date**: 2026-12-25

---

## 1. Repository Topology

| Path | Role | Status | Contract |
| :--- | :--- | :--- | :--- |
| `SecureAuthenticator/` | Primary Windows 2FA product (.NET 10 / C# 14 / WinUI 3) | **Active** | [SecureAuthenticator/README.md](../SecureAuthenticator/README.md) |
| `SecureAuthenticator/src/` | 8 C# projects (Core, Crypto, Totp, Vault, Backup, License, BrowserHost, WinUI) | **Active** (1 shim) | [SecureAuthenticator/src/README.md](../SecureAuthenticator/src/README.md) |
| `SecureAuthenticator/extension/` | Manifest V3 browser extension (local QR scan + Native Messaging) | **Active** | [SecureAuthenticator/extension/README.md](../SecureAuthenticator/extension/README.md) |
| `SecureAuthenticator/scripts/` | Build, portable ZIP, Inno Setup + Themida installer, host registration | **Active** | [SecureAuthenticator/scripts/README.md](../SecureAuthenticator/scripts/README.md) |
| `SecureAuthenticator/tests/` | Zero-dependency .NET regression suite + Node QR & PowerShell verification | **Active** | [SecureAuthenticator/tests/README.md](../SecureAuthenticator/tests/README.md) |
| `SecureAuthenticator/browser/` | Empty directory | **Empty / Unused** | Candidate for cleanup in later phase |
| `SecureAuthenticator/artifacts/` | Local build/publish/installer outputs (`*.zip`, `*-Setup.exe`, staging dirs) | **Gitignored Output** | `.gitignore:45` |
| `SecureAuthenticator/publish_output/` | Legacy pre-refactor publish output | **Gitignored / Archived** | `.gitignore:259` |
| `docs/` | Technical docs, guides, prior audit reports, and EGM governance docs | **Active** | [docs/README.md](./README.md) |
| `audit/2026-09-15/` | Independent synthetic-data audit probe & regression records | **Historical Evidence** | [audit/2026-09-15/README.md](../audit/2026-09-15/README.md) |
| `.github/workflows/build.yml` | Windows CI pipeline running `Package-Portable.ps1` | **Active** | Portable ZIP artifact only |
| `WinUINotes/` | Historical Microsoft WinUI 3 tutorial sample | **Legacy / Unrelated** | Excluded from `SecureAuthenticator.slnx` |
| `build.secrets.example.json` | Public template for local Themida / code-signing / installer config | **Active Template** | Tracked in Git |
| `build.secrets.local.json` | Local confidential build secrets (Themida/signing paths) | **Gitignored Secret** | `.gitignore:267` (`*.local.json`) — never read/commit |
| `docs/CONFIDENTIAL_BUILD_SECRETS.local.md` | Local confidential build documentation | **Gitignored Secret** | `.gitignore:268` (`*.local.md`) — never read/commit |

---

## 2. Module Dependency Graph

```mermaid
flowchart TD
    WinUI["SecureAuthenticator.WinUI (WinExe, net10.0-windows10.0.26100.0)"]
    BrowserHost["SecureAuthenticator.BrowserHost (Exe, net10.0)"]
    Extension["extension/ (MV3 JS + jsQR 1.4.0)"]
    Backup["SecureAuthenticator.Backup (net10.0)"]
    Vault["SecureAuthenticator.Vault (net10.0)"]
    Totp["SecureAuthenticator.Totp (net10.0)"]
    Crypto["SecureAuthenticator.Crypto (net10.0)"]
    License["SecureAuthenticator.License (net10.0, Obsolete Shim)"]
    Core["SecureAuthenticator.Core (net10.0)"]
    Tests["SecureAuthenticator.Tests (Exe, net10.0)"]

    Extension -->|"Native Messaging (stdin/stdout 4B LE)"| BrowserHost
    BrowserHost -->|"Named Pipe (CurrentUserOnly)"| WinUI

    WinUI --> Core
    WinUI --> Crypto
    WinUI --> Vault
    WinUI --> Backup
    WinUI --> Totp

    BrowserHost --> Core
    Backup --> Crypto
    Backup --> Core
    Backup --> Totp
    Vault --> Core
    Vault --> Totp
    Crypto --> Core
    Totp --> Core
    License --> Core

    Tests --> Vault
    Tests --> Crypto
    Tests --> Backup
```

> [!NOTE]
> `SecureAuthenticator.License` (`MockLicenseClient`) is compiled in `SecureAuthenticator.slnx` but **not referenced** by `SecureAuthenticator.WinUI` or `SecureAuthenticator.Tests`.

---

## 3. Verified Feature Matrix (Real vs. Unimplemented)

Every item below was verified directly against source code (not solely from `README.md`).

| Capability | Status | Code Evidence | Notes / Gaps |
| :--- | :---: | :--- | :--- |
| Master password setup / unlock / lock / change (12–1024 chars) | **Implemented** | `VaultService.cs:69-120`, `MainWindow.xaml.cs:105-120,335-374` | Argon2id (64 MiB, 3 passes, 4 lanes, 32B salt) + random 32B Vault key wrapped with AES-256-GCM; password change rotates data key |
| Encrypted SQLite Vault v2 (`SecureVault` single-row Header + Payload) | **Implemented** | `VaultService.cs:37-63`, `CryptoService.cs:30-59` | Entire entry list serialized as JSON and encrypted via AES-256-GCM (`nonce[12] \|\| tag[16] \|\| ciphertext`) |
| Legacy prototype DB migration (`Configs`/`Entries` → `SecureVault`) | **Implemented** | `VaultService.cs:45-53,96-168` | Transactional migration on first valid unlock; capacity limits unified in `CapacityLimits.cs` (A01 fix in `65aff1c`) |
| RFC 6238 TOTP (SHA1/SHA256/SHA512, 6/8 digits, 30/60s) | **Implemented** | `TotpGenerator.cs:6-36`, `Base32Encoding.cs`, `OtpAuthParser.cs` | Strict canonical Base32 & URI validation; verified against RFC 6238 vectors in `Tests/Program.cs:40-57` |
| Account CRUD, search, pin/favorite, 1s countdown | **Implemented** | `MainWindow.xaml.cs:126-267` | Free tier hard-coded display `10` limit (`CountLabel.Text = "{_all.Count} / 10 · Free"`) |
| QR image import (`.png`/`.jpg`/`.jpeg`/`.bmp`) | **Implemented** | `MainWindow.xaml.cs:268-292` | `ZXing.Net` 0.16.11, 20 MiB / 25 MP caps, pixel buffer zeroed in `finally` |
| Encrypted `.sav` export & atomic merge restore | **Implemented** | `BackupService.cs:10-75`, `MainWindow.xaml.cs:293-334` | Independent password (12–1024 chars); atomic temp-file write on export |
| CSV/TSV (incl. Bitwarden TOTP) & legacy Xiaorui `.sav` import | **Implemented** | `CsvImportService.cs`, `XiaoruiBackup.cs`, `ImportFile.cs` | Unified `CapacityLimits.MaximumFileBytes` (65 MiB) |
| Windows lock/suspend auto-lock, idle auto-lock, 30s clipboard clear | **Implemented** | `NativeSecurity.cs:1-37`, `MainWindow.xaml.cs:155-185` | Uses `WTSRegisterSessionNotification`, `GetLastInputInfo`, `ClipboardSequence`, `IsAllowedInHistory=false` |
| Portable mode (`portable.mode` → `./Data`) | **Implemented** | `AppPaths.cs:5-15`, `Package-Portable.ps1` | Standard mode uses `%LOCALAPPDATA%\SecureAuthenticator`; env override `SECUREAUTHENTICATOR_VAULT_PATH` |
| Browser extension local QR scan → Native Messaging → Desktop confirm | **Implemented** | `extension/popup.js`, `BrowserHost/Program.cs`, `BrowserBridge.cs`, `MainWindow.xaml.cs:48-71` | `CurrentUserOnly` Named Pipe; 64 KiB frame cap; desktop confirm required; cross-browser manual acceptance not yet claimed |
| Inno Setup 6 + Themida protected installer pipeline | **Implemented (Scripted)** | `scripts/Package-ProtectedInstaller.ps1`, `scripts/installer.iss` | Optional 7-Zip SFX fallback; Themida requires local `.tmd` & `build.secrets.local.json`; Authenticode code signing not yet enabled |
| License / Pro activation | **Unimplemented** | `MockLicenseClient.cs:1-9` (`[Obsolete]`) | Always returns `false`; not wired into WinUI |
| Camera QR scanning | **Unimplemented** | `README.md:92` | No camera capture code in `WinUI` |
| Browser OTP retrieval / autofill | **Unimplemented** | `BrowserHost/Program.cs:17`, `MainWindow.xaml.cs:55-60` | Only `ping`, `get_status`, `add_otp` supported |
| Signed MSIX / Extension Store distribution | **Unimplemented** | `SecureAuthenticator.WinUI.csproj:13` (`WindowsPackageType=None`) | Unpackaged self-contained deployment only |
| Localization (`Strings/en-US`, `zh-CN`, `Helpers/Localizer.cs`) | **Excluded / Archived** | `SecureAuthenticator.WinUI.csproj:31-32` | `Helpers/**/*.cs` excluded from compilation; UI strings in `MainWindow.xaml.cs` are hardcoded Chinese |

---

## 4. Technical & Hygiene Status (`v0.2.2`)

1. **Toolchain**: `.NET SDK 10.0.405` installed matching `global.json` (`10.0.300`, `rollForward: latestFeature`); `Node.js v24.22.1` verified.
2. **Version Single Source**: Unified at `0.2.2` across `Directory.Build.props`, `extension/manifest.json`, `package.json`, `package-lock.json`, `installer.iss`, `Package-Portable.ps1`, `Package-ProtectedInstaller.ps1`, and `Verify-Portable.ps1`.
3. **Repository Hygiene**: Removed 6 dead `Class1.cs` templates, `VaultConfig.cs`, `nav.log`, `screenshot.png`, and empty `SecureAuthenticator/browser/`. Archived prototype folders (`Views/`, `ViewModels/`, `Helpers/`, `MainPage.xaml*`) and `WinUINotes/` remain excluded from build.
4. **Audit Remediation (`docs/审计与修复建议-2026-09-15.md`)**: `A01`–`A05`, `A07`–`A08` (plus Phase 4 `GF-001`–`014` and Phase 10 `CQ-001`–`011`) are implemented and verified (`159` automated checks + `jsQR` + live `Verify-Portable.ps1` + `NuGetAudit` + `npm audit`). `A06` (Authenticode signing) remains disclosed as `NotSigned` (`KI-001`).
5. **Secrets Hygiene**: `build.secrets.local.json` and `docs/CONFIDENTIAL_BUILD_SECRETS.local.md` are verified gitignored (`.gitignore:267-268`).

---

## 5. Existing Documentation Index

- Product overview: [README.md](../README.md)
- Security model & threat boundaries: [SECURITY.md](../SECURITY.md)
- Original full design spec: [Secure Authenticator — 完整开发设计文档.md](../Secure%20Authenticator%20—%20完整开发设计文档.md)
- Historical dev notes: [2fas开发说明文档20260819.md](../2fas开发说明文档20260819.md)
- Technical guides & prior audits: [docs/README.md](./README.md)
