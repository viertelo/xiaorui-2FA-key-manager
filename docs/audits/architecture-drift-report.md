# Architecture & Documentation Drift Report (EGM Phase 12)

> **Governance Mode**: EGM Mode B — Phase 12 (Architecture & Doc Drift Check)  
> **Audit Date**: 2026-12-25  
> **Code & Existing Doc Edits Made**: **Zero** (strictly read-only audit)  
> **Comparison Scope**: Converged Phase 3/5 Architecture (`docs/architecture/*`, `docs/adr/ADR-001..004`), Phase 0 Knowledge Map (`docs/SITEMAP.md`, directory `README.md`s), `AGENTS.md` vs. actual Phase 8 + Phase 10.5 implementation (`v0.2.2`).

---

## 1. Drift Summary

| Classification | Count | Summary |
| :--- | :---: | :--- |
| **Approved Change** | **3** | Phase 8 (`M0`+`M1`) implementation + Phase 10.5 (`CQ-001`–`CQ-011`) hardening + `ConvertFrom-Json -AsHashtable` fix |
| **Unapproved Drift** | **0** | Zero unapproved architectural, dependency, permission, or scope deviations |
| **Documentation Drift** | **3** | Phase 0 baseline snapshots (`docs/SITEMAP.md`, `SecureAuthenticator/README.md`) & `ADR-001..004` `Status: Proposed` headers lag behind `v0.2.2` |
| **Implementation Gap** | **0** | All approved `M0`+`M1` (`REQ-FIX-001`–`009`, `GF-001`–`014`, `CQ-001`–`011`) implemented and verified; `OPT` items intentionally isolated |
| **Unverified** | **3** | Local `Package-ProtectedInstaller.ps1` + Themida clean-VM smoke (`KI-004`), cross-browser manual matrix (`KI-003`), remote GitHub Actions live run |

---

## 2. Detailed Drift Ledger

| ID | Classification | Artifact / Code Location | Observation | Action / Disposition |
| :--- | :---: | :--- | :--- | :--- |
| `DRIFT-001` | **Approved Change** | `VaultService.cs`, `MainWindow.xaml.cs`, `ClipboardGuard.cs`, `BackupService.cs`, `BrowserBridge.cs`, `NativeSecurity.cs`, `extension/popup.js`, `Package-ProtectedInstaller.ps1`, `Verify-Portable.ps1` | Phase 10.5 (`CQ-001`–`CQ-011`) tightened post-`Load` generation check, `Reload()` session check, `Qr_Click` `Task.Run` pre-start cancel zeroing, `ClearOnLock()` immediate TTL expiry, raw IPC buffer zeroing, `popup.js` `try/finally`, `NativeSecurity` subclass rollback, `BackupService` non-string `"format"`, installer `-SkipThemida`/parity/`README.md` exclusion, and `Verify-Portable.ps1` dynamic version. | Explicitly approved by user (Option A) and verified (`149/149` checks + live Portable/IPC). |
| `DRIFT-002` | **Approved Change** | `SecureAuthenticator/scripts/Package-Portable.ps1:19` | Uses `ConvertFrom-Json -AsHashtable` to parse `package-lock.json` v3 empty-string root key `""`. | Minimal bugfix required for PowerShell JSON parser compatibility; verified `Passed`. |
| `DRIFT-003` | **Approved Change** | `SecureAuthenticator/src/SecureAuthenticator.WinUI/MainWindow.xaml.cs:34` | `NativeSecurity` callback runs `App.Vault.Lock()` synchronously in WndProc and dispatches `LockVault()` via `DispatcherQueue.TryEnqueue`. | Matches converged `ADR-003` (`GF-006`) and `AGENTS.md` §9. |
| `DRIFT-004` | **Documentation Drift** | `docs/SITEMAP.md` §1, §4 | Written as a Phase 0 baseline snapshot (`603f092`); still lists `0.2.0` vs `0.2.1` drift, 6 `Class1.cs` files, `nav.log`, `screenshot.png`, empty `browser/`, and `.NET 10.0.300` host blocker (all now resolved in `v0.2.2`). | Refresh `docs/SITEMAP.md` snapshot in next maintenance commit / Phase 13 kickoff. |
| `DRIFT-005` | **Documentation Drift** | `SecureAuthenticator/README.md:10,15,24` | Phase 0 directory contract still cites `Version=0.2.0` in `Directory.Build.props`, `browser/` empty directory, and `0.2.0` vs `0.2.1` version note. | Refresh `SecureAuthenticator/README.md` to `0.2.2` single-source status in next maintenance commit. |
| `DRIFT-006` | **Documentation Drift** | `docs/adr/ADR-001..004` headers | All 4 ADRs retain `Status: Proposed (Converged after Phase 4)` even though all 4 have been approved, implemented, and verified in Phase 8 + 10.5. | Promote ADR status headers to `Accepted / Implemented (v0.2.2)` when committing release docs. |
| `DRIFT-007` | **Unverified** | `SecureAuthenticator/scripts/Package-ProtectedInstaller.ps1`, `installer.iss` | Inno Setup 6 + local Themida `.tmd` end-to-end installer execution and clean Windows VM smoke test were not run in automated QA (`KI-004`). | Maintainer to execute locally and smoke-test on clean VM before public installer release. |
| `DRIFT-008` | **Unverified** | `SecureAuthenticator/extension/` | Manual Chrome / Edge / Firefox sideloading and live tab QR scan matrix not run (`KI-003`). | Execute manual browser matrix before claiming cross-browser certification. |
| `DRIFT-009` | **Unverified** | `.github/workflows/build.yml` | SHA-pinned Actions workflow with `contents: read`, `npm audit`, and `Package-Portable.ps1 -RequireNode` has not yet been pushed to trigger a live GitHub Actions `windows-latest` run. | Verify on first PR / push after user approves `git commit` / `git push`. |

---

## 3. Conclusion

- **Architecture Fidelity**: **High** — Zero `Unapproved Drift` and zero `Implementation Gap` against the converged `v0.2.2` governance baseline.
- **Documentation Hygiene**: 3 low-impact `Documentation Drift` items (Phase 0 baseline snapshots and ADR `Proposed` headers) and 3 honestly tracked `Unverified` runtime/remote environments.
