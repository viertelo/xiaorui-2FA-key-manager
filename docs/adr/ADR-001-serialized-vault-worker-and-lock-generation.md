# ADR-001: Serialized Background Vault Worker & Non-Blocking Lock Generation

- **Status**: `Accepted / Implemented (v0.2.2)` (Converged after Phase 4 Goldfish Review: `GF-001`, `GF-005`, `GF-011`, `GF-012`)
- **Date**: 2026-12-25
- **Addresses**: `REQ-FIX-001` (`A02`), `TD-001`, `RISK-002`, `GF-001`, `GF-005`, `GF-011`, `GF-012`

## Context

`VaultService` currently executes synchronous `Microsoft.Data.Sqlite` calls inside `lock (_sync)` and returns completed tasks (`Task.FromResult` / `Task.CompletedTask`). Because `Microsoft.Data.Sqlite` runs synchronously even on ADO.NET `*Async` methods and defaults to a 30-second busy timeout, database contention freezes the WinUI 3 `DispatcherQueue` (blocking auto-lock timers and `WTS_SESSION_LOCK` notifications) and blocks `Lock()` itself if `_sync` is held.

## Decision

1. **Key/Generation Isolation & Safe Key Copying (`GF-001`)**:
   - Separate lightweight in-memory key/generation state (`_keyLock` + `Interlocked` `_generation` + `_sessionCts`) from SQLite I/O serialization (`SemaphoreSlim _dbGate = new(1, 1)`).
   - Never expose `_key` outside `_keyLock`. Add `CopyKey(int expectedGeneration)` that verifies `_generation == expectedGeneration && _key != null` under `_keyLock` and returns a cloned `byte[32]`; every worker operation zeroes its local `opKey` copy in `finally`.
   - Replace `SetKey` with atomic `TrySetKey(byte[] newKey, int expectedGeneration)` checked inside `_keyLock`; if stale, `SecureClear(newKey)` and leave `_key = null` (preventing post-lock key resurrection).
2. **Serialized Background SQLite Execution (`GF-005`)**:
   - Keep `IVaultService` method signatures unchanged.
   - Run all SQLite operations off the UI thread via `Task.Run` guarded by `_dbGate`, with `c.DefaultTimeout = 5` (5 seconds) set on every opened `SqliteConnection`. Never hold `_dbGate` across `await _crypto.DeriveKeyAsync(...)`.
   - Wrap `Execute(_connection, "ROLLBACK")` in `WriteTransaction.Dispose()` inside `try { ... } catch (SqliteException) { }` so auto-aborted transactions never mask primary errors.
   - Translate `SQLITE_BUSY` / `SQLITE_LOCKED` `SqliteException` to `InvalidOperationException("数据库正忙，请稍后重试。")`.
   - In `VaultService.Dispose()`, call `Lock()` and do not dispose `_dbGate` while in-flight workers may still call `Release()`.
3. **Non-Blocking `Lock()` & Per-Method Cancellation Contracts (`GF-005`)**:
   - `Lock()` acquires only `_keyLock`: increments `_generation`, zeroes/nulls `_key`, swaps `_sessionCts` (cancelling the old CTS and disposing it safely after cancellation), without ever acquiring `_dbGate`. Note that cancellation is cooperative between gate/KDF/DB phases.
   - Exact per-method behavior on lock cancellation:
     - `UnlockAsync`: preserves existing contract — returns `false` (matching `Tests/Program.cs:299-300`).
     - `SetupVaultAsync`, `ChangeMasterPasswordAsync`, `GetEntriesAsync`, `GetEntryAsync`, `ImportEntriesAsync`, `AddEntryAsync`, `UpdateEntryAsync`, `DeleteEntryAsync`: throw `InvalidOperationException("操作已因锁定取消。")`.
     - `InitializeAsync`, `HasVaultAsync`: generation-independent (not cancelled by lock).
   - `GetEntryAsync(int id)` wraps its fetched list in `try/finally` to clear `Secret = ""` on all non-matching entries (and all entries if `id` is not found).
4. **Background CPU-Bound Parsing & UI Cancellation (`GF-005`, `GF-012`)**:
   - Add a session `CancellationTokenSource` in `MainWindow`, cancelled and rotated on `LockVault()` and `Closed`.
   - In `MainWindow.Run()`, catch `OperationCanceledException` silently and suppress `StatusBar` error display when `!App.Vault.IsUnlocked` or `session != _session`.
   - Add `CancellationToken cancellationToken = default` to `CsvImportService.Parse(...)`, checking per row (existing `catch` zeroes secrets on cancel) and run on `Task.Run`.
   - Run `ZXing.BarcodeReaderGeneric.Decode(...)` on `Task.Run` and zero `pixels` inside the `Task.Run` lambda's **own `finally` block** (never from the caller).
5. **`BrowserBridge` Shutdown & Resilience (`GF-011`)**:
   - In `BrowserBridge.Dispose()`, cancel `_stop` and attach a fault-observing continuation on `_loop` to dispose `_stop` after completion without blocking the UI thread.
   - Catch `UnauthorizedAccessException` in `BrowserBridge.Listen()` with 250ms backoff retry.

## Consequences

- **Positive**: UI thread stays responsive under SQLite contention and large imports; `Lock()` is instantaneous with zero key-zeroing races or post-lock key resurrection; existing `UnlockAsync` regression test remains intact.
- **Trade-off**: Slightly more explicit key-copy and CTS lifecycle code in `VaultService`; requires dedicated concurrency & lock-contention regression tests in `SecureAuthenticator.Tests`.
- **Non-Goal**: Do not enable SQLite WAL mode in this change, preserving single-file `.db` backup and portable copy simplicity.
