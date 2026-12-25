# AGENTS.md — Engineering & Agent Governance Standard (`SecureAuthenticator`)

> **Governance Mode**: EGM Mode B — Phase 7 Deliverable  
> **Scope**: All AI coding agents, review subagents, and human contributors working in this repository.

---

## 1. Project Mission & Product Boundaries
`SecureAuthenticator` is an open-source, local-first, offline-only Windows 10/11 x64 2FA/TOTP authenticator (`.NET 10`, `C# 14`, `WinUI 3` / `Windows App SDK 1.8`) with a companion MV3 browser extension and Native Messaging host. Zero telemetry, zero cloud sync, and zero outbound network calls in production code.

## 2. Repository Map & Source of Truth
Consult [docs/SITEMAP.md](docs/SITEMAP.md) and [PROJECT-STATUS.md](PROJECT-STATUS.md) before making changes. Active production code resides exclusively in `SecureAuthenticator/src/`, `SecureAuthenticator/extension/`, `SecureAuthenticator/scripts/`, and `SecureAuthenticator/tests/`. `WinUINotes/` and excluded prototype folders (`Views/`, `ViewModels/`, `Helpers/`, `MainPage.xaml*`) are archived references only.

## 3. Agent Roles & Responsibilities
- **Primary Coding Agent**: Owns scoped milestone execution (`M0`, `M1`), unit/regression test authoring, build/verification commands, and structured handoff reports. Executes ONLY user-approved `TASK-ID`s.
- **Helper / Research Subagents (`research`)**: Read-only codebase/docs exploration when multi-file investigation would clutter primary context.
- **Independent Goldfish Review Subagents (`egm-design`, `egm-codebase-details`, `egm-implementation-readiness`)**: Fresh-context, strictly read-only reviewers for Phase 4 (architecture) and Phase 10 (code quality) audits. Must never edit files.

## 4. EGM Lifecycle & Approval Gates
Follow the 13-phase EGM lifecycle tracked in `PROJECT-STATUS.md`. Never skip milestone stop gates (`M0` → verify → user approval → `M1`). Never execute `TASK-OPT-*` proposals without explicit user sign-off.

## 5. Hard Red Lines (Non-Negotiable)
1. **Zero Fabricated Results**: Report every command strictly as `Passed`, `Failed`, `Blocked`, or `Not Run` with real output; never invent coverage percentages.
2. **Protect Real User Data**: Never point tests, probes, or migrations at `%LOCALAPPDATA%\SecureAuthenticator\vault.db` or real user `.sav` backups; always use `Path.GetTempPath()` isolated synthetic fixtures.
3. **Zero Secret Leaks**: Never read, print, log, or commit `build.secrets.local.json`, `docs/CONFIDENTIAL_BUILD_SECRETS.local.md`, `.pfx`, `.tmd`, `.db`, `.sav`, or real TOTP secrets/passwords.
4. **Approval Gates**: Never run major dependency upgrades (`isSemVerMajor: true`), schema-breaking changes, `git commit`, `git push`, or release tags without explicit user approval.
5. **Honest Status**: Never mark planned code fixes as `Resolved`; use `Accepted` until code is implemented and verified.

## 6. Architecture & Layering Rules
- `SecureAuthenticator.Core` has zero external package or WinUI dependencies; shared testable components (`AppPreferences`, `ClipboardGuard`, `CapacityLimits`, `StrictJson`, `EntryRecordDto`, `BackupEntryDto`) live here.
- `VaultService` owns SQLite access via a serialized background worker (`_dbGate`, `DefaultTimeout = 5`s); never run synchronous SQLite I/O on WinUI `DispatcherQueue`.
- `BrowserHost` bridges stdio Native Messaging to the `CurrentUserOnly` Named Pipe and must never access `vault.db` directly.

## 7. Cryptographic & Security Invariants
- Preserve Vault v2 KDF parameters (`Argon2id`, `64 MiB`, 3 passes, 4 lanes, 32-byte random Vault key, AES-256-GCM with fresh 12-byte CSPRNG nonce).
- Never expose `_key` outside `_keyLock`; worker operations must clone via `CopyKey()` and zero in `finally`. Commit key updates atomically via `TrySetKey()`.
- `Lock()` must be strictly non-blocking (never acquire `_dbGate`).
- Zero sensitive byte arrays (`CryptographicOperations.ZeroMemory`) and clear `dto.Secret = ""` / `entry.Secret = ""` across all success and failure paths.
- Never log raw passwords, TOTP secrets, `otpauth://` URIs, OTP codes, or raw framework exceptions containing sensitive data.

## 8. Persistence, Schema & Capacity Contracts
- Use strict `[JsonRequired]` + `[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]` DTOs (`EntryRecordDto`, `BackupEntryDto`) with explicit non-null guards for Vault v2 and `.sav` v1.
- Enforce unified `CapacityLimits` (`10,000` entries, `48 Mi` JSON, `64 Mi` envelope, `65 MiB` file); pass `MaximumFileBytes` to `StrictJson.Parse` for outer `.sav` envelopes.
- Keep default TOTP parameter filling (`SHA1`/`6`/`30`) isolated to legacy DB migration and CSV/TSV import.

