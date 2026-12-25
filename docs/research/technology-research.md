# Technology Research & License Audit (EGM Phase 2)

> **Governance Mode**: EGM Mode B — Phase 2 (Technology Research & Risks)  
> **Baseline Commit**: `603f092` (`main`)  
> **Status**: Draft — Pending User Confirmation  
> **Source Code Modified**: None (Read-Only)

---

## 1. Current Technology Stack Baseline

| Layer | Technology / Package | Pinned Version | Evidence |
| :--- | :--- | :--- | :--- |
| Language & Runtime | C# 14 / `.NET 10` (`net10.0`, `net10.0-windows10.0.26100.0`) | SDK `10.0.300` (`global.json`, `rollForward: latestFeature`) | `Directory.Build.props`, `global.json` |
| Desktop UI | WinUI 3 / `Microsoft.WindowsAppSDK` + `Microsoft.Windows.SDK.BuildTools` | `1.8.260804001` / `10.0.28000.2526` | `SecureAuthenticator.WinUI.csproj` |
| MVVM Helpers | `CommunityToolkit.Mvvm` | `8.4.2` | `SecureAuthenticator.WinUI.csproj` |
| KDF & Crypto | `Konscious.Security.Cryptography.Argon2` + BCL `AesGcm` / `HMAC*` | `1.3.1` + `.NET 10` BCL | `SecureAuthenticator.Crypto.csproj` |
| Storage | `Microsoft.Data.Sqlite` + `SQLitePCLRaw.bundle_e_sqlite3` | `10.0.9` / `2.1.13` | `SecureAuthenticator.Vault.csproj` |
| Desktop QR Decode | `ZXing.Net` | `0.16.11` | `SecureAuthenticator.WinUI.csproj`, `Tests.csproj` |
| Browser Extension | Manifest V3 (Vanilla JS) + bundled `jsqr` | `1.4.0` (`vendor/jsQR.js`) | `extension/manifest.json`, `extension/package.json` |
| Packaging & Protection | PowerShell 7 (`pwsh`), Inno Setup 6 (`iscc`), optional Themida, fallback 7-Zip SFX | Inno Setup 6.x; Node.js `v24.22.1` (host) | `scripts/Package-*.ps1`, `scripts/installer.iss` |
| CI | GitHub Actions (`windows-latest`, `actions/checkout@v4`, `setup-dotnet@v4`, `upload-artifact@v4`) | Tag `@v4` (not SHA-pinned) | `.github/workflows/build.yml` |

---

## 2. Deep-Dive Technical Findings by Remediation Area

### 2.1 SQLite Async Semantics & UI-Thread Contention (`REQ-FIX-001` / `A02`)
- `Microsoft.Data.Sqlite` documents that its async ADO.NET methods (`OpenAsync`, `ExecuteNonQueryAsync`, `ExecuteReaderAsync`) execute **synchronously** on the calling thread because SQLite is an in-process embedded C library.
- Simply replacing `ExecuteNonQuery` with `ExecuteNonQueryAsync` will **not** unblock the WinUI 3 `DispatcherQueue`.
- Furthermore, `SqliteConnection.DefaultTimeout` defaults to **30 seconds**; under file lock contention, a synchronous call on the UI thread freezes `DispatcherTimer` (auto-lock & clipboard clearing) and window messages (`WTS_SESSION_LOCK`).
- Therefore, `VaultService` needs an explicit **serialized background execution lane** (single-writer/single-consumer queue or bounded async semaphore + offloaded execution) combined with a **finite busy timeout** (e.g. `DefaultTimeout = 5`s) and **generation/cancellation validation** before every commit.
- Heavy CPU-bound parsing (`CsvImportService.Parse`, `ZXing.BarcodeReaderGeneric.Decode`) must similarly run off the UI thread with `CancellationToken` support and guaranteed `finally` buffer zeroing.

### 2.2 Strict Deserialization vs. Runtime Model Defaults (`REQ-FIX-002` / `A03`)
- `AuthenticatorEntry` initializes `Algorithm = "SHA1"`, `Digits = 6`, `Period = 30` so UI forms and legacy migrations have convenient defaults.
- When `System.Text.Json` deserializes JSON directly into `AuthenticatorEntry`, missing properties silently retain those property initializers instead of throwing `JsonException`, even when `StrictJson.Parse` rejects duplicate keys.
- Using `[JsonRequired]` on a dedicated persistence/backup DTO (`VaultEntryRecord`) forces `System.Text.Json` to reject missing `Algorithm`, `Digits`, `Period`, `Issuer`, `AccountName`, `Secret` cleanly in Vault v2 and `.sav` v1 while preserving explicit default-filling in `Migrate()` and `CsvImportService`.

### 2.3 Monotonic Timing & Clipboard Contention (`REQ-FIX-004` / `A05`)
- `MainWindow.xaml.cs` already uses `Environment.TickCount64` for `_statusExpiresAt` (monotonic), but uses `DateTimeOffset.UtcNow` for `_clipboardExpiry` (wall-clock, vulnerable to NTP/manual rollback).
- `NativeSecurity.IdleMilliseconds` uses 32-bit `Environment.TickCount` (wraps every ~49.7 days via unsigned subtraction, which matches Win32 `LASTINPUTINFO.dwTime` 32-bit `GetTickCount()` semantics).
- On window close (`Closed`), `Clipboard.Clear()` can fail transiently if another app holds the Win32 clipboard open (`CLIPBRD_E_CANT_OPEN`); a bounded short retry loop (e.g., 3 attempts × 50ms) that re-verifies `ClipboardSequence` avoids silently leaking the OTP while never hanging exit.

