# Privacy Policy — Secure Authenticator

**Last Updated**: 2026-12-26

Secure Authenticator is a **100% free, local-first, offline-only** two-factor authentication (2FA / TOTP) application for Windows.

## 1. Data Collection
- **We collect zero personal data.**
- Secure Authenticator does **not** include telemetry, analytics, crash-reporting SDKs, advertising, user accounts, or cloud synchronization.
- The application makes **zero outbound network requests**.

## 2. Local Data Storage
- All authenticator accounts, TOTP secrets, and settings are stored exclusively on your local Windows device.
- Your vault database (`vault.db`) is encrypted locally using **Argon2id** key derivation and **AES-256-GCM** authenticated encryption protected by your master password.
- Your master password is never stored on disk and cannot be recovered by the developer.

## 3. Clipboard & Optional Companion Extension
- Copied TOTP codes are marked non-roamable and excluded from Windows Clipboard History, and are automatically cleared after 30 seconds (unless replaced by newer content you copy).
- If you optionally install the companion browser extension, active-tab QR code scanning runs entirely locally in browser memory; screenshots are immediately zeroed and never uploaded.

## 4. Third-Party Sharing
- Because no data is collected or transmitted, no user data is ever shared with or sold to any third party.

## 5. Contact
- For privacy or security inquiries, please open an issue or contact the maintainer via the project's GitHub repository: https://github.com/viertelo/xiaorui-2FA-key-manager
