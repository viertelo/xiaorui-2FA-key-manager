# System Architecture (EGM Phase 3)

> **Governance Mode**: EGM Mode B — Phase 3 (Formal Technical Architecture)  
> **Baseline Commit**: `603f092` (`main`)  
> **Status**: Converged (Phase 5) — Ready for Phase 6 Roadmap & Phase 8 Execution  
> **Target Scope**: Hardening & defect remediation (`REQ-FIX-001`–`010` + `GF-001`–`014`) preserving all `REQ-BASE-001`–`010`.

---

## 1. High-Level Architecture & Trust Boundaries

`Secure Authenticator` is a **local-first, offline-only Windows x64 desktop application** with a two-process local bridge for browser QR import.

```mermaid
flowchart LR
    subgraph Browser["Browser Sandbox (Chrome / Edge / Firefox)"]
        Ext["MV3 Extension (popup.js + jsQR 1.4.0)"]
    end

    subgraph UserSession["Windows Current-User Session"]
        Host["SecureAuthenticator.BrowserHost.exe (Native Messaging stdio)"]
        subgraph Desktop["SecureAuthenticator.WinUI.exe (x64, Unpackaged Self-Contained)"]
            UI["WinUI 3 UI Thread (DispatcherQueue, MainWindow)"]
            Bridge["BrowserBridge (Named Pipe Server, CurrentUserOnly)"]
            Sec["NativeSecurity + ClipboardGuard (Monotonic TickCount64)"]
            Worker["VaultService Serialized Worker Lane (Background)"]
            Crypto["CryptoService (Argon2id + AES-256-GCM)"]
            Totp["TotpGenerator + OtpAuthParser + Base32"]
            Backup["BackupService + CsvImportService + ImportFile"]
        end
        DB[("vault.db (SQLite SecureVault v2)")]
        Pref[("settings.json (AppPreferences)")]
    end

    Ext -->|"4B LE JSON ≤64 KiB (add_otp/ping/get_status)"| Host
    Host -->|"Named Pipe CurrentUserOnly"| Bridge
    Bridge -->|"DispatcherQueue confirm dialog"| UI
    UI --> Worker
    UI --> Sec
    UI --> Backup
    Worker --> Crypto
    Worker --> Totp
    Worker -->|"BEGIN IMMEDIATE, 5s BusyTimeout"| DB
    UI -->|"Atomic .tmp replace"| Pref
```

---

## 2. Concurrency & Locking Architecture (`ADR-001`)

To eliminate UI-thread stalls (`REQ-FIX-001` / `A02`) while guaranteeing immediate lock responsiveness:

1. **Serialized Background Worker Lane**:
   - All SQLite operations (`InitializeAsync`, `HasVaultAsync`, `SetupVaultAsync`, `UnlockAsync`, `GetEntriesAsync`, `GetEntryAsync`, `ImportEntriesAsync`, `AddEntryAsync`, `UpdateEntryAsync`, `DeleteEntryAsync`, `ChangeMasterPasswordAsync`) execute off the UI thread on a single serialized async gate (`SemaphoreSlim(1, 1)` + `Task.Run`), creating and disposing `SqliteConnection` inside the worker with `DefaultTimeout = 5`s. Never hold `_dbGate` across `DeriveKeyAsync`.
   - No synchronous SQLite I/O runs on `DispatcherQueue`.
2. **Non-Blocking Immediate `Lock()` & Safe Key Copying**:
   - `Lock()` acquires only `_keyLock` (never `_dbGate`): atomically increments `_generation`, zeroes/nulls `_key`, and rotates `_sessionCts`.
   - Workers never read `_key` directly outside `_keyLock`; they call `CopyKey(expectedGeneration)` to obtain a worker-owned 32-byte clone zeroed in `finally`, and commit key updates atomically via `TrySetKey(newKey, expectedGeneration)` inside `_keyLock`.
   - On lock cancellation: `UnlockAsync` preserves `return false`; mutating/read ops throw `InvalidOperationException("操作已因锁定取消。")`; `InitializeAsync`/`HasVaultAsync` are unaffected.
