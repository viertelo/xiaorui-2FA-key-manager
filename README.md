# Secure Authenticator

基于 **C# 14、.NET 10、WinUI 3 与 Windows App SDK** 的 Windows 本地 2FA 验证器。**完全免费开源、本地离线运行、无账号数量付费限制、零云端同步与零遥测**。

## 已实现

- 主密码创建、解锁、锁定与修改；Argon2id + 随机 Vault 密钥 + AES-256-GCM。
- SQLite 加密保存全部账号内容，包括服务名称、账号、密钥和验证码参数。
- TOTP：SHA1 / SHA256 / SHA512，6 / 8 位，30 / 60 秒；倒计时、搜索、编辑、删除、置顶。
- 手动输入、otpauth URI、二维码图片、CSV/TSV（包括 Bitwarden TOTP 列）、旧 Xiaorui .sav 导入。
- 独立备份密码的 .sav 导出与原子合并恢复；重名或超限时整批取消。
- Windows 锁屏／挂起锁定、系统空闲自动锁定、复制 30 秒后清理；保留用户随后复制的其它内容。
- 浏览器扩展：用户点击后本地扫描当前可见页面二维码，经 Native Messaging 发送 URI，由桌面端确认后添加。
- 原型数据库首次正确解锁时事务迁移；保留已有账号及密钥。
- 系统／浅色／深色外观；提示自动关闭；设置页显示实际数据库路径。

## 运行

支持 Windows 10 2004（19041）及以上的 x64 系统，建议 Windows 11。

已构建的程序位于：

`SecureAuthenticator/artifacts/desktop/SecureAuthenticator.WinUI.exe`

必须保留整个 desktop 目录。它包含 .NET 和 Windows App SDK 运行时，不能只复制 exe。

```powershell
pwsh -File ./SecureAuthenticator/scripts/Start.ps1
```

首次启动设置至少 12 个字符的主密码。主密码无法找回；请及时从主界面导出加密备份。

## 构建与验证

安装 .NET 10 SDK、Windows SDK 10.0.26100 及 Visual Studio 的 WinUI／Windows 应用开发工具。打开 `SecureAuthenticator/SecureAuthenticator.slnx`，选择 x64。

```powershell
pwsh -File ./SecureAuthenticator/scripts/Build.ps1 -Publish
```

该脚本执行 Release 构建、独立回归测试程序和桌面／浏览器主机发布。回归测试通过退出码报告结果，不依赖第三方测试运行器：

```powershell
dotnet build SecureAuthenticator/SecureAuthenticator.slnx -c Release
dotnet SecureAuthenticator/tests/SecureAuthenticator.Tests/bin/Release/net10.0/SecureAuthenticator.Tests.dll
```

## 绿色版 ZIP

`SecureAuthenticator/artifacts/SecureAuthenticator-0.2.2-win-x64-portable.zip`

完整解压后双击 `SecureAuthenticator.WinUI.exe`。绿色版通过 `portable.mode` 将数据和设置保存在程序旁的 `Data` 目录，不需要安装运行时。备份／升级前请关闭程序并保留 `Data`。

[绿色版使用说明](docs/PORTABLE.md)。重新打包：

```powershell
pwsh -File ./SecureAuthenticator/scripts/Package-Portable.ps1
```

脚本执行构建、回归测试、自包含发布、ZIP 条目检查与 SHA-256 校验文件生成。源码保存在 Git；ZIP 不提交到源码分支，可从本地 artifacts 或 GitHub Actions 构建产物取得。

## 安装版应用（Inno Setup + Themida 加壳加固）

`SecureAuthenticator/artifacts/SecureAuthenticator-0.2.2-win-x64-Setup.exe`

采用 **Inno Setup 6** 现代安装向导，内置 `lzma2/ultra64` 固实压缩（体积仅 ~82.8MB），并集成 **Themida** 深度虚拟机加壳（Multi-VM、反调试、反内存 Dump、入口点混淆）。安装版自动隔离并安全保全 `%LOCALAPPDATA%/SecureAuthenticator` 中的保险库数据，覆盖升级零数据丢失风险。

一键打包命令：
```powershell
pwsh -File ./SecureAuthenticator/scripts/Package-ProtectedInstaller.ps1
```

详见：
- [完整打包与安全加固技术白皮书](docs/PACKAGING_AND_PROTECTION_TECH.md)
- [Themida 最高防护系数配置指南](docs/THEMIDA_PROTECTION_GUIDE.md)

## 数据位置

默认：`%LOCALAPPDATA%/SecureAuthenticator/vault.db`；偏好设置：同目录下的 `settings.json`。

开发测试可设置 `SECUREAUTHENTICATOR_VAULT_PATH` 指向独立数据库。请勿将真实密钥、数据库、备份或主密码提交到 Git。

## 文档与边界

- [Microsoft Store 上架与发布指南](docs/STORE_SUBMISSION_GUIDE.md)
- [隐私政策](PRIVACY.md)
- [打包与安全加固技术白皮书](docs/PACKAGING_AND_PROTECTION_TECH.md)
- [Themida 最高防护系数配置指南](docs/THEMIDA_PROTECTION_GUIDE.md)
- [绿色版使用说明](docs/PORTABLE.md)
- [重构说明与开发指南](docs/DEVELOPMENT.md)
- [浏览器安装与协议](docs/BROWSER.md)
- [安全模型与存储格式](SECURITY.md)
- [CSV 与旧备份导入](docs/IMPORT.md)
- [本次安全复核](docs/SECURITY-REVIEW-2026-09-14.md)
- 原始需求：[完整设计文档](Secure%20Authenticator%20—%20完整开发设计文档.md)

尚未交付：摄像头扫描、浏览器取码与自动填充、扩展商店发行、Windows Hello 解锁。浏览器 Chrome／Edge／Firefox 的安装与完整交互验收需要在各浏览器中执行，当前没有声称完成跨浏览器实测。

`WinUINotes/` 是历史教程，与当前产品无关。`Views/`、`ViewModels/`、`MainPage.xaml` 等旧原型源文件暂保留但已排除编译，避免覆盖重构前的未提交修改。旧 `publish_output/` 不是当前交付物。

技术依据：[Windows App SDK 1.8 发布说明](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-notes/windows-app-sdk-1-8)、[自包含部署](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/self-contained-deploy/deploy-self-contained-apps)、[RFC 6238](https://www.rfc-editor.org/rfc/rfc6238.html)。
