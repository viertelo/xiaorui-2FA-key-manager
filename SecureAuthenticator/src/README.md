# `SecureAuthenticator/src/` Directory Contract

> **Scope**: All C# production assemblies and desktop/host executables.

## Projects & Layering

| Project | Target | Responsibility | Dependencies |
| :--- | :--- | :--- | :--- |
| `SecureAuthenticator.Core` | `net10.0` | Domain models (`AuthenticatorEntry`, `VaultConfig`), interfaces, `AppPaths`, `BrowserProtocol`, `CapacityLimits`, `StrictJson` | None |
| `SecureAuthenticator.Crypto` | `net10.0` | Argon2id KDF (64 MiB / 3 passes / 4 lanes) & AES-256-GCM envelope encryption (`CryptoService`) | `Core`, `Konscious.Security.Cryptography.Argon2` |
| `SecureAuthenticator.Totp` | `net10.0` | RFC 6238 TOTP generator (`SHA1`/`SHA256`/`SHA512`, `6`/`8` digits, `30`/`60`s), strict `Base32Encoding`, `OtpAuthParser` | `Core` |
| `SecureAuthenticator.Vault` | `net10.0` | Single-row encrypted SQLite Vault v2 (`SecureVault`), transactional legacy migration, key rotation (`VaultService`) | `Core`, `Totp`, `Microsoft.Data.Sqlite`, `SQLitePCLRaw.bundle_e_sqlite3` |
| `SecureAuthenticator.Backup` | `net10.0` | `.sav` v1 encrypted export/import (`BackupService`), `CsvImportService`, legacy `XiaoruiBackup`, size-capped `ImportFile` | `Core`, `Crypto`, `Totp` |
| `SecureAuthenticator.License` | `net10.0` | Obsolete Free-only compatibility shim (`MockLicenseClient`, always returns `false`); unreferenced by WinUI | `Core` |
| `SecureAuthenticator.BrowserHost` | `net10.0` (Exe) | Native Messaging stdio bridge forwarding `ping`/`get_status`/`add_otp` over `CurrentUserOnly` Named Pipe | `Core` |
| `SecureAuthenticator.WinUI` | `net10.0-windows10.0.26100.0` (WinExe, x64) | Unpackaged self-contained WinUI 3 desktop UI (`MainWindow`), `BrowserBridge`, `NativeSecurity`, `ZXing.Net` QR image import | `Core`, `Crypto`, `Vault`, `Backup`, `Totp`, `WindowsAppSDK`, `CommunityToolkit.Mvvm`, `ZXing.Net` |

## Excluded Archived Prototype Files

- `SecureAuthenticator.WinUI.csproj` explicitly excludes `Views/**/*.cs`, `Views/**/*.xaml`, `ViewModels/**/*.cs`, `Helpers/**/*.cs`, and `MainPage.xaml*` (archived pre-refactor prototype).
- Dead template `Class1.cs` files and `nav.log` / `screenshot.png` were removed in Phase 8 (`TASK-009`).
