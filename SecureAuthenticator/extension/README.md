# `SecureAuthenticator/extension/` Directory Contract

> **Scope**: Manifest V3 browser extension (Chromium / Edge / Firefox via `Prepare-Firefox.ps1`) for user-triggered local QR decoding.

## Files

| File | Role |
| :--- | :--- |
| `manifest.json` | MV3 manifest (`version: 0.2.2`); permissions: `nativeMessaging`, `activeTab` |
| `popup.html` / `popup.js` | User-triggered active-tab screenshot capture → local `jsQR` decode → `sendNativeMessage('com.secureauthenticator.host', { method: 'add_otp', uri })` |
| `vendor/jsQR.js` / `vendor/jsQR.LICENSE` | Bundled local QR decoder (`jsqr@1.4.0`, verified by `package.json` / `package-lock.json`) |
| `com.secureauthenticator.host.json` | Native Messaging host manifest template |

## Security Boundary

- Active-tab screenshots remain in popup memory and are zeroed (`pixels.data.fill(0)`) immediately after decoding.
- Only validated `otpauth://totp/` URIs (≤ 8192 chars) are sent to `SecureAuthenticator.BrowserHost`.
- No OTP retrieval, autofill, or vault read APIs exist in the extension or host protocol.