### 2.4 Performance & Memory Cleanup (`REQ-FIX-007`)
- `EntryRow.Refresh()` currently allocates a `new TotpGenerator()` and runs Base32 decode + HMAC every 1 second for every entry, even though the TOTP code only changes once every 30s or 60s (`unixSeconds / period`). Caching `(timeStep, formattedCode)` per row (invalidated on `Clear()` or parameter/clock change) eliminates redundant crypto work without extending secret lifetime.
- `VaultService.GetEntryAsync` calls `GetEntriesAsync()` and returns `.Single(...)` without zeroing `Secret` on the non-matching entries.
- `ImportFile.ReadAsync` uses an un-sized `MemoryStream`, whose internal buffer reallocations leave prior copies unzeroed in managed heap before `finally` clears only the final `GetBuffer()`. Pre-sizing when `stream.CanSeek` (capped by `MaximumBytes`) reduces reallocation churn.
- `BrowserBridge.Dispose()` only calls `_stop.Cancel()` without awaiting or observing `_loop` completion.

---

## 3. License Audit

> [!WARNING]
> **Repository Root `LICENSE` Notice**: Root [LICENSE](../../LICENSE) currently contains `MIT License — Copyright (c) 2017 Microsoft Docs` inherited from the original WinUI 3 tutorial template repository. Maintainers should verify whether to retain dual notice (Microsoft Docs for `WinUINotes/` + project author copyright for `SecureAuthenticator/`).

| Component / Dependency | Declared Version | License | Verification Status | Compatibility / Notes |
| :--- | :--- | :--- | :---: | :--- |
| Repository root (`LICENSE`) | — | MIT (2017 Microsoft Docs) | **Verified (local file)** | Needs attribution review for new product code |
| `Microsoft.WindowsAppSDK` | `1.8.260804001` | MIT / Microsoft Software License Terms | `Unverified` (offline NuGet metadata not queried) | Standard Windows App SDK redistribution |
| `Microsoft.Windows.SDK.BuildTools` | `10.0.28000.2526` | Microsoft Software License Terms | `Unverified` (build-time only) | Build-time only, not redistributed |
| `CommunityToolkit.Mvvm` | `8.4.2` | MIT | `Unverified` (NuGet cache not queried) | Permissive |
| `Konscious.Security.Cryptography.Argon2` | `1.3.1` | MIT | `Unverified` (NuGet cache not queried) | Permissive |
| `Microsoft.Data.Sqlite` | `10.0.9` | MIT | `Unverified` (NuGet cache not queried) | Permissive |
| `SQLitePCLRaw.bundle_e_sqlite3` | `2.1.13` | Apache-2.0 (SQLite itself is Public Domain) | `Unverified` (NuGet cache not queried) | Permissive |
| `ZXing.Net` | `0.16.11` | Apache-2.0 | `Unverified` (NuGet cache not queried) | Permissive |
| `jsqr` (`extension/vendor/jsQR.js`) | `1.4.0` | Apache-2.0 | **Verified (`vendor/jsQR.LICENSE`)** | `jsQR.LICENSE` is bundled in extension & packages |
| Inno Setup 6 (`iscc.exe`) | 6.x | Inno Setup License (Modified BSD-like, free for commercial/OSS) | `Unverified` (host tool) | Build-time installer compiler |
| Themida (Oreans Technologies) | Local | **Proprietary / Commercial** | **Local-only optional tool** | Not in repo; invoked only if user supplies local license/tool via `build.secrets.local.json`. Note: Open-source builds remain fully buildable with `-SkipThemida`. |

---

## 4. Explicit `Unverified` Ledger

Per EGM Phase 2 rules, the following items are explicitly marked **`Unverified`** until host `.NET SDK` alignment (`OQ-001`) and live verification are executed:

1. **Live `dotnet build` & `SecureAuthenticator.Tests` execution on current host**: `Unverified` (blocked by `global.json` requiring `.NET SDK 10.0.300` while host has `11.0.101`).
2. **Current live NuGet vulnerability scan (`dotnet list package --vulnerable --include-transitive`)**: `Unverified` (last recorded 0 vulnerabilities on 2026-09-15; must be re-run once SDK is aligned).
3. **Current live `npm audit` in `SecureAuthenticator/extension/`**: `Unverified` (last recorded 0 vulnerabilities on 2026-09-15; to be re-run in QA/Verification).
4. **Cross-browser end-to-end extension acceptance (Chrome / Edge / Firefox)**: `Unverified` (only synthetic `jsQR` decode and Named Pipe host tests exist).
5. **Authenticode signing & SmartScreen reputation**: `Unverified` (no signing certificate configured; binaries are currently `NotSigned`).
6. **Themida-protected binary compatibility with Windows App SDK 1.8 runtime on clean Windows 10 2004 / Windows 11 machines**: `Unverified` (requires clean-VM smoke test when `.tmd` is used).
