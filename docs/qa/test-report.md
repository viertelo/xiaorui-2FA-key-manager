# QA Test Report (EGM Phase 9)

> **Governance Mode**: EGM Mode B — Phase 9 (Quality Assurance)  
> **Execution Date**: 2026-12-25  
> **Environment**: Windows x64, `.NET SDK 10.0.405`, `Node.js v24.22.1`, `CI=true`  
> **Real User Data Touched**: None (100% isolated synthetic fixtures)

---

## 1. Execution Summary Table

| Check / Command | Status | Root-Cause Category | Real Evidence / Output Summary |
| :--- | :---: | :---: | :--- |
| `dotnet build SecureAuthenticator.slnx -c Release` (via `Package-Portable.ps1 -RequireNode`) | **Passed** | — | 9 projects built, **0 warnings, 0 errors**; MSBuild `NuGetAudit` (`WarningsAsErrors` `NU1901–NU1904`) active |
| `SecureAuthenticator.Tests.dll` (via `Package-Portable.ps1 -RequireNode`) | **Passed** | — | **`SUCCESS: 144 checks passed.`** (120 baseline + 24 new `M0` concurrency/DTO/ClipboardGuard/AppPreferences/CSV-cancel tests) |
| `node SecureAuthenticator/tests/Verify-Qr.cjs` (mandatory `-RequireNode`) | **Passed** | — | `PASS: bundled browser jsQR decodes the generated TOTP QR fixture` |
| `Package-Portable.ps1 -RequireNode` | **Passed** | — | Version parity (`0.2.2`) passed; offline `.md` link validator passed; `SecureAuthenticator-0.2.2-win-x64-portable.zip` created (`726` entries, `0` unsafe files); SHA-256 verified (`2c4b4278d03225a1f00172977746877bb214d3920debcd578ac5ddb32eda875a`) |
| `Verify-Portable.ps1 -ZipPath ...0.2.2-win-x64-portable.zip` | **Passed** | — | Extracted portable WinUI app launched & stayed running; initialized isolated `Data/vault.db` beside executable |
| `Verify-BrowserHost.ps1` (invoked by `Verify-Portable.ps1`) | **Passed** | — | `get_status` → `locked`; `add_otp` rejected (`VAULT_LOCKED`); `get_codes` rejected (`UNSUPPORTED_METHOD`) |
| `dotnet list SecureAuthenticator.slnx package --vulnerable --include-transitive` | **Passed** | — | All 9 projects reported **0 vulnerable packages** |
| `npm audit --omit=dev --audit-level=high` (`SecureAuthenticator/extension`) | **Passed** | — | `found 0 vulnerabilities` |
| `Get-AuthenticodeSignature` on `WinUI.exe` & `BrowserHost.exe` | **Passed (Expected Disclosure)** | — | Both binaries report `Status: NotSigned` (matches `OQ-004` policy; disclosed in `known-issues.md` and Phase 11) |
| `Package-ProtectedInstaller.ps1` (Inno Setup 6 + local Themida `.tmd`) | **Not Run** | Environment / Local Secret | Requires local `build.secrets.local.json` / `.tmd` & Inno Setup run; left for maintainer's local release build |
| Cross-browser manual acceptance (Chrome / Edge / Firefox sideload + live QR scan) | **Not Run** | Manual Acceptance | Not automated in this environment; must be performed manually before claiming cross-browser certification |

---

## 2. Failures Encountered & Fixed During Phase 8 Verification

| Failure | Classification | Resolution |
| :--- | :---: | :--- |
| Initial `Build.ps1` before `.NET 10.0.405` install | **Environment Issue** | User installed `.NET SDK 10.0.405` matching `global.json` (`10.0.300`, `latestFeature`); re-run passed |
| `AppPreferences.Save(badTarget)` threw `UnauthorizedAccessException` outside `Reject()` filter | **Test Case Issue** | Updated `Program.cs` test to catch `IOException or UnauthorizedAccessException`; re-run passed (`144/144`) |
| `Package-Portable.ps1` `ConvertFrom-Json` failed on `package-lock.json` empty-string key `""` | **Code Defect** | Switched to `ConvertFrom-Json -AsHashtable` in `Package-Portable.ps1`; re-run passed |
