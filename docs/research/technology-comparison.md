# Technology & Design Comparison (EGM Phase 2)

> **Governance Mode**: EGM Mode B — Phase 2  
> **Rule**: Every key technical decision evaluates **≥ 2 options** with concrete trade-offs before Phase 3 architecture lock-in.

---

## TD-001: Eliminating UI-Thread Blocking in `VaultService` & Parsers (`REQ-FIX-001` / `A02`)

| Criterion | Option A: Serialized Background Worker (`SemaphoreSlim(1,1)` + `Task.Run` / `Channel`) + Finite Busy Timeout *(Recommended)* | Option B: Ad-hoc `Task.Run` Wrapping Existing `lock (_sync)` | Option C: SQLite WAL Mode + Concurrent Connections |
| :--- | :--- | :--- | :--- |
| **UI Responsiveness** | High — SQLite, CSV, and ZXing never execute on `DispatcherQueue`. | Medium — still blocks thread-pool threads on `Monitor.Enter` during 30s lock contention. | Medium — still synchronous on caller thread unless combined with offloading. |
| **Lock / Cancellation Semantics** | Clean — `Lock()` increments `_generation` and cancels queued work immediately without waiting for active SQLite timeout; pre-commit check aborts stale writes. | Weak — `lock (_sync)` cannot be cancelled while waiting; `Lock()` itself stalls behind a blocked write! | Complex — WAL adds `-wal`/`-shm` sidecar files complicating `.db` backup & portable copy semantics. |
| **Complexity & Risk** | Low–Medium — localized to `VaultService` + `MainWindow` call sites. | Low, but leaves `Lock()` stall bug unfixed. | High — changes storage semantics and backup instructions. |

**Recommendation**: **Option A**. Keep single-file rollback journal semantics, add finite `DefaultTimeout = 5` (5s), serialize DB ops via async queue/gate with independent atomic `_generation` check, and run CSV/ZXing on background tasks with `CancellationToken`.

---

## TD-002: Strict Schema Validation for Vault v2 & `.sav` v1 (`REQ-FIX-002` / `A03`)

| Criterion | Option A: Dedicated `[JsonRequired]` Persistence DTO (`EntryRecordDto`) *(Recommended)* | Option B: Custom `JsonConverter<AuthenticatorEntry>` | Option C: Put `[JsonRequired]` Directly on `AuthenticatorEntry` |
| :--- | :--- | :--- | :--- |
| **Strictness** | Exact — missing `Algorithm`/`Digits`/`Period`/`Issuer`/`AccountName`/`Secret` always throws `JsonException`. | Exact, but verbose manual reader/writer maintenance. | Breaks UI creation / CSV / legacy flows that construct partial `AuthenticatorEntry` objects. |
| **Legacy & CSV Compatibility** | Clean separation — `Migrate()` and `CsvImportService` explicitly apply defaults when constructing domain models, never via persistence DTO. | Requires context flags to distinguish strict vs. legacy parsing. | Pollutes domain model with serialization concerns. |
| **Testability** | High — easy to unit-test missing/null/wrong-type fields directly. | Medium. | Low (side effects on callers). |

**Recommendation**: **Option A**. Define an internal sealed `EntryRecordDto` (or shared `Core` persistence DTO) with `[JsonRequired]` on all required fields and explicit `ToModel()` / `FromModel()` conversion.

---

## TD-003: Decoupling Master Password Change & Preference Persistence (`REQ-FIX-003` / `A04`)

| Criterion | Option A: Candidate Copy + Explicit Partial-Success Reporting (or Separate Action) *(Recommended)* | Option B: Attempt to Roll Back Master Password on `settings.json` Failure |
| :--- | :--- | :--- |
| **Data & Security Safety** | High — committed Vault key rotation is never rolled back; password boxes cleared immediately after DB commit; `_preferences` swapped only after atomic `settings.json` write succeeds. | Dangerous — rollback can itself fail, leaving user unsure which password is valid. |
| **User Clarity** | High — displays explicit message: *"主密码已更新，但外观/自动锁定设置保存失败"* when only `settings.json` fails. | Misleading — reports generic failure while vault state may be ambiguous. |
| **Implementation Scope** | Small, clean, directly unit-testable via `AppPreferences.Save(path)` fault injection. | Complex and fragile. |

