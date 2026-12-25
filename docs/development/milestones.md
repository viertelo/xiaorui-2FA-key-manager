# Milestones & Gate Definitions (EGM Phase 6)

> **Governance Mode**: EGM Mode B — Phase 6 (Development Roadmap & Task Breakdown)  
> **Baseline Commit**: `603f092` (`main`)  
> **Target Release**: `v0.2.2` (Hardening & Defect Remediation Release)  
> **Execution Rule**: Execute `M0` → Full Verification → Hard Stop Gate → Approve → Execute `M1` → Full Verification. Never execute `OPT` tasks without explicit approval.

---

## Pre-`M0` Gate: Toolchain Alignment (`TASK-000`)

- **Goal**: Unblock local `.NET 10` compilation and test execution (`OQ-001` / `RISK-001`).
- **Entry Condition**: User confirms Option A (install `.NET 10.0.x` SDK locally) or Option B (update `global.json` `rollForward` to `latestMajor`).
- **Exit Gate**: `dotnet build SecureAuthenticator/SecureAuthenticator.slnx -c Release` and existing 109+ regression tests pass cleanly on this host.

---

## `M0`: Core Reliability, Concurrency & Data Integrity

- **Goal**: Resolve all confirmed runtime, concurrency, data-integrity, and memory-cleanup defects (`REQ-FIX-001`–`004`, `007`; `GF-001`, `GF-003`–`008`, `GF-011`, `GF-012`, `GF-014`).
- **Tasks**: `TASK-001` → `TASK-002` → `TASK-003` → `TASK-004` → `TASK-005`
- **Exit Gate (Mandatory Stop Before `M1`)**:
  1. `dotnet build SecureAuthenticator/SecureAuthenticator.slnx -c Release` succeeds with 0 errors.
  2. `SecureAuthenticator.Tests` passes all 109+ existing checks **plus** all new `M0` regression & fault-injection checks (`TASK-005`).
  3. `node SecureAuthenticator/tests/Verify-Qr.cjs` passes.
  4. `git diff --stat` confirms zero unintended edits to unrelated manifests or secrets.

---

## `M1`: Supply Chain, Packaging Consistency, Installer Fix & Hygiene

- **Goal**: Resolve installer bug (`GF-002`), version drift (`REQ-FIX-006`), broken offline docs (`GF-010`), CI supply-chain gaps (`REQ-FIX-005` / `GF-009`), and repository hygiene (`REQ-FIX-008`).
- **Tasks**: `TASK-006` → `TASK-007` → `TASK-008` → `TASK-009`
- **Exit Gate**:
  1. `Package-Portable.ps1 -RequireNode` succeeds, produces `SecureAuthenticator-0.2.2-win-x64-portable.zip` + `.sha256`, and passes offline link validation and extension version parity check.
  2. `npm audit --omit=dev --audit-level=high` in `SecureAuthenticator/extension/` passes with 0 high/critical vulnerabilities.
  3. MSBuild `NuGetAudit` passes with 0 `NU1901–NU1904` errors.
  4. `installer.iss` no longer invokes broken `Register-BrowserHost.ps1 -Browser All`.
  5. `git diff --stat` confirms clean diff with zero `.local.*` or user data files touched.

---

## `OPT`: Isolated Unapproved Proposals (Out of Scope for Phase 8)

- **Tasks**: `TASK-OPT-001` through `TASK-OPT-008` (`REQ-PROP-001`–`007` + optional Authenticode signing `A06`).
- **Gate**: Strictly isolated; requires explicit user approval and separate ADR/design sign-off before execution.