## 9. Desktop UI, Threading & Clipboard Rules
- All SQLite, CSV parsing, and ZXing QR decoding must run off `DispatcherQueue` with cooperative cancellation; zero QR `pixels` inside the `Task.Run` lambda's own `finally`.
- `NativeSecurity` WndProc (`WTS_SESSION_LOCK` / `PBT_APMSUSPEND`) calls `App.Vault.Lock()` synchronously and dispatches UI/WinRT cleanup via `DispatcherQueue.TryEnqueue`.
- Use monotonic `Environment.TickCount64` (`ClipboardGuard`) for 30s clipboard TTL; use `ClearOnLock()` on lock (retains ownership on contention for `Tick()` retry) and synchronous `ClearOnClose(3, 50)` on window close.
- Capture `int session = _session` across every async UI flow; suppress `OperationCanceledException` and error `InfoBar` popups when locked.

## 10. Browser Extension & IPC Security Rules
- Extension permissions are strictly minimal (`["nativeMessaging", "activeTab"]`); never add unused permissions (`scripting`, `<all_urls>`, `tabs`).
- Active-tab screenshots remain in popup memory and are zeroed immediately after local `jsQR` decode.
- IPC allows only `ping`, `get_status`, `add_otp` (≤ 64 KiB frame cap) with mandatory interactive desktop confirmation. Never expose OTP read, export, or autofill over IPC without a formal ADR & threat-model redesign.

## 11. Coding Style & C# 14 Conventions
- Follow `Directory.Build.props` (`Nullable=enable`, `ImplicitUsings=enable`, `LangVersion=14.0`, `Deterministic=true`).
- Keep changes minimal and tightly scoped to approved `TASK-ID`s; avoid speculative abstractions or unrelated refactoring.
- Wrap `WriteTransaction.Dispose()` `ROLLBACK` and temp-file `File.Delete` cleanups in guarded `try/catch` so cleanup never masks primary errors.

## 12. Version Management & Packaging Rules
- Single version source of truth: `<Version>` in `SecureAuthenticator/Directory.Build.props`.
- `Package-Portable.ps1` and `Package-ProtectedInstaller.ps1` read `<Version>` dynamically, verify parity with `extension/manifest.json` / `package.json` / `package-lock.json`, bundle all docs referenced by `SECURITY.md`, and run automated offline markdown link validation.
- Keep `EnableSigning: false` unless a trusted Authenticode certificate is provisioned via `build.secrets.local.json`; disclose `NotSigned` honestly.

## 13. Dependency & Supply-Chain Governance
- MSBuild `NuGetAudit` (`NuGetAuditMode=all`, `WarningsAsErrors` on `NU1901–NU1904`) enforces zero known NuGet vulnerabilities.
- Run `npm audit --omit=dev --audit-level=high` inside `SecureAuthenticator/extension/`.
- Pin all GitHub Actions in `.github/workflows/build.yml` to full commit SHAs with `permissions: { contents: read }`, `timeout-minutes`, and `concurrency`.

## 14. Testing & Verification Protocol
- Always set `CI=true` when invoking test runners.
- Primary verification commands:
  1. `pwsh -File ./SecureAuthenticator/scripts/Build.ps1 -RequireNode`
  2. `pwsh -File ./SecureAuthenticator/scripts/Package-Portable.ps1 -RequireNode` (for `M1`/release)
  3. `npm audit --omit=dev --audit-level=high` (in `SecureAuthenticator/extension`)
- Every `Critical`/`High` fix must add targeted regression and failure-path tests in `SecureAuthenticator/tests/SecureAuthenticator.Tests/Program.cs`.

## 15. Failure Classification Standard
Classify every verification failure strictly into one of:
- **Code Defect** (regression or bug in production code)
- **Environment Issue** (e.g., missing `.NET 10.0.x` SDK, missing Inno Setup/Node)
- **Test Case Issue** (flaky or outdated assertion)

## 16. Diff Hygiene & Manifest Protection
Before every handoff, run `git diff --stat` and `git status -sb` to confirm zero unintended changes to `.csproj`, `manifest.json`, `package-lock.json`, `global.json`, or untracked local secret/artifact files.

## 17. Documentation & ADR Maintenance
- Any architectural change requires updating or adding an ADR under `docs/adr/ADR-*.md` before coding.
- Keep `PROJECT-STATUS.md` and `docs/SITEMAP.md` synchronized with actual implementation state; mark unverified claims explicitly as `Unverified`.

## 18. Incident & Blocker Escalation
If a toolchain blocker (e.g., `OQ-001`), missing credential/certificate (`OQ-004`), or unexpected security issue blocks execution, stop immediately, document exact error output, and ask the user for a decision rather than bypassing checks or guessing.

## 19. Prohibited Actions
- Do not bypass `NuGetAudit`, `StrictJson`, `CapacityLimits`, or Free-tier caps in production code.
- Do not run `git commit`, `git push`, `git reset --hard`, or tag releases without explicit approval.
- Do not modify archived `WinUINotes/` or excluded prototype files unless explicitly instructed.

## 20. Standard Milestone Handoff Template
Every Phase 8 / Stage 4 execution handoff must include:
```markdown
### Handoff Summary — Milestone <M0|M1>
- **Completed TASK-IDs**: `TASK-xxx`, ...
- **Modified Files**: (`git diff --stat` summary)
- **Verification Table**:
  | Command | Status (`Passed`/`Failed`/`Blocked`/`Not Run`) | Notes |
- **Unresolved Items / Risks**: (list or "None")
- **Next Gate**: Waiting for user approval before proceeding to <Next Milestone / Phase>.
```