**Recommendation**: **Option A**.

---

## TD-004: Monotonic Clipboard Expiry & Close Retry (`REQ-FIX-004` / `A05`)

| Criterion | Option A: `Environment.TickCount64` + `IClock`/`IClipboardAdapter` + Bounded Close Retry *(Recommended)* | Option B: `Stopwatch.GetTimestamp()` Without Interfaces or Close Retry |
| :--- | :--- | :--- |
| **Clock Jump Immunity** | Immune to UTC/NTP clock rollbacks (matches existing `_statusExpiresAt`). | Immune, but `TickCount64` is simpler and already used in `MainWindow.xaml.cs`. |
| **Close Contention Handling** | Retries up to 3× with 50ms delay on `Closed` while re-verifying `ClipboardSequence`; stops cleanly if still held. | Silent single-shot drop on contention. |
| **Testability** | High — fake clock & fake clipboard allow deterministic unit tests in `SecureAuthenticator.Tests`. | Low — untestable without modifying host OS clock/clipboard. |

**Recommendation**: **Option A**. Extract a small `ClipboardGuard` helper in `Core` (or testable helper) backed by `Func<long>` monotonic clock + clipboard delegate.

---

## TD-005: `.NET SDK` Toolchain Alignment (`REQ-FIX-009` / `OQ-001`)

| Criterion | Option A: Install `.NET 10.0.x` SDK Locally, Keep `global.json` Pinned *(Recommended for CI Parity)* | Option B: Update `global.json` `rollForward` to `latestMajor` |
| :--- | :--- | :--- |
| **CI / Host Parity** | Exact match with `.github/workflows/build.yml` (`10.0.x`) and `net10.0` TFM. | Host builds with SDK 11 while CI builds with SDK 10 (minor MSBuild/WinUI tooling drift possible — `Unverified` until tested). |
| **Immediate Friction** | Requires installing `.NET 10.0.300+` SDK on this Windows machine. | Zero install; immediately unblocks local `dotnet build` & `SecureAuthenticator.Tests`. |

**Recommendation**: Prefer **Option A** for strict reproducibility; if user prefers zero SDK reinstall, **Option B** is viable provided `dotnet build`, `SecureAuthenticator.Tests`, and WinUI publish are explicitly verified under SDK 11.

---

## TD-006: Single Version Source & Portable Package Documentation (`REQ-FIX-006` / `A08`)

| Criterion | Option A: Read `<Version>` from `Directory.Build.props` + Explicit Doc Manifest & Link Check *(Recommended)* | Option B: Keep Hardcoded Default `0.2.1` in Scripts |
| :--- | :--- | :--- |
| **Version Consistency** | Single source of truth across assemblies, Portable ZIP, Inno Setup installer, and (per `OQ-003`) extension manifest. | High drift risk (already drifted `0.2.0` vs `0.2.1`). |
| **Offline Doc Integrity** | Copies `SECURITY.md`, `PORTABLE.md`, `IMPORT.md`, `SECURITY-REVIEW-2026-09-14.md` (preserving relative links) and validates zero broken relative links in packaging script. | Broken links inside shipped `SECURITY.md`. |

**Recommendation**: **Option A**.

---

## TD-007: CI Supply-Chain Hardening (`REQ-FIX-005` / `A07`)

| Criterion | Option A: SHA-Pinned Actions + Minimal `permissions` + Mandatory Node/QR + Vuln Audit + Lockfiles *(Recommended)* | Option B: Keep `@v4` Mutable Tags & Optional Node |
| :--- | :--- | :--- |
| **Supply-Chain Defense** | Blocks tag-hijack attacks, enforces `contents: read`, fails CI if QR test is skipped or vulnerable packages appear. | Vulnerable to mutable tag drift and silent QR test skip. |
| **Maintenance Cost** | Low — periodic SHA & lockfile refresh during planned dependency updates. | Lowest, but fails `A07` audit gate. |

**Recommendation**: **Option A**. Note: Introducing `packages.lock.json` requires verifying `dotnet restore --locked-mode` works cleanly for `net10.0` + `win-x64` WinUI restore graphs (`Unverified` until SDK is active).
