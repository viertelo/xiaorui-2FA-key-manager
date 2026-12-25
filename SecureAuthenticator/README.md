# `SecureAuthenticator/` Directory Contract

> **Scope**: Primary product workspace for the Windows 10/11 local-first 2FA authenticator (`.NET 10`, `C# 14`, `WinUI 3`, `Windows App SDK 1.8`).

## Layout

| Directory / File | Responsibility |
| :--- | :--- |
| `SecureAuthenticator.slnx` | Solution manifest (8 `src/` projects + 1 `tests/` project) |
| `Directory.Build.props` | Shared compiler defaults (`Nullable=enable`, `LangVersion=14.0`, `Deterministic=true`, `Version=0.2.2`, `NuGetAudit=true`) |
| `src/` | Core libraries, desktop WinUI 3 app, and Native Messaging host ([src/README.md](./src/README.md)) |
| `extension/` | Manifest V3 browser extension for local QR scanning ([extension/README.md](./extension/README.md)) |
| `scripts/` | Build, portable ZIP, Inno Setup + Themida installer, and browser registration scripts ([scripts/README.md](./scripts/README.md)) |
| `tests/` | Standalone regression runner and verification scripts ([tests/README.md](./tests/README.md)) |
| `artifacts/` | Gitignored build, publish, ZIP, and installer outputs |
| `publish_output/` | Gitignored legacy publish directory (not a current deliverable) |

## Non-Negotiable Boundaries

- **Offline / Local-First**: No telemetry, cloud sync, or outbound network calls in production code.
- **Data Isolation**: Never commit `.db`, `.sav`, `.pfx`, `settings.json`, or real secrets into this tree.
- **Single Version Source**: `<Version>0.2.2</Version>` in `Directory.Build.props` is read dynamically by `Package-Portable.ps1`, `Package-ProtectedInstaller.ps1`, and `Verify-Portable.ps1`, and asserted against `extension/manifest.json` / `package.json` / `package-lock.json`.
