# 浏览器扩展

## Chrome / Edge

1. 运行 scripts/Build.ps1 -Publish，启动桌面应用。
2. 打开浏览器扩展管理页，开启开发者模式，加载 SecureAuthenticator/extension 目录。
3. 复制分配的扩展 ID（32 个字母），注册当前用户的 Native Messaging 主机：

```powershell
pwsh -File SecureAuthenticator/scripts/Register-BrowserHost.ps1 -Browser Edge -ExtensionId <实际扩展ID>
# Chrome 使用 -Browser Chrome
```

注册脚本写入当前用户注册表与 %LOCALAPPDATA%/SecureAuthenticator/NativeMessaging。它不会自动运行，也不会修改全局浏览器设置。移动 browser-host 发布目录后需重新注册。注册路径不能使用仓库内旧的 com.secureauthenticator.host.json 占位文件。

4. 在目标网站显示二维码，点击扩展“扫描当前页面”；识别在本地进行，当前仅处理当前可见区域的一个二维码。
5. 点击“发送到桌面端”，在桌面添加窗口检查服务、账号和参数后保存。

也可以粘贴 otpauth URI。扩展关闭后不会保留 URI。没有后台全站扫描权限，不读取浏览器密码。

## Firefox

运行 scripts/Prepare-Firefox.ps1 生成 artifacts/extension-firefox，然后在 about:debugging 临时加载该目录的 manifest.json，使用：

```powershell
pwsh -File SecureAuthenticator/scripts/Register-BrowserHost.ps1 -Browser Firefox -ExtensionId secure-authenticator@local
```

临时扩展在浏览器重启后失效。正式发行需要 Mozilla 签名。当前尚未进行 Firefox 的完整安装验收。

## 协议

请求与响应使用 UTF-8 JSON，前缀 4 字节 little-endian 长度，最大正文 65536 字节。JSON 字段 camelCase。

```json
{"id":"request-1","method":"add_otp","uri":"otpauth://totp/..."}
```

支持 ping、get_status、add_otp。响应包含 id、success、status 或 error。常见错误：VAULT_LOCKED、BUSY、CANCELLED、INVALID_REQUEST、DESKTOP_UNAVAILABLE、UNSUPPORTED_METHOD。

Host 不自行创建 Vault，不接收主密码；get_totp、get_codes、自动填充没有实现。桌面和 Host 必须使用同一个 Windows 用户身份，且都以普通权限运行。

## 本地二维码库

vendor/jsQR.js 固定来自 npm jsqr@1.4.0，MIT 许可证随附。无需 CDN。更新步骤：

```powershell
cd SecureAuthenticator/extension
npm ci --ignore-scripts
Copy-Item node_modules/jsqr/dist/jsQR.js vendor/jsQR.js
Copy-Item node_modules/jsqr/LICENSE vendor/jsQR.LICENSE
node --check popup.js
```

跨浏览器待验收：扩展加载、主机注册、截图权限、成功添加、拒绝确认、锁定、主机断开和多个二维码页面。当前自动测试验证底层 framing，不代替真实浏览器端到端测试。
