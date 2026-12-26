# Microsoft Store 上架与发布指南 (`Secure Authenticator`)

> **目标平台**：Windows 10 (2004 / 19041+) & Windows 11 x64（Microsoft Store MSIX 分发）  
> **定价模式**：100% 永久免费、无内购、无账号数量限制、无广告、无遥测

---

## 1. 上架前已完成的关键工程改造

| 改造项 | 原因与 Store 审核要求 | 当前状态 |
| :--- | :--- | :---: |
| **彻底移除付费 / Free 10 账号限制与 `SecureAuthenticator.License`** | 完全免费上架，避免应用内出现“Free 限额 / 激活尚未接入”误导审核员或用户 | **已完成** |
| **移除 `Package.appxmanifest` 中多余的 `systemAIModels` 能力** | 原模板残留 `<systemai:Capability Name="systemAIModels"/>` 会导致 Microsoft Store 审核直接拒审 | **已完成** |
| **修正 `Package.appxmanifest` 元数据与最低系统版本** | `DisplayName`、`Description`、`MinVersion=10.0.19041.0` 与 `.csproj` 对齐，版本号规范为 4 段 `0.3.0.0` | **已完成** |
| **条件化 `WindowsPackageType` 支持双模式构建** | 默认保持非打包绿色版/安装版兼容，传入 `-p:BuildMsix=true` 或在 VS 中打包时无缝生成 Store MSIX | **已完成** |
| **全新 Windows 11 Fluent 2 应用图标与全套 Store 视觉资产** | 生成透明背景 `AppIcon.png`、多分辨率 `AppIcon.ico`、`StoreLogo`、`Square44x44`、`Square150x150`、`Wide310x150`、`SplashScreen`、`LockScreenLogo`，并在窗口标题栏/任务栏调用 `AppWindow.SetIcon` | **已完成** |
| **Fluent Design 界面重构** | Windows 11 `MicaBackdrop` + 自定义标题栏 + 居中卡片锁屏 + `SplitButton` 添加入口 + 仅置顶筛选 + 服务首字母徽标 + 一键复制验证码 + 一键置顶星标 | **已完成** |
| **独立隐私政策文件 ([PRIVACY.md](../PRIVACY.md))** | Microsoft Store 强制要求填写可公开访问的隐私政策链接（即使 100% 离线应用也必须提供） | **已完成** |

---

## 2. 上架 Microsoft Store 前仍需你确认与改良的 6 件事

1. **Partner Center 应用关联（必填）**：
   - 在 Microsoft Partner Center 注册开发者账号并保留应用名称（如 `Secure Authenticator`）。
   - 用 Visual Studio 2022/2026 打开 `SecureAuthenticator/SecureAuthenticator.slnx` → 右键 `SecureAuthenticator.WinUI` → **Publish → Associate App with the Store**。VS 会自动把 `Package.appxmanifest` 中的占位 `Identity Name`、`Publisher`、`PublisherDisplayName` 替换为你的真实商店身份。
2. **切勿对 Microsoft Store MSIX 包使用 Themida 加壳**：
   - Microsoft Store 会由微软官方统一对 `.msixupload` 进行代码签名与安全扫描。**Themida 虚拟化加壳会触发 WACK / Defender 启发式拦截导致拒审**；Themida 仅适用于你自己站外分发的 `Setup.exe`，上架 Store 时直接走 Visual Studio `Create App Packages` 生成纯净 `.msixupload`。
3. **填报 `runFullTrust` 权限说明（Store 提交表必填）**：
   - WinUI 3 桌面应用默认需要 `<rescap:Capability Name="runFullTrust" />`（用于 SQLite 本地数据库、Win32 锁屏/休眠监听 `WTSRegisterSessionNotification`、空闲检测 `GetLastInputInfo` 与命名管道）。
   - 在 Partner Center 的 *Submission → Notes for certification* 中填写简短说明：
     > *"Desktop WinUI 3 local-first 2FA authenticator. Uses runFullTrust solely for local encrypted SQLite storage, Windows session lock/idle auto-lock (WTSRegisterSessionNotification / GetLastInputInfo), and optional local current-user Named Pipe IPC for companion browser QR import. Zero network access."*
4. **隐私政策链接与年龄分级（必填）**：
   - Privacy Policy URL 可直接填写仓库公开链接：`https://github.com/viertelo/xiaorui-2FA-key-manager/blob/main/PRIVACY.md`。
   - 年龄分级问卷（IARC）：无暴力、无联网、无用户生成内容、无内购，预计获评全年龄段（3+ / Everyone）。
5. **运行 Windows App Certification Kit (WACK) 本地自检**：
   - 在 Visual Studio 生成 `.msixupload` 后，务必点击 **Launch Windows App Certification Kit** 跑一遍本地认证检查（验证 MSIX 清单、二进制安全标志、图标尺寸、无崩溃启动与干净卸载）。
6. **商店展示素材 & 多语言加分项（推荐）**：
   - 准备 3–4 张 1920×1080 浅色/深色模式真实界面截图（使用虚构测试账号，切勿截入真实 TOTP 密钥或验证码！）。
   - 当前界面为中文；如果计划面向全球商店用户，可在下一迭代恢复 `Strings/en-US/Resources.resw` 与 `zh-CN/Resources.resw` 英文自动切换，能显著提升海外审核通过率与下载量。
   - **可选体验加分项（后续迭代建议）**：
     - **Windows Hello 解锁**（用 `UserConsentVerifier` 保护解锁体验，同时保留主密码兜底）；
     - **桌面窗口防截屏保护**（`SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE)`，在设置页提供开关）；
     - **ARM64 构建支持**（覆盖 Surface / Snapdragon X 笔记本用户）。
