# ADR-003: Decoupled Password Change Persistence, `AppPreferences` in Core & Monotonic `ClipboardGuard`

- **Status**: `Accepted / Implemented (v0.2.2)` (Converged after Phase 4 Goldfish Review: `GF-003`, `GF-006`, `GF-007`, `GF-014`)
- **Date**: 2026-12-25
- **Addresses**: `REQ-FIX-003` (`A04`), `REQ-FIX-004` (`A05`), `REQ-FIX-007`, `TD-003`, `TD-004`, `RISK-004`, `RISK-005`, `GF-003`, `GF-006`, `GF-007`, `GF-014`

## Context

1. `AppPreferences` currently lives in `SecureAuthenticator.WinUI/MainWindow.xaml.cs`, preventing `SecureAuthenticator.Tests` (`net10.0`) from unit-testing atomic save failure (`GF-003`).
2. `Settings_Click` lacks a `session == _session` check across async `ChangeMasterPasswordAsync`, mutates `_preferences` before disk persistence succeeds, and lacks `InfoBarSeverity.Warning` for partial-success reporting (`GF-007`).
3. Clipboard expiry uses wall-clock `DateTimeOffset.UtcNow`; `Lock` vs. `Close` retry semantics differ; `GetClipboardSequenceNumber()` can return `0`; and `NativeSecurity` invokes `LockVault()` synchronously inside WndProc (`GF-006`).
4. `EntryRow.Refresh()` re-instantiates `TotpGenerator` and recomputes HMAC every second (`GF-014`).

## Decision

1. **Relocate `AppPreferences` to `SecureAuthenticator.Core` (`GF-003`, `GF-007`)**:
   - Move `AppPreferences` to `SecureAuthenticator.Core/AppPreferences.cs` with `Load(string? pathOverride = null)`, `Save(string? pathOverride = null)`, and `Clone()`.
   - `Save(...)` writes to a unique temp file (`path + "." + Guid.NewGuid().ToString("N") + ".tmp"`) and atomically replaces the target via `File.Move(temp, path, true)`, cleaning up `temp` inside `finally` with a `try { File.Delete(temp); } catch { }` guard.
2. **Decoupled `Settings_Click` with Session Guard (`GF-007`)**:
   - Capture `int session = _session;` before opening the Settings dialog.
   - Execute `ChangeMasterPasswordAsync` first; immediately clear `old`/`next`/`repeat` password boxes upon success and set `passwordChanged = true`.
   - If `session != _session || !App.Vault.IsUnlocked` after the async call, abort UI/preference updates silently.
   - Build a candidate `AppPreferences` copy, call `candidate.Save()`, and swap `_preferences` + `Root.RequestedTheme` only on success.
   - Extend `MainWindow.Show(string message, InfoBarSeverity severity = InfoBarSeverity.Success)` (8s timeout for `Warning`/`Error`, 4s for `Success`). If `candidate.Save()` fails when `passwordChanged == true`, display `InfoBarSeverity.Warning` (*"主密码已更新，但外观与自动锁定设置保存失败。"*) without mutating `_preferences`.
3. **Monotonic `ClipboardGuard` & WndProc Safety (`GF-006`)**:
   - Create `SecureAuthenticator.Core.ClipboardGuard` with explicit `bool _owned`, monotonic `Func<long> getTickMs` (`Environment.TickCount64`), `Func<uint> getSequence`, `Action clearClipboard`, and synchronous `Action<int> sleepMs` (default `Thread.Sleep`).
   - Exact API:
     - `RecordCopy(long ttlMs = 30_000)` — captures `ClipboardSequence`, sets `_owned = true`, `_expiresAtTick = getTickMs() + ttlMs`.
     - `ClearIfExpired()` — if `_owned && getTickMs() >= _expiresAtTick`, checks sequence; clears if matching, resets `_owned = false` on success or sequence mismatch, keeps `_owned = true` on transient clipboard exception for next-tick retry.
     - `ClearOnLock()` — single non-blocking attempt; keeps `_owned = true` on transient exception so 1s `Tick()` retries while app remains open.
     - `ClearOnClose(int maxRetries = 3, int retryDelayMs = 50)` — synchronous bounded retry loop only for `MainWindow.Closed`; stops immediately if `ClipboardSequence` changes mid-retry.
   - In `NativeSecurity` WndProc (`WTS_SESSION_LOCK` / `PBT_APMSUSPEND`), invoke `App.Vault.Lock()` synchronously for immediate key zeroing and dispatch `LockVault()` UI/WinRT cleanup via `DispatcherQueue.TryEnqueue`.
4. **TOTP Time-Step Cache (`GF-014`)**:
   - Use `private static readonly TotpGenerator Generator = new();` and `private long? _cachedStep;` in `EntryRow`.
   - `Refresh(bool force = false)` recomputes `Code` only when `force || _cachedStep != step`, always updates `Countdown` and `Progress` every tick, and `Clear()` resets `_cachedStep = null`, `Progress = 0`, `Model.Secret = ""`, `Code = ""`, `Countdown = ""`.

## Consequences

- **Positive**: `AppPreferences` and `ClipboardGuard` are 100% unit-testable in `SecureAuthenticator.Tests`; WndProc avoids WinRT re-entrancy; lock vs. close clipboard retry semantics are airtight.
- **Trade-off**: Moves one small class (`AppPreferences`) from `WinUI` to `Core`.
