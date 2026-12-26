# 隐私政策 / 隱私權政策 / Privacy Policy / プライバシーポリシー

**应用名称 / App Name**: 小瑞2FAS保险小工具 / 小瑞2FAS保險小工具 / Xiaorui 2FAS Vault / Xiaorui 2FAS ボールト  
**更新日期 / Last Updated**: 2026-12-26

---

## 简体中文（隐私政策）

**小瑞2FAS保险小工具**是一款 **100% 免费开源、本地优先、完全离线** 的 Windows 两步验证（2FA / TOTP）安全管理工具。

1. **零数据收集**：本应用**不收集、不存储、不上传**任何个人身份信息、设备标识符、使用统计、遥测日志或崩溃报告，无广告 SDK，无第三方追踪。
2. **零联网通信**：本应用在生产环境中**不发起任何对外网络请求**，不提供也无需注册任何云端账号。
3. **纯本地加密存储**：
   - 您的所有验证器账号、TOTP 密钥与偏好设置仅保存在您本机的 Windows 设备上（本地数据库 `vault.db`）。
   - 保险库采用 **Argon2id**（64 MiB）派生主密钥，并由 **AES-256-GCM** 认证加密保护全部账号与密钥。
   - 您的主密码绝不以明文形式写入磁盘，开发者无法获取或找回您的主密码，请务必定期导出加密备份（`.sav`）。
4. **剪贴板与可选浏览器扩展**：
   - 复制的验证码会被标记为不进入 Windows 剪贴板历史且不跨设备漫游，并在 30 秒后自动清除（期间若您复制了其他内容则不会覆盖）。
   - 若您主动安装了可选浏览器伴侣扩展，页面二维码扫描完全在浏览器本地内存中完成，截图数据解码后立即清零，绝不上传网络。
5. **数据共享**：由于本应用不收集也不传输任何数据，因此绝不存在向任何第三方共享或出售用户数据的情况。
6. **联系方式**：如对隐私或安全有任何疑问，请通过开源仓库联系维护者：https://github.com/viertelo/xiaorui-2FA-key-manager

---

## 繁體中文（隱私權政策）

**小瑞2FAS保險小工具**是一款 **100% 免費開源、本機優先、完全離線** 的 Windows 兩步驟驗證（2FA / TOTP）安全管理工具。

1. **零資料收集**：本應用程式**不收集、不儲存、不上傳**任何個人資訊、裝置識別碼、使用統計、遙測日誌或當機報告，無廣告、無第三方追蹤。
2. **零網路連線**：本應用程式**不發起任何對外網路連線**，無需註冊帳號，無雲端同步。
3. **純本機加密儲存**：所有驗證器帳號、TOTP 金鑰與設定皆僅儲存在您的本機 Windows 裝置上，使用 **Argon2id + AES-256-GCM** 加密保護；主密碼絕不落盤且無法找回，建議定期匯出加密備份（`.sav`）。
4. **剪貼簿與選用瀏覽器擴充功能**：複製的驗證碼不進入剪貼簿歷程與漫遊，30 秒後自動清除；選用瀏覽器擴充功能之 QR 碼掃描完全在本機記憶體完成並立即清零。
5. **聯絡方式**：https://github.com/viertelo/xiaorui-2FA-key-manager

---

## English (Privacy Policy)

**Xiaorui 2FAS Vault** is a **100% free, open-source, local-first, offline-only** two-factor authentication (2FA / TOTP) security application for Windows.

1. **Zero Data Collection**: We collect **no** personal information, device identifiers, analytics, telemetry, or crash reports. There are no ads or third-party tracking SDKs.
2. **Zero Network Access**: The application makes **zero outbound network requests** and requires no cloud account or sign-in.
3. **Local Encrypted Storage**:
   - All authenticator accounts, TOTP secrets, and settings are stored exclusively on your local Windows device (`vault.db`).
   - Your vault is protected using **Argon2id** (64 MiB) key derivation and **AES-256-GCM** authenticated encryption.
   - Your master password is never stored on disk and cannot be recovered by the developer. Please export encrypted backups (`.sav`) regularly.
4. **Clipboard & Optional Companion Extension**:
   - Copied OTP codes are excluded from Windows Clipboard History and cross-device roaming, and automatically clear after 30 seconds (without overwriting newer content you copy).
   - If you optionally install the companion browser extension, active-tab QR code scanning runs entirely locally in browser memory; screenshots are immediately zeroed and never uploaded.
5. **Third-Party Sharing**: Because no data is collected or transmitted, no user data is ever shared with or sold to any third party.
6. **Contact**: https://github.com/viertelo/xiaorui-2FA-key-manager

---

## 日本語（プライバシーポリシー）

**Xiaorui 2FAS ボールト**は、**完全無料・オープンソース・ローカル優先・完全オフライン**の Windows 向け2段階認証（2FA / TOTP）管理ツールです。

1. **データ収集ゼロ**：個人情報、端末識別子、利用統計、テレメトリ、クラッシュレポートを一切収集・送信しません。広告や追跡 SDK も含みません。
2. **ネットワーク通信ゼロ**：外部サーバーへの通信は一切行わず、クラウド登録も不要です。
3. **ローカル暗号化保存**：すべての認証アカウントと TOTP シークレットはお使いの Windows 端末内にのみ保存され、**Argon2id + AES-256-GCM** で暗号化保護されます。マスターパスワードは保存されず復元できませんので、定期的に暗号化バックアップ（`.sav`）を作成してください。
4. **クリップボードおよびオプション拡張機能**：コピーした認証コードはクリップボード履歴や同期から除外され、30秒後に自動消去されます。オプションのブラウザ拡張機能による QR 読み取りもローカルメモリ内で完結し、画像は即座に消去されます。
5. **お問い合わせ**：https://github.com/viertelo/xiaorui-2FA-key-manager
