# Secure Authenticator 绿色版

适用 Windows 10 2004 及以上 x64，推荐 Windows 11。内置 .NET 与 Windows App SDK，免安装。

## 启动

1. 将 ZIP 完整解压到有写入权限的目录，例如 D:/Apps/SecureAuthenticator。
2. 双击 SecureAuthenticator.WinUI.exe。
3. 首次设置至少 12 个字符的主密码。

不要只取出 exe，也不要在压缩包内直接运行。当前版本未作代码签名。

## 数据跟随程序

portable.mode 标识文件启用绿色模式。保险库保存在程序旁 Data/vault.db，设置保存在 Data/settings.json。普通桌面功能不自动写入注册表或系统应用数据目录。

移动程序或备份时，先关闭应用，再复制整个文件夹。升级时保留 Data 目录，仅替换程序文件。请定期导出独立密码加密的 .sav 备份。

不要删除 portable.mode；删除后应用会切换回系统用户数据目录。主密码无法找回。

原普通版数据不会自动移入绿色版。请在原版导出 .sav，再用绿色版恢复；这样可以保留原数据。跨设备不要同时写入同一份保险库。

## 可选浏览器扩展

绿色版核心功能不需要浏览器扩展。需要时可在 Chrome／Edge 的扩展管理页加载 Extension 目录，然后按扩展实际 ID 运行：

```powershell
pwsh -File ./Register-BrowserHost.ps1 -Browser Edge -ExtensionId <实际扩展ID>
```

Chrome 使用 -Browser Chrome。此步骤属于可选注册，会写当前用户注册表和 %LOCALAPPDATA%/SecureAuthenticator/NativeMessaging。移动整个绿色版目录后需重新注册。该脚本不会自动执行。

扫码图片在本地解码；添加账号需要在桌面确认。浏览器取码和自动填充尚未实现。

## 当前范围

离线 Free 版，最多新增到 10 个账号；包括账号增删改查、二维码图片／URI 导入、TOTP、加密备份与恢复、自动锁定和剪贴板清理。激活尚未接入。摄像头扫码、签名 MSIX 和完整跨浏览器验收尚未完成。

## 导入与数据保护

主界面“导入文件”接受 CSV/TSV、新版加密备份和旧 Xiaorui v1 .sav，最大 65 MiB。旧备份在本地输入导出时的密码。先预览，再事务合并；重名或超过 10 个账号整批取消。CSV 需要包含 TOTP 密钥或 URI，不能只包含登录密码。

设置页可查看实际数据库路径。成功提示约 4 秒消失，错误提示约 8 秒消失。数据库账号内容加密保存；正确主密码会解密到内存，无法抵御控制系统或读取解锁内存的攻击者。CSV 原文件通常是明文，导入不会自动清除原文件。