3. **Background CPU-Bound Parsing**:
   - `CsvImportService.Parse(..., cancellationToken)` and `ZXing.BarcodeReaderGeneric.Decode(...)` run on `Task.Run` (with `pixels` zeroed inside the `Task.Run` lambda's own `finally` block). `MainWindow.Run()` suppresses `OperationCanceledException` / post-lock error banners.

---

## 3. Desktop Security & Lifecycle Architecture (`ADR-003`)

1. **Session & Idle Auto-Lock**:
   - `NativeSecurity` subclasses the WinUI HWND (`WTS_SESSION_LOCK`, `PBT_APMSUSPEND`) and reads `GetLastInputInfo` for idle timeout. On WndProc lock/suspend, `App.Vault.Lock()` runs synchronously for immediate key zeroing while `LockVault()` UI/WinRT cleanup dispatches via `DispatcherQueue.TryEnqueue`.
   - `LockVault()` increments `_session`, rotates `_sessionCts`, hides any open `ContentDialog`, calls `App.Vault.Lock()`, clears `EntryRow` secrets/codes/progress, clears password inputs, and invokes `ClipboardGuard.ClearOnLock()`.
2. **Monotonic Clipboard Protection (`ClipboardGuard`)**:
   - Uses `Environment.TickCount64` (monotonic) and explicit `bool _owned` flag + Windows `ClipboardSequence`.
   - `ClearOnLock()` performs a single non-blocking clear (retaining `_owned = true` on contention so 1s `Tick()` retries); `ClearOnClose(3, 50)` runs synchronous bounded retry only in `MainWindow.Closed`.
3. **Decoupled Settings & Master Password Change**:
   - `AppPreferences` lives in `SecureAuthenticator.Core`. `Settings_Click` captures `int session = _session`, runs `ChangeMasterPasswordAsync` first, clears password boxes immediately on success, writes a candidate `AppPreferences` copy atomically, and swaps `_preferences` only on success (showing `InfoBarSeverity.Warning` if `settings.json` fails after password change).
4. **TOTP Caching & Sensitive Data Cleanup (`REQ-FIX-007`)**:
   - `EntryRow` uses a static `TotpGenerator` and `long? _cachedStep`, updating `Countdown`/`Progress` every tick and resetting `_cachedStep = null` + `Progress = 0` in `Clear()`.
   - `VaultService.GetEntryAsync` zeros `Secret` on all non-matching entries (including not-found path).
   - `BrowserBridge.Dispose()` cancels `_stop` and disposes `_stop` in a fault-observing continuation without blocking the UI thread; `Listen()` catches `UnauthorizedAccessException` with backoff.

---

## 4. Packaging, Delivery & CI Architecture (`ADR-004`)

- **Version Single Source of Truth**: `<Version>0.2.2</Version>` in `SecureAuthenticator/Directory.Build.props`, read dynamically by `Package-Portable.ps1` and `Package-ProtectedInstaller.ps1`, passed via `/DMyAppVersion` to `installer.iss`, and verified against `extension/manifest.json` / `package.json` / `package-lock.json`.
- **Portable ZIP & Windows Installer Docs**: Both `Package-Portable.ps1` and `Package-ProtectedInstaller.ps1` bundle `SECURITY.md`, `docs/IMPORT.md`, and `docs/SECURITY-REVIEW-2026-09-14.md` (plus `docs/PORTABLE.md` as `使用说明.md` in Portable ZIP) with automated offline relative-link validation. Broken `registerbrowser` task removed from `installer.iss` (`GF-002`).
- **CI Pipeline (`.github/workflows/build.yml`)**: Commit-SHA pinned Actions, `permissions: { contents: read }`, `timeout-minutes: 20`, `concurrency`, `Package-Portable.ps1 -RequireNode`, blocking MSBuild `NuGetAudit` (`WarningsAsErrors` on `NU1901–NU1904`), and `npm audit --omit=dev --audit-level=high` in `SecureAuthenticator/extension`.

---

## 5. Explicitly N/A Infrastructure Sections

Per EGM Mode B rules, the following infrastructure concerns are **honestly marked `N/A`** for this local-first Windows desktop product:

| Section | Status | Rationale |
| :--- | :---: | :--- |
| Docker / Containers / Kubernetes | **N/A** | Native WinUI 3 / Windows App SDK 1.8 desktop application targeting Windows 10/11 x64. |
| Cloud Backend / Microservices / API Gateway | **N/A** | Offline-only local vault; zero telemetry and zero outbound network calls (`REQ-BASE-010`). |
| Distributed Caching / Message Brokers | **N/A** | Single-user local process with in-process SQLite and local `CurrentUserOnly` Named Pipe. |
| Horizontal DB Sharding / Replication | **N/A** | Single-row encrypted local SQLite file (`vault.db`), max `10,000` entries (`CapacityLimits`). |
