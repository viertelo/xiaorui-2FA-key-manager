# `docs/` Directory Contract

> **Scope**: Architecture, development, packaging, security reviews, and EGM governance documentation.

## Active Guides & References

| File | Purpose |
| :--- | :--- |
| [SITEMAP.md](./SITEMAP.md) | EGM Phase 0 master knowledge map, module graph, and verified feature matrix |
| [requirements/requirements-analysis.md](./requirements/requirements-analysis.md) | EGM Phase 1 confirmed baseline, remediation (`REQ-FIX-*`), and proposed (`REQ-PROP-*`) requirements |
| [requirements/feature-list.md](./requirements/feature-list.md) | EGM Phase 1 feature & milestone preview matrix |
| [requirements/open-questions.md](./requirements/open-questions.md) | EGM Phase 1 open decisions (`OQ-001`–`OQ-007`) |
| [requirements/next-version-requirements.md](./requirements/next-version-requirements.md) | EGM Phase 13 next-version Bug Fixes, Enhancements & RFC proposals |
| [research/technology-research.md](./research/technology-research.md) | EGM Phase 2 stack deep-dive, license audit, and `Unverified` ledger |
| [research/technology-comparison.md](./research/technology-comparison.md) | EGM Phase 2 option comparisons (`TD-001`–`TD-007`, ≥2 options each) |
| [research/technical-risks.md](./research/technical-risks.md) | EGM Phase 2 technical risk register (`RISK-001`–`RISK-010`) |
| [architecture/system-architecture.md](./architecture/system-architecture.md) | EGM Phase 3 formal system, concurrency, security & delivery architecture |
| [architecture/data-and-contracts.md](./architecture/data-and-contracts.md) | EGM Phase 3 SQLite schema, strict DTOs, `CapacityLimits`, IPC & test seams |
| [adr/ADR-001-serialized-vault-worker-and-lock-generation.md](./adr/ADR-001-serialized-vault-worker-and-lock-generation.md) | ADR-001 (`Proposed`): Serialized background Vault worker & non-blocking lock |
| [adr/ADR-002-strict-persistence-dto-for-vault-and-backup.md](./adr/ADR-002-strict-persistence-dto-for-vault-and-backup.md) | ADR-002 (`Proposed`): Strict `[JsonRequired]` persistence/backup DTOs |
| [adr/ADR-003-decoupled-password-change-and-monotonic-clipboard-guard.md](./adr/ADR-003-decoupled-password-change-and-monotonic-clipboard-guard.md) | ADR-003 (`Proposed`): Decoupled password/settings & monotonic `ClipboardGuard` |
| [adr/ADR-004-single-version-source-and-supply-chain-hardening.md](./adr/ADR-004-single-version-source-and-supply-chain-hardening.md) | ADR-004 (`Proposed`): Single version source, offline docs & CI hardening |
| [audits/goldfish-architecture-review.md](./audits/goldfish-architecture-review.md) | EGM Phase 4 independent Goldfish review (`GF-001`–`GF-014`) |
| [audits/review-resolution.md](./audits/review-resolution.md) | EGM Phase 5 review resolution & baseline convergence ledger |
| [audits/code-quality-report.md](./audits/code-quality-report.md) | EGM Phase 10 independent 15-dimension code quality & exact symbol coverage audit |
| [audits/architecture-drift-report.md](./audits/architecture-drift-report.md) | EGM Phase 12 read-only architecture & documentation drift audit |
| [development/milestones.md](./development/milestones.md) | EGM Phase 6 milestone & approval gate definitions (`M0`/`M1`/`OPT`) |
| [development/development-roadmap.md](./development/development-roadmap.md) | EGM Phase 6 dependency DAG & execution sequence |
| [development/task-breakdown.md](./development/task-breakdown.md) | EGM Phase 6 granular `TASK-000`–`TASK-009` + isolated `TASK-OPT-*` |
| [development/next-version-plan.md](./development/next-version-plan.md) | EGM Phase 13 next-version iteration roadmap (`v0.2.3` / `v0.3.0` / `v0.4.0+`) |
| [qa/test-plan.md](./qa/test-plan.md) | EGM Phase 9 non-destructive QA test plan |
| [qa/test-report.md](./qa/test-report.md) | EGM Phase 9 real verification results & failure classifications |
| [qa/known-issues.md](./qa/known-issues.md) | EGM Phase 9 known issues & release disclosures (`KI-001`–`KI-005`) |
| [release/release-checklist.md](./release/release-checklist.md) | EGM Phase 11 13-item release readiness checklist & `GO/NO-GO` decision |
| [release/release-notes.md](./release/release-notes.md) | EGM Phase 11 `v0.2.2` release notes & known disclosures |
| [release/deployment-guide.md](./release/deployment-guide.md) | EGM Phase 11 build, deployment & rollback guide |
| [DEVELOPMENT.md](./DEVELOPMENT.md) | Refactoring notes and local development guide |
| [PORTABLE.md](./PORTABLE.md) | Portable ZIP mode (`portable.mode`) usage and backup rules |
| [BROWSER.md](./BROWSER.md) | Browser extension installation and Native Messaging protocol |
| [IMPORT.md](./IMPORT.md) | CSV/TSV (incl. Bitwarden) and legacy Xiaorui `.sav` import formats |
| [PACKAGING_AND_PROTECTION_TECH.md](./PACKAGING_AND_PROTECTION_TECH.md) | Inno Setup 6 + Themida packaging and protection whitepaper |
| [THEMIDA_PROTECTION_GUIDE.md](./THEMIDA_PROTECTION_GUIDE.md) | Themida configuration guide for `.tmd` setup |

## Historical Reviews & Audits

| File | Baseline / Date |
| :--- | :--- |
| [SECURITY-REVIEW-2026-09-14.md](./SECURITY-REVIEW-2026-09-14.md) | 2026-09-14 security review |
| [审计与修复建议-2026-09-15.md](./审计与修复建议-2026-09-15.md) | 2026-09-15 independent audit (`A01`–`A08`, paired with `audit/2026-09-15/`) |

## Confidentiality Boundary

- Any `*.local.md` file in this directory (e.g., `CONFIDENTIAL_BUILD_SECRETS.local.md`) is **gitignored** (`.gitignore:268`) and holds local-only confidential build notes. Never commit, quote, or copy secret values from `*.local.md` into tracked documentation.
