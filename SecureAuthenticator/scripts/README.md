# `SecureAuthenticator/scripts/` Directory Contract

> **Scope**: Local build, testing, portable ZIP packaging, protected Windows installer generation, and browser host registration.

## Scripts

| File | Responsibility |
| :--- | :--- |
| `Build.ps1` | Release build (`SecureAuthenticator.slnx`), run `.NET` regression tests + `Verify-Qr.cjs`, optional `-Publish` to `artifacts/desktop` & `artifacts/browser-host` |
| `Start.ps1` | Launch local desktop build |
| `Package-Portable.ps1` | Build + test + self-contained publish + `portable.mode` + ZIP entry validation + offline link check + SHA-256 (reads `<Version>` from `Directory.Build.props`) |
| `Package-ProtectedInstaller.ps1` | End-to-end installer pipeline: build/test → self-contained publish → optional Themida protection → Inno Setup 6 (`installer.iss`, or 7-Zip SFX fallback) → SHA-256 |
| `installer.iss` | Inno Setup 6 script (`lzma2/ultra64`, per-user default `PrivilegesRequired=lowest`, preserves `%LOCALAPPDATA%\SecureAuthenticator`) |
| `Register-BrowserHost.ps1` | Register Native Messaging host manifest for Chrome / Edge / Firefox |
| `Prepare-Firefox.ps1` | Prepare Firefox-compatible extension manifest |

## Secret Configuration Boundary

- `Package-ProtectedInstaller.ps1` reads optional local paths/settings from `build.secrets.local.json` (gitignored).
- Public schema template lives at repo root: `build.secrets.example.json`.
- Never hardcode local tool paths, `.pfx` passwords, or `.tmd` secrets in tracked scripts.
