# Known Issues & Disclosures (EGM Phase 9)

> **Governance Mode**: EGM Mode B — Phase 9 (Quality Assurance)  
> **Release**: `v0.2.2`

---

| ID | Severity | Status | Description | Impact & Mitigation |
| :--- | :---: | :---: | :--- | :--- |
| `KI-001` | Medium | **Accepted / Disclosed** (`OQ-004`) | `SecureAuthenticator.WinUI.exe` and `SecureAuthenticator.BrowserHost.exe` are **`NotSigned`** (no Authenticode certificate provisioned). | Windows SmartScreen may warn users on first launch; SHA-256 verifies integrity only, not publisher identity. Disclose explicitly in Phase 11 release notes; wire `signtool` when a trusted certificate is available (`TASK-OPT-008`). |
| `KI-002` | Low | **Resolved (Phase 10.5)** | `Verify-Portable.ps1:1` now reads `<Version>` dynamically from `Directory.Build.props` and passed default-arg execution on `0.2.2`. | Resolved (`CQ-005`). |
| `KI-003` | Medium | **Unverified / Manual Required** | Cross-browser end-to-end manual installation and QR scan acceptance in Chrome, Edge, and Firefox has not been executed in this automated QA pass. | Do not claim full cross-browser manual certification in release notes; `Verify-Qr.cjs` and `Verify-BrowserHost.ps1` verify local `jsQR` decoding and Named Pipe protocol only. |
| `KI-004` | Medium | **Unverified / Local-Only** | `Package-ProtectedInstaller.ps1` (Inno Setup 6 + Themida `.tmd`) was not executed in automated QA to avoid touching local `build.secrets.local.json` / `.tmd` paths. | Maintainer should run `Package-ProtectedInstaller.ps1 -RequireNode` locally and smoke-test the Themida-protected binary on a clean Windows 10/11 VM before public distribution (`RISK-007`). |
| `KI-005` | Low | **Open (Legal Attribution)** | Repository root `LICENSE` retains `Copyright (c) 2017 Microsoft Docs` from the original WinUI tutorial repo (`RISK-009`). | Maintainer should review and clarify copyright attribution before public release. |
