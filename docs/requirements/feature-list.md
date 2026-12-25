# Feature List & Governance Matrix (EGM Phase 1)

> **Governance Mode**: EGM Mode B — Phase 1  
> **Status**: Draft — Pending User Confirmation

---

## 1. Feature & Remediation Inventory

| Req ID | Feature / Task | Classification | Current State | Target Bucket | Verification Method |
| :--- | :--- | :---: | :---: | :---: | :--- |
| `REQ-BASE-001` | Argon2id + AES-256-GCM SQLite Vault v2 | Confirmed | Implemented | Preserve | Existing `.NET` regression tests (109+) |
| `REQ-BASE-002` | Master password change + Vault key rotation | Confirmed | Implemented | Preserve | Key-rotation regression test |
| `REQ-BASE-003` | Transactional legacy DB migration + `CapacityLimits` | Confirmed | Implemented (`65aff1c`) | Preserve | Migration & boundary regression tests |
| `REQ-BASE-004` | RFC 6238 TOTP (`SHA1/256/512`, `6/8`d, `30/60`s) | Confirmed | Implemented | Preserve | 18 RFC 6238 official vectors |
| `REQ-BASE-005` | Free tier 10-account cap (add/import) | Confirmed | Implemented | Preserve | Boundary 10/11 account tests |
| `REQ-BASE-006` | `.sav` v1 backup/restore + CSV/TSV + Xiaorui `.sav` | Confirmed | Implemented | Preserve | Roundtrip, conflict & error-path tests |
| `REQ-BASE-007` | Lock/suspend/idle auto-lock & 30s clipboard clear | Confirmed | Implemented | Harden (`REQ-FIX-004`) | Monotonic clock & retry unit tests |
| `REQ-BASE-008` | Local QR image + MV3 Extension → Named Pipe bridge | Confirmed | Implemented | Harden (`REQ-FIX-007/008`) | `Verify-Qr.cjs`, `Verify-BrowserHost.ps1` |
| `REQ-BASE-009` | Portable ZIP & Inno Setup 6 + Themida installer | Confirmed | Implemented | Harden (`REQ-FIX-006/010`) | `Verify-Portable.ps1`, SHA-256 & link check |
| `REQ-BASE-010` | Zero telemetry & `.local.*` secret isolation | Confirmed | Implemented | Preserve | Static audit & `git check-ignore` |
| `REQ-FIX-001` | Serialized background Vault queue & non-blocking parsing (`A02`) | Confirmed Fix | **Open** | `M0` (Core Reliability) | Lock-contention & cancellation tests |
| `REQ-FIX-002` | Strict `[JsonRequired]` persistence/backup DTOs (`A03`) | Confirmed Fix | **Open** | `M0` (Core Reliability) | Missing/null/malformed field rejection tests |
| `REQ-FIX-003` | Decoupled password change vs. preferences save (`A04`) | Confirmed Fix | **Open** | `M0` (Core Reliability) | Fault-injection (`settings.json` write failure) test |
| `REQ-FIX-004` | Monotonic clipboard timer + bounded close retry (`A05`) | Confirmed Fix | **Open** | `M0` (Core Reliability) | Simulated clock jump & contention unit tests |
| `REQ-FIX-005` | CI SHA pinning, minimal permissions, mandatory QR & vuln audit (`A07`) | Confirmed Fix | **Open** | `M1` (Supply Chain & Release) | CI workflow lint & audit command execution |
| `REQ-FIX-006` | Single version source & Portable ZIP offline doc completeness (`A08`) | Confirmed Fix | **Open** | `M1` (Supply Chain & Release) | Automated ZIP link & version parity check |
| `REQ-FIX-007` | TOTP time-step cache, sensitive-buffer cleanup & clean IPC shutdown | Confirmed Fix | **Open** | `M0` (Core Reliability) | Unit tests & disposal verification |
| `REQ-FIX-008` | Manifest permission trim (`scripting`) & dead template/log cleanup | Confirmed Fix | **Open** | `M1` (Supply Chain & Release) | Manifest check & clean `git status` |
| `REQ-FIX-009` | `.NET SDK` toolchain alignment (`global.json` vs host `11.0.101`) | Confirmed Env | **Blocked (Host)** | Pre-`M0` | `dotnet build` + `SecureAuthenticator.Tests` pass |
| `REQ-FIX-010` | Authenticode signing integration or formal release waiver (`A06`) | Confirmed Release | **Open (Decision)** | `M1` / `OPT` | `Get-AuthenticodeSignature` or documented waiver |
| `REQ-PROP-001` | Pro tier & Activation System integration | Proposed | Unimplemented | `OPT` (Unapproved) | TBD after server contract |
| `REQ-PROP-002` | Camera QR scanning | Proposed | Unimplemented | `OPT` (Unapproved) | TBD |
| `REQ-PROP-003` | Browser OTP retrieval / autofill | Proposed | Unimplemented | `OPT` (Unapproved) | TBD |
| `REQ-PROP-004` | Signed MSIX & Extension Store distribution | Proposed | Unimplemented | `OPT` (Unapproved) | TBD |
| `REQ-PROP-005` | Multi-language UI (`zh-CN` / `en-US`) restoration | Proposed | Excluded | `OPT` (Unapproved) | TBD |
| `REQ-PROP-006` | Full `MainWindow` MVVM decomposition | Proposed | Deferred | `OPT` (Unapproved) | TBD |
| `REQ-PROP-007` | Remove archived prototype folders & `WinUINotes/` | Proposed | Retained | `OPT` (Unapproved) | TBD |

---

## 2. Milestone Summary (Preview for Phase 6)

- **`M0` — Core Reliability, Concurrency & Data Integrity**: `REQ-FIX-001` (`A02`), `REQ-FIX-002` (`A03`), `REQ-FIX-003` (`A04`), `REQ-FIX-004` (`A05`), `REQ-FIX-007` (caching/cleanup/IPC shutdown).
- **`M1` — Supply Chain, Packaging Consistency & Repo Hygiene**: `REQ-FIX-005` (`A07`), `REQ-FIX-006` (`A08`), `REQ-FIX-008` (manifest/hygiene), `REQ-FIX-010` (`A06` or formal waiver).
- **`OPT` — Unapproved / Next-Version Proposals**: `REQ-PROP-001` through `REQ-PROP-007` (isolated from mandatory execution unless explicitly approved).
