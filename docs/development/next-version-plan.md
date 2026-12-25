# Next-Version Iteration Plan (EGM Phase 13)

> **Governance Mode**: EGM Mode B — Phase 13 (Next-Version Iteration Planning)  
> **Baseline**: `v0.2.2` (Portable `CONDITIONAL GO`, 149 checks passing)

---

## 1. Proposed Release Cadence

```mermaid
flowchart LR
    V022["v0.2.2 (Current Baseline)\nHardening Release"]
    V023["v0.2.3 (Maintenance & Public Signing)\nNEXT-BUG-001..004 + NEXT-ENH-001..003"]
    V030["v0.3.0 (Feature & UX Release)\nNEXT-ENH-004..006 + Approved RFC-001"]
    V040["v0.4.0+ (Ecosystem RFCs)\nRFC-002 / RFC-003 / RFC-004"]

    V022 --> V023
    V023 --> V030
    V030 --> V040
```

---

## 2. Iteration Breakdown

### Iteration `v0.2.3` — Release Polish, Signing & Full Acceptance (Short-Term)
- **Bug Fixes & Maintenance**: `NEXT-BUG-001` (refresh `SITEMAP.md`, `SecureAuthenticator/README.md`, promote `ADR-001..004` to `Accepted / Implemented`), `NEXT-BUG-002` (`LICENSE` review), `NEXT-BUG-003` (`VaultConfig` / `AppPaths.VaultPath` cleanup), `NEXT-BUG-004` (edge-case unit tests).
- **Enhancements**:
  - `NEXT-ENH-001` (Authenticode signing once certificate is provisioned — upgrades Portable & Installer from `CONDITIONAL GO` / `NotSigned` to signed `GO`).
  - `NEXT-ENH-002` (Chrome / Edge / Firefox manual acceptance matrix + `popup.js` unit tests).
  - `NEXT-ENH-003` (Local `Package-ProtectedInstaller.ps1 -RequireNode` + clean Windows 10/11 VM smoke test for Themida `.tmd`).
- **CI Verification**: Confirm first live GitHub Actions `windows-latest` run passes with pinned SHAs, `NuGetAudit`, `npm audit`, and `-RequireNode` (`DRIFT-009`).

### Iteration `v0.3.0` — UX & Optional Pro Activation (Medium-Term)
- **Enhancements**: `NEXT-ENH-004` (`zh-CN` / `en-US` localization), `NEXT-ENH-005` (camera QR), `NEXT-ENH-006` (`MainWindow` MVVM split), `NEXT-ENH-007` (legacy archive decision).
- **Gated RFC**: `RFC-001` (Pro Tier & Activation System) — enters implementation **only** after Activation System API/pubkey contract is supplied and reviewed via new ADR.

### Iteration `v0.4.0+` — High-Impact Ecosystem RFCs (Long-Term)
- `RFC-002` (Browser OTP autofill — requires dedicated IPC security & threat-model ADR).
- `RFC-003` (Signed MSIX & Extension Store distribution).
- `RFC-004` (Vault v3 per-record encryption / pagination if Pro scale demands it).

---

## 3. Governance Rules for Next Cycle
1. Start any new `RFC-*` at **Phase 1 / Phase 3** (new ADR + Goldfish review before coding).
2. Keep `AGENTS.md` and `PROJECT-STATUS.md` synchronized as living documents.
3. Preserve all `v0.2.2` cryptographic, concurrency, strict-DTO, and zero-leak invariants verified by the 149-check regression suite.
