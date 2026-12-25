# ADR-004: Single Version Source, Offline Package Docs, Installer Fix & CI Supply-Chain Hardening

- **Status**: `Accepted / Implemented (v0.2.2)` (Converged after Phase 4 Goldfish Review: `GF-002`, `GF-009`, `GF-010`, `GF-013`)
- **Date**: 2026-12-25
- **Addresses**: `REQ-FIX-005` (`A07`), `REQ-FIX-006` (`A08`), `REQ-FIX-008`, `REQ-FIX-009`, `REQ-FIX-010` (`A06`), `TD-005`–`TD-007`, `GF-002`, `GF-009`, `GF-010`, `GF-013`

## Context

- Product versions drifted between `Directory.Build.props` / `extension/manifest.json` / `extension/package.json` / `extension/package-lock.json` (`0.2.0`) and packaging scripts (`0.2.1`).
- Both `Package-Portable.ps1` and `Package-ProtectedInstaller.ps1` copy `SECURITY.md` without `docs/IMPORT.md` and `docs/SECURITY-REVIEW-2026-09-14.md` (`GF-010`), and `docs/PORTABLE.md:41` / `docs/IMPORT.md:3` still document a stale `4 MiB` limit instead of `65 MiB`.
- `installer.iss:95` runs `Register-BrowserHost.ps1 -Browser All` (`Flags: runhidden`), which always fails silently because `Register-BrowserHost.ps1` requires `[ValidateSet('Chrome','Edge','Firefox')]` and mandatory `-ExtensionId` (`GF-002`).
- `.github/workflows/build.yml` uses mutable `@v4` tags, omits `permissions`, runs `Package-Portable.ps1` without `-RequireNode`, and lacks blocking NuGet/npm vulnerability gates (`GF-009`).

## Decision

1. **Single Version Source (`GF-013`)**:
   - Define `<Version>0.2.2</Version>` in `SecureAuthenticator/Directory.Build.props`.
   - `Package-Portable.ps1` and `Package-ProtectedInstaller.ps1` dynamically read `<Version>` from `Directory.Build.props` when `-Version` is omitted, and pass `/DMyAppVersion=$Version` to `installer.iss` (keeping `#ifndef MyAppVersion` fallback aligned to `0.2.2`).
   - Align `SecureAuthenticator/extension/manifest.json`, `SecureAuthenticator/extension/package.json`, and `SecureAuthenticator/extension/package-lock.json` to `0.2.2`, and assert version parity in `Package-Portable.ps1`.
2. **Offline Doc Completeness & Accuracy (`GF-010`, `GF-013`)**:
   - Update stale `4 MiB` import limit to `65 MiB` in `docs/PORTABLE.md:41` and `docs/IMPORT.md:3`.
   - Both `Package-Portable.ps1` and `Package-ProtectedInstaller.ps1` copy `SECURITY.md`, `docs/IMPORT.md`, `docs/SECURITY-REVIEW-2026-09-14.md` (preserving `docs/` relative paths), and `docs/PORTABLE.md` (in Portable ZIP as `使用说明.md`, adjusting relative `../SECURITY.md` links if needed for root placement).
   - Run an automated markdown link validator in both scripts: ignore `http://`, `https://`, `mailto:`, and `#anchor`; strip `#fragment` from relative `.md` targets; fail the build if any referenced `.md` file is missing from the staged package.
3. **Fix Broken Installer Browser-Registration Task (`GF-002`)**:
   - Remove the broken `registerbrowser` `[Tasks]`/`[Run]` entry (`Register-BrowserHost.ps1 -Browser All`) from `SecureAuthenticator/scripts/installer.iss`, since Chrome/Edge extension IDs are assigned only after sideloading (`docs/PORTABLE.md:27-35`). Retain `Register-BrowserHost.ps1` in `{app}` for documented post-install registration.
4. **CI Supply-Chain Hardening (`GF-009`)**:
   - Pin all GitHub Actions (`checkout`, `setup-dotnet`, `setup-node`, `upload-artifact`) in `.github/workflows/build.yml` to full commit SHAs; set `permissions: { contents: read }`, `timeout-minutes: 20`, and `concurrency`.
   - Enable blocking NuGet audit via MSBuild properties in `SecureAuthenticator/Directory.Build.props`: `<NuGetAudit>true</NuGetAudit>`, `<NuGetAuditMode>all</NuGetAuditMode>`, `<WarningsAsErrors>NU1901;NU1902;NU1903;NU1904</WarningsAsErrors>`.
   - Add an `npm audit --omit=dev --audit-level=high` step in `.github/workflows/build.yml` with `working-directory: SecureAuthenticator/extension`.
   - Add `-RequireNode` to both `Build.ps1` and `Package-Portable.ps1` (forwarding `-RequireNode` from `Package-Portable.ps1` to `Build.ps1`), and invoke `./SecureAuthenticator/scripts/Package-Portable.ps1 -RequireNode` in CI.
5. **Hygiene & Least Privilege (`GF-013`)**:
   - Remove unused `"scripting"` from `SecureAuthenticator/extension/manifest.json`.
   - Remove the 6 template `Class1.cs` files (`Core`, `Crypto`, `Totp`, `Vault`, `Backup`, `License`), `SecureAuthenticator/src/SecureAuthenticator.WinUI/nav.log`, `SecureAuthenticator/src/SecureAuthenticator.WinUI/screenshot.png`, and empty `SecureAuthenticator/browser/`.
6. **Authenticode (`A06`) & `.NET SDK` (`OQ-001`)**:
   - Keep `EnableSigning: false` with explicit `NotSigned` disclosure in Phase 11 release notes unless a trusted signing certificate is supplied.
   - Resolve `OQ-001` (`.NET 10.0.x` SDK install vs. `global.json` `latestMajor` roll-forward) before Phase 8 execution.

## Consequences

- **Positive**: Fixes a silent installer failure (`GF-002`), guarantees real blocking vulnerability checks in CI (`GF-009`), ensures offline doc parity across both Portable ZIP and Windows Installer (`GF-010`), and locks version alignment.
- **Trade-off**: MSBuild `WarningsAsErrors` on `NU1901–NU1904` requires internet/feed access during NuGet restore (already true in CI; offline local restores can use `-p:NuGetAudit=false` if air-gapped).
