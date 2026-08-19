可以。下面我直接给你整理成一份可以作为项目 `docs/DEVELOPMENT.md` / AI 编程总提示词基础的**完整开发文档**。重点按照你前面确定的要求设计：**开源、本地优先、加密 Vault、Master Password、WinUI 3、浏览器插件、QR 自动识别、Free 10 个、Pro 无限、与你现有 Activation System 对接**。

# Secure Authenticator — 完整开发设计文档

## 1. 项目概述

**项目名称：** Secure Authenticator
**项目类型：** 开源、本地优先的 2FA/TOTP 验证器
**核心平台：** Windows
**核心 UI：** WinUI 3
**开发语言：** C# / .NET
**浏览器：** Chrome / Edge / Firefox
**数据存储：** 本地 SQLite + 加密 Vault
**许可证系统：** 对接现有 Activation System

### 产品定位

Secure Authenticator 是一款：

- 本地优先
- 离线可用
- 加密保存
- 开源
- 极简
- 实用
- 无账号强制注册
- 不上传 TOTP Secret
- 支持浏览器二维码自动识别
- 支持浏览器与桌面客户端通信
- Free 最多保存 10 个账号
- Pro 无限保存

的 2FA Authenticator。

------

# 2. 核心产品原则

项目必须遵守以下原则。

## 2.1 Local-first

所有用户的 2FA 数据默认只保存在本地。

```text
User
  ↓
Secure Authenticator
  ↓
Local Encrypted Vault
```

服务器不保存：

- TOTP Secret
- Master Password
- Vault 内容
- 用户账号密码
- OTP 验证码

------

# 3. Zero-Knowledge 设计

服务器只能知道许可证相关信息：

```text
Product
Plan
LicenseId
InstallationId
ActivationStatus
Entitlements
IssuedAt
ExpiresAt
```

服务器不能知道：

```text
TOTP Secret
Issuer
Account
OTP Code
Vault
Master Password
Backup Password
```

------

# 4. Free / Pro 模型

## Free

最多保存：

```text
10 个 Authenticator Entry
```

所有核心功能开放：

| 功能            | Free |
| --------------- | ---- |
| TOTP            | ✅    |
| QR 导入         | ✅    |
| 手动添加        | ✅    |
| 编辑            | ✅    |
| 删除            | ✅    |
| 搜索            | ✅    |
| 加密 Vault      | ✅    |
| Master Password | ✅    |
| 自动锁定        | ✅    |
| 加密导出        | ✅    |
| 加密导入        | ✅    |
| 浏览器 QR 识别  | ✅    |
| 浏览器连接      | ✅    |
| 10 个账号       | ✅    |
| 无限账号        | ❌    |
| Pro             | ❌    |

## Pro

```text
max_entries = unlimited
```

可以额外提供：

- 无限 Authenticator
- 浏览器自动填充
- 多浏览器支持
- 高级功能

但第一版本不要人为限制基础安全功能。

------

# 5. 总体架构

```text
                         ┌─────────────────────────┐
                         │    Activation System     │
                         │                         │
                         │ License                 │
                         │ Activation              │
                         │ Entitlement             │
                         └───────────┬─────────────┘
                                     │
                                HTTPS API
                                     │
                                     ▼
┌───────────────────────────────────────────────────────────┐
│                 Secure Authenticator                     │
│                                                           │
│  ┌────────────────┐                                       │
│  │    WinUI 3     │                                       │
│  │       UI       │                                       │
│  └───────┬────────┘                                       │
│          │                                                │
│          ▼                                                │
│  ┌────────────────┐                                       │
│  │      Core      │                                       │
│  └───────┬────────┘                                       │
│          │                                                │
│     ┌────┼────────────┬─────────────┐                    │
│     ▼    ▼            ▼             ▼                    │
│   TOTP  Vault       Backup        License                 │
│          │                                             │
│          ▼                                             │
│     Crypto Engine                                      │
│          │                                             │
│          ▼                                             │
│   Encrypted SQLite                                    │
│                                                           │
└───────────────────────────────────────────────────────────┘
                    ▲
                    │ Native Messaging
                    │
          ┌─────────┴─────────┐
          │ Browser Extension │
          │                   │
          │ QR Detector       │
          │ OTP Request       │
          │ Auto Fill         │
          └───────────────────┘
```

------

# 6. 技术栈

## Desktop

```text
C#
.NET 10
WinUI 3
Windows App SDK
CommunityToolkit.Mvvm
```

## Database

```text
SQLite
Entity Framework Core
```

## Cryptography

```text
Argon2id
AES-256-GCM
HMAC-SHA
SHA-256
CSPRNG
```

## OTP

```text
RFC 6238 TOTP
RFC 4226 HOTP
```

## QR

```text
ZXing.Net
```

## Browser

```text
TypeScript
WebExtension API
Manifest V3
Native Messaging
```

------

# 7. Solution 结构

```text
SecureAuthenticator/
│
├── SecureAuthenticator.slnx
│
├── src/
│   │
│   ├── SecureAuthenticator.Core/
│   │   ├── Models/
│   │   ├── Interfaces/
│   │   ├── Services/
│   │   └── Exceptions/
│   │
│   ├── SecureAuthenticator.Crypto/
│   │   ├── Argon2/
│   │   ├── Encryption/
│   │   ├── KeyManagement/
│   │   └── Random/
│   │
│   ├── SecureAuthenticator.Totp/
│   │   ├── TotpGenerator.cs
│   │   ├── HotpGenerator.cs
│   │   ├── OtpAuthParser.cs
│   │   └── Base32.cs
│   │
│   ├── SecureAuthenticator.Vault/
│   │   ├── VaultDbContext.cs
│   │   ├── Entities/
│   │   ├── Repositories/
│   │   └── Services/
│   │
│   ├── SecureAuthenticator.Backup/
│   │   ├── BackupService.cs
│   │   ├── RestoreService.cs
│   │   └── BackupFormat.cs
│   │
│   ├── SecureAuthenticator.License/
│   │   ├── LicenseClient.cs
│   │   ├── LicenseValidator.cs
│   │   ├── EntitlementService.cs
│   │   └── LicenseModels.cs
│   │
│   ├── SecureAuthenticator.Platform/
│   │   ├── Windows/
│   │   └── Common/
│   │
│   ├── SecureAuthenticator.BrowserHost/
│   │   ├── NativeMessagingHost.cs
│   │   ├── RequestRouter.cs
│   │   └── BrowserSecurity.cs
│   │
│   └── SecureAuthenticator.WinUI/
│       ├── Views/
│       ├── ViewModels/
│       ├── Controls/
│       ├── Services/
│       ├── Resources/
│       └── Assets/
│
├── browser/
│   └── SecureAuthenticator.Extension/
│       ├── src/
│       │   ├── background/
│       │   ├── content/
│       │   ├── popup/
│       │   ├── qr/
│       │   └── native/
│       │
│       ├── manifest.chrome.json
│       ├── manifest.edge.json
│       └── manifest.firefox.json
│
├── tests/
│   ├── Crypto.Tests/
│   ├── Totp.Tests/
│   ├── Vault.Tests/
│   ├── Backup.Tests/
│   ├── License.Tests/
│   └── BrowserHost.Tests/
│
├── docs/
│   ├── architecture/
│   ├── security/
│   ├── vault-format/
│   └── browser/
│
├── scripts/
│
├── README.md
├── LICENSE
└── SECURITY.md
```

------

# 8. Core 模块

Core 不应该依赖 WinUI。

例如：

```csharp
public interface IVaultService
{
    Task<Vault> CreateAsync(...);
    Task UnlockAsync(...);
    Task LockAsync();
    Task AddEntryAsync(...);
    Task RemoveEntryAsync(...);
}
```

UI 只是调用 Core。

禁止：

```text
WinUI → SQLite
```

必须：

```text
WinUI
  ↓
Core
  ↓
Vault
  ↓
SQLite
```

------

# 9. Vault 设计

Vault 是整个程序最重要的部分。

逻辑：

```text
Master Password
        ↓
Argon2id
        ↓
Key Encryption Key
        ↓
Decrypt Vault Key
        ↓
Vault Key
        ↓
AES-256-GCM
        ↓
Encrypted Data
```

------

# 10. Master Password

Master Password：

- 永不保存
- 不上传
- 不进入日志
- 不进入异常信息
- 不进入 telemetry
- 不进入 crash dump
- 不作为数据库字段

应用程序只能持有必要时间。

------

# 11. 密钥层级

推荐：

```text
Master Password
        │
        ▼
     Argon2id
        │
        ▼
      KEK
        │
        ▼
Encrypted Vault Key
        │
        ▼
     Vault Key
        │
        ▼
AES-256-GCM encrypted data
```

Vault Key 使用 CSPRNG 随机生成。

------

# 12. Argon2id

Argon2id 参数应该集中配置，不允许散落在代码中。

例如：

```text
Algorithm: Argon2id
Salt: 32 bytes
Memory: configurable
Iterations: configurable
Parallelism: configurable
Output: 32 bytes
```

最终参数应根据目标设备性能进行 benchmark 后确定，而不是随意复制一个网上数字。

数据库保存：

```text
KdfAlgorithm
KdfMemory
KdfIterations
KdfParallelism
Salt
```

------

# 13. AES-GCM

统一使用：

```text
AES-256-GCM
```

每次加密必须使用新的随机 nonce。

保存：

```text
Ciphertext
Nonce
AuthenticationTag
```

禁止：

```text
固定 Nonce
```

禁止：

```text
同 Key 重复使用 Nonce
```

------

# 14. TOTP 数据模型

```text
AuthenticatorEntry
```

包含：

```text
Id
Issuer
AccountName
Secret
Algorithm
Digits
Period
CreatedAt
UpdatedAt
Favorite
Icon
```

默认：

```text
Algorithm = SHA1
Digits = 6
Period = 30
```

支持：

```text
SHA1
SHA256
SHA512

6 digits
8 digits

30 seconds
60 seconds
```

------

# 15. otpauth URI

必须兼容：

```text
otpauth://totp/...
```

例如：

```text
otpauth://totp/GitHub:user@example.com
?secret=XXXX
&issuer=GitHub
&algorithm=SHA1
&digits=6
&period=30
```

解析后：

```text
OtpAuthUriParser
        ↓
AuthenticatorEntry
        ↓
Vault
```

必须验证：

- Scheme
- Type
- Secret
- Algorithm
- Digits
- Period
- Issuer
- Account

遇到非法 URI 必须拒绝。

------

# 16. QR Import

支持：

### 摄像头

```text
Camera
 ↓
QR Decoder
 ↓
otpauth://
```

### 图片

```text
Image
 ↓
QR Decoder
 ↓
otpauth://
```

### 浏览器

```text
Browser
 ↓
Extension
 ↓
QR Decoder
 ↓
otpauth://
```

------

# 17. 添加流程

```text
Add
 ↓
选择方式
 ├── Scan QR
 ├── Import Image
 ├── Paste URI
 └── Manual
        ↓
Validate
        ↓
Check Duplicate
        ↓
Check License Limit
        ↓
Encrypt
        ↓
Save
```

------

# 18. Free 限制

添加前：

```csharp
await entitlementService
    .EnsureCanAddEntryAsync(vault.EntryCount);
```

逻辑：

```text
Free
entryCount >= 10
       ↓
拒绝新增

Pro
       ↓
允许
```

注意：

**限制添加，不限制查看、编辑、导出、删除。**

------

# 19. 删除策略

删除数据后：

```text
Database record
     ↓
Deleted
```

不承诺操作系统层面的绝对物理擦除。

因为 SQLite/WAL/SSD 都可能存在历史数据。

安全目标是：

> 数据始终以加密形式存在。

而不是：

> 删除后保证 SSD 物理层不可恢复。

------

# 20. 自动锁定

默认：

```text
5 minutes
```

可设置：

```text
Immediately
1 minute
5 minutes
15 minutes
30 minutes
Never
```

但是：

```text
Never
```

应该给出安全提示。

------

# 21. Windows 锁屏

监听 Windows session lock：

```text
Windows Lock
     ↓
Vault.Lock()
```

用户回来后：

```text
Vault Locked
```

需要重新解锁。

------

# 22. Clipboard 安全

复制验证码：

```text
TOTP
 ↓
Clipboard
```

默认：

```text
30 seconds
```

然后：

```text
Clipboard.Clear()
```

如果期间用户已经复制其他内容：

**不要覆盖其他应用的新 Clipboard 内容。**

可以记录复制时的 Clipboard 内容 hash，用于判断是否仍然是自己的验证码。

------

# 23. 浏览器扩展

浏览器扩展负责：

```text
QR Detection
Native Messaging
OTP Request
Optional Auto Fill
```

不负责：

```text
Vault Storage
Master Password
Database
Crypto Key
```

------

# 24. 浏览器 QR 自动识别

Content Script：

```text
DOM
 ↓
<img>
<canvas>
<svg>
 ↓
QR Detection
 ↓
Decode
 ↓
otpauth://
```

发现后：

```text
Found 2FA QR
```

然后显示：

```text
GitHub
user@example.com

[Add to Secure Authenticator]
```

------

# 25. Native Messaging

架构：

```text
Browser Extension
       │
       ▼
Chrome / Edge Native Messaging
       │
       ▼
SecureAuthenticator.BrowserHost.exe
       │
       ▼
SecureAuthenticator.Core
```

BrowserHost 不应该自行实现 Vault。

它只是 IPC Bridge。

------

# 26. BrowserHost API

建议第一版只有：

```text
ping
get_status
add_otp
list_matching_entries
get_totp
```

例如：

```json
{
  "id": "request-id",
  "method": "get_totp",
  "entryId": "..."
}
```

返回：

```json
{
  "id": "request-id",
  "success": true,
  "code": "482913",
  "expiresIn": 18
}
```

------

# 27. 浏览器自动填充

Pro 可以支持：

```text
网页
 ↓
发现 2FA input
 ↓
Extension
 ↓
查询 Desktop Host
 ↓
找到匹配 Entry
 ↓
用户确认
 ↓
Fill
```

默认不要静默填写。

建议：

```text
[Fill Code]
```

而不是：

```text
打开页面 → 自动输入验证码
```

第一版本先做手动点击填充。

------

# 28. 浏览器权限

扩展必须遵循最小权限原则。

尽可能不要申请：

```text
所有网站永久访问
```

除非功能确实需要。

二维码识别可以考虑：

```text
用户点击扩展
        ↓
当前页面扫描
```

而不是持续扫描所有网页。

------

# 29. License 架构

客户端：

```text
LicenseClient
LicenseValidator
EntitlementService
```

服务器：

```text
Activation System
```

客户端只验证：

```text
License Token
```

------

# 30. License Token

建议：

```json
{
  "product": "secure-authenticator",
  "plan": "pro",
  "licenseId": "...",
  "installationId": "...",
  "entitlements": {
    "max_entries": -1,
    "browser_autofill": true
  },
  "issuedAt": "...",
  "expiresAt": null
}
```

服务器使用：

```text
Private Key
```

签名。

客户端内置：

```text
Public Key
```

验证。

------

# 31. 离线 License

激活后：

```text
Server
 ↓
Signed License
 ↓
Local License Store
```

之后：

```text
Offline
 ↓
Signature Verify
 ↓
Pro
```

不要求每次启动联网。

------

# 32. License 缓存

本地：

```text
license.dat
```

必须保护：

- License Token
- Installation ID
- Activation metadata

不过 License 本身不是 Vault Secret，因此不需要和 TOTP Secret 使用同一套密钥体系。

------

# 33. License 和 Vault 完全隔离

必须保持：

```text
License
   │
   └── Entitlement

Vault
   │
   └── TOTP Secret
```

禁止：

```text
License Server → Vault
License Server → Secret
License Server → OTP
```

------

# 34. Backup

备份格式：

```text
.sav
```

示例：

```text
SecureAuthenticator-Backup-2026-08-19.sav
```

文件：

```text
Header
 ↓
Version
 ↓
KDF Parameters
 ↓
Salt
 ↓
Nonce
 ↓
Ciphertext
 ↓
Authentication Tag
```

整个内容加密。

------

# 35. Backup Password

建议支持独立 Backup Password：

```text
Vault Password
```

与：

```text
Backup Password
```

可以不同。

恢复：

```text
.sav
 ↓
Backup Password
 ↓
Decrypt
 ↓
Validate
 ↓
Import
 ↓
Current Vault
```

------

# 36. Restore 安全

Restore 前：

```text
验证 Backup
 ↓
验证版本
 ↓
验证认证 Tag
 ↓
解密
 ↓
解析
 ↓
Schema Validation
```

全部成功以后才能修改当前 Vault。

禁止：

```text
边解析边写数据库
```

避免恶意备份文件破坏现有 Vault。

------

# 37. 导入冲突

如果发现：

```text
GitHub / user@example.com
```

已经存在：

显示：

```text
Existing entry found

[Replace]
[Keep Both]
[Cancel]
```

默认：

```text
Cancel
```

不要自动覆盖。

------

# 38. UI 设计

设计原则：

```text
Fluent
Minimal
Clean
Fast
No unnecessary animation
```

主窗口：

```text
┌─────────────────────────────────────────┐
│ 🔐 Secure Authenticator       🔍   ⚙   │
├─────────────────────────────────────────┤
│                                         │
│ Search                                  │
│ ┌─────────────────────────────────────┐ │
│ │ 🔍 Search                           │ │
│ └─────────────────────────────────────┘ │
│                                         │
│ GitHub                                  │
│ user@example.com                        │
│                                         │
│             482 913              18s    │
│                                         │
│ ─────────────────────────────────────── │
│                                         │
│ Microsoft                               │
│ user@example.com                        │
│                                         │
│             193 624              22s    │
│                                         │
│                                         │
│                              [+ Add]     │
└─────────────────────────────────────────┘
```

------

# 39. Entry Card

每个 Entry：

```text
Icon
Issuer
Account

OTP Code
Countdown
Copy Button
```

例如：

```text
┌───────────────────────────────────┐
│ 🟦 GitHub                         │
│    user@example.com               │
│                                   │
│       482 913              18s    │
│                                   │
│                    [Copy] [•••]   │
└───────────────────────────────────┘
```

------

# 40. 设置

第一版本设置只保留：

```text
Security
 ├── Auto Lock
 ├── Change Master Password
 └── Lock Now

Clipboard
 └── Clear after

Appearance
 ├── System
 ├── Light
 └── Dark

Browser
 ├── Chrome
 ├── Edge
 └── Firefox

License
 └── Activate Pro

Backup
 ├── Export
 └── Import
```

------

# 41. 不建议第一版加入的功能

暂时不要：

```text
Password Manager
Secure Notes
Cloud Sync
Team Sharing
Family Sharing
Web Vault
Mobile Sync
Password Generator
Credential Autofill
Credit Card Storage
```

这些都会显著扩大攻击面和开发量。

第一版：

> **只做好 TOTP。**

------

# 42. 日志

默认：

**绝不记录 Secret。**

禁止日志出现：

```text
Secret
OTP
Master Password
Backup Password
Decrypted Vault
```

允许：

```text
Application started
Vault unlocked
Vault locked
Backup exported
License activated
Browser connected
```

但也要避免把账号名、Issuer 等敏感元数据写入日志。

------

# 43. Crash Reporting

如果未来加入 crash reporting：

默认：

```text
OFF
```

如果用户主动开启：

必须：

```text
Strip Secrets
Strip Vault Data
Strip Password
Strip OTP
```

------

# 44. Telemetry

建议第一版：

> **无遥测。**

如果以后需要：

```text
Opt-in
```

而不是：

```text
Opt-out
```

------

# 45. 安全威胁模型

需要重点防御：

### Threat 1

攻击者拿到：

```text
vault.db
```

结果：

```text
无法获得 TOTP Secret
```

### Threat 2

攻击者拿到：

```text
.sav
```

结果：

```text
没有 Backup Password 无法恢复
```

### Threat 3

攻击者拿到：

```text
license.dat
```

结果：

```text
无法伪造 Pro License
```

### Threat 4

攻击者反编译客户端：

```text
无法获得 License Private Key
```

### Threat 5

恶意 Browser Extension：

不能：

```text
读取完整 Vault
```

### Threat 6

本地数据库注入：

不能：

```text
直接获得 Secret
```

------

# 46. 需要明确的安全边界

必须在 README 和 SECURITY.md 中说明：

> 如果攻击者已经完全控制用户操作系统，并能够在 Vault 解锁状态下读取当前进程内存，则无法保证 Secret 不被提取。

因此：

```text
Vault Locked
```

是重要安全状态。

------

# 47. 内存安全

解密后：

```text
Secret
```

只在必要时间存在。

尽量：

```text
SecureString / byte[]
```

并在使用完成后清理。

不过必须注意：

> .NET 托管字符串无法保证可靠物理擦除。

因此密码学层尽可能使用：

```text
byte[]
```

而不是长期保存：

```text
string
```

------

# 48. 测试要求

## Crypto

测试：

```text
Encrypt → Decrypt
Wrong Password
Wrong Tag
Wrong Nonce
Corrupted Ciphertext
```

## TOTP

使用 RFC 6238 官方测试向量。

## Backup

测试：

```text
Export → Import
Wrong Password
Corrupt File
Old Version
Unknown Version
```

## License

测试：

```text
Valid
Expired
Invalid Signature
Wrong Product
Wrong Installation
Free
Pro
```

## Vault

测试：

```text
Create
Unlock
Lock
Add
Edit
Delete
Search
Limit
```

------

# 49. Free Limit 测试

必须有：

```text
Add 1
...
Add 10
```

成功。

然后：

```text
Add 11
```

失败：

```text
FreeLimitReachedException
```

激活 Pro：

```text
Add 11
Add 100
Add 1000
```

均允许。

------

# 50. 浏览器测试

必须测试：

```text
Chrome
Edge
Firefox
```

测试：

```text
QR Detection
otpauth Parsing
Native Messaging
Add
Get TOTP
Fill
Disconnect
Locked Vault
```

------

# 51. Vault Locked 时浏览器请求

浏览器请求：

```text
get_totp
```

如果 Vault Locked：

```json
{
  "success": false,
  "error": "VAULT_LOCKED"
}
```

然后浏览器提示：

```text
Secure Authenticator is locked.

[Open Secure Authenticator]
```

**不能要求浏览器扩展输入 Master Password。**

------

# 52. 开源仓库

建议：

```text
GitHub
└── secure-authenticator
```

README 包含：

```text
Features
Architecture
Security
Installation
Build
Development
License
Privacy
```

另外：

```text
SECURITY.md
```

提供安全漏洞报告方式。

------

# 53. CI/CD

GitHub Actions：

```text
Pull Request
      ↓
Restore
      ↓
Build
      ↓
Unit Test
      ↓
Static Analysis
      ↓
Package
```

Release：

```text
Git Tag
 ↓
Build Windows
 ↓
Build Browser Extension
 ↓
Sign
 ↓
Create Release
```

------

# 54. Windows 发布

建议最终支持：

```text
MSIX
```

同时可以考虑：

```text
Standalone Installer
```

Release：

```text
SecureAuthenticator-x64.msix
```

后续再考虑：

```text
ARM64
```

------

# 55. 代码签名

正式发行必须考虑：

```text
Windows Code Signing Certificate
```

否则用户第一次运行很容易遇到 SmartScreen 警告。

------

# 56. 浏览器扩展发布

Chrome：

```text
Chrome Web Store
```

Edge：

```text
Microsoft Edge Add-ons
```

Firefox：

```text
Firefox Add-ons
```

三个版本尽可能共用 TypeScript 代码。

------

# 57. 开发阶段

建议严格分阶段。

## Phase 1 — Foundation

```text
.NET Solution
Core
Crypto
Models
Tests
```

------

## Phase 2 — Vault

```text
Master Password
Argon2id
Vault Key
AES-GCM
SQLite
Lock/Unlock
```

------

## Phase 3 — TOTP

```text
TOTP
HOTP
otpauth
QR Import
Manual Entry
```

------

## Phase 4 — WinUI

```text
Main Window
Entry List
Add
Edit
Delete
Search
Copy
Settings
```

------

## Phase 5 — Backup

```text
Encrypted Export
Encrypted Import
Migration
Versioning
```

------

## Phase 6 — License

```text
Activation API
License Token
Signature Verification
Free Limit
Pro Unlimited
Offline License
```

------

## Phase 7 — Browser

```text
Extension
QR Detection
Native Messaging
Add Entry
Get TOTP
```

------

## Phase 8 — Pro Features

```text
Auto Fill
Browser Integration
Advanced Permissions
```

------

## Phase 9 — Security Audit

```text
Threat Model
Crypto Review
Dependency Audit
Fuzzing
Backup Fuzzing
URI Parser Fuzzing
```

------

# 58. MVP 最终功能

第一版发布时，只需要：

```text
✅ WinUI 3
✅ Windows
✅ Master Password
✅ Argon2id
✅ AES-256-GCM
✅ SQLite
✅ TOTP
✅ QR Import
✅ otpauth
✅ Search
✅ Copy
✅ Auto Lock
✅ Encrypted Backup
✅ Restore
✅ Free 10 entries
✅ Pro unlimited
✅ Activation System
```

浏览器：

```text
✅ Chrome
✅ Edge
✅ QR Detection
✅ Native Messaging
✅ Add to Vault
```

先不要：

```text
❌ Cloud Sync
❌ Password Manager
❌ Mobile
❌ Linux
❌ macOS
```

------

# 59. 第二阶段

加入：

```text
HOTP
Browser Auto Fill
Firefox
Windows Hello
Multiple Vault
Recovery Key
Better QR detection
```

------

# 60. 第三阶段

再考虑：

```text
Android
iOS
macOS
Linux
```

届时 Core / Crypto / TOTP / Vault 绝大部分可以复用。

------

# 61. 与现有 Activation System 的具体结合

你的现有激活系统新增：

```text
Product
└── Secure Authenticator
```

Plans：

```text
Free
├── max_entries = 10
├── browser_qr = true
└── browser_fill = false

Pro
├── max_entries = -1
├── browser_qr = true
└── browser_fill = true
```

客户端：

```text
EntitlementService
```

统一判断：

```csharp
HasFeature("browser.qr");
HasFeature("browser.autofill");
GetLimit("vault.max_entries");
```

这样以后你甚至可以继续增加：

```text
Pro Plus
Enterprise
```

而不用修改核心 Vault。

------

# 62. 最重要的产品规则

整个项目应该始终遵守：

```text
┌─────────────────────────────────────────┐
│                                         │
│          USER DATA                       │
│                                         │
│  TOTP Secret                            │
│  Vault                                  │
│  Master Password                        │
│  Backup                                 │
│                                         │
│       NEVER LEAVE LOCAL DEVICE          │
│                                         │
└─────────────────────────────────────────┘

                    ║

                    ║ License only

                    ▼

┌─────────────────────────────────────────┐
│         ACTIVATION SERVER               │
│                                         │
│  License                                │
│  Product                                │
│  Plan                                   │
│  Entitlement                            │
│  Activation                             │
│                                         │
└─────────────────────────────────────────┘
```

这应该成为整个项目最重要的架构约束。

------

# 63. 推荐的最终产品架构

最终：

```text
                         Secure Authenticator
                                  │
             ┌────────────────────┼────────────────────┐
             │                    │                    │
             ▼                    ▼                    ▼
          WinUI 3              Browser             Future
             │                 Extension           Clients
             │                    │
             └────────────┬───────┘
                          ▼
                    Shared Core
                          │
          ┌───────────────┼────────────────┐
          │               │                │
          ▼               ▼                ▼
        TOTP            Vault             License
          │               │                │
          │               ▼                ▼
          │          Crypto Engine    Activation API
          │               │
          │               ▼
          │            SQLite
          │
          ▼
       OTP Code
```

------

# 64. 最终开发原则

整个项目开发过程中，AI 编程助手必须遵守：

1. **不得把 TOTP Secret 上传到服务器。**
2. **不得把 Master Password 写入磁盘。**
3. **不得在日志中输出 Secret。**
4. **不得在日志中输出 OTP。**
5. **不得把 License Private Key 放入客户端。**
6. **不得让浏览器扩展直接访问 Vault。**
7. **不得让浏览器扩展保存 Master Key。**
8. **不得使用自创密码算法。**
9. **所有敏感数据必须加密存储。**
10. **Vault 锁定后必须释放解密密钥。**
11. **导出文件必须独立加密。**
12. **导入文件必须先完整验证，再写入数据库。**
13. **Free 限制只能影响数量，不得破坏安全功能。**
14. **离线状态下已激活 Pro 仍然能够正常使用。**
15. **License 验证失败不能导致用户无法访问自己的 Free Vault。**
16. **License Server 永远不能接触用户 Vault。**
17. **默认不开启遥测。**
18. **浏览器扩展采用最小权限原则。**
19. **所有 Crypto、Vault、TOTP、License 核心逻辑必须有单元测试。**
20. **UI 不得直接访问数据库。**

------

## 65. 第一阶段实际开发顺序

我建议你接下来不要直接让 AI：

> “帮我写一个 WinUI 3 2FA 软件。”

而应该严格按这个顺序开发：

```text
01
建立 SecureAuthenticator.slnx
        ↓
02
建立 Core / Crypto / Totp / Vault / Tests
        ↓
03
设计 Vault Format v1
        ↓
04
实现 Argon2id
        ↓
05
实现 Vault Key
        ↓
06
实现 AES-256-GCM
        ↓
07
实现 SQLite Repository
        ↓
08
实现 Create / Unlock / Lock
        ↓
09
实现 RFC 6238 TOTP
        ↓
10
实现 otpauth:// Parser
        ↓
11
实现 QR Import
        ↓
12
实现 Free 10 Entry Limit
        ↓
13
实现 License Entitlement
        ↓
14
实现 WinUI 3
        ↓
15
实现 Encrypted Backup
        ↓
16
实现 Browser Extension
        ↓
17
实现 Native Messaging
        ↓
18
实现 Browser QR Detection
        ↓
19
实现 Browser TOTP
        ↓
20
实现 Pro Auto Fill
        ↓
21
Security Audit
        ↓
22
Release
```

**这个顺序非常重要。**

尤其不要先做漂亮 UI，再补 Crypto/Vault/License。对于这种安全软件，应该是：

> **数据模型 → 密钥架构 → 加密 → Vault → 业务逻辑 → License → UI → 浏览器集成**

------

### 建议的项目第一批文档

最终仓库可以形成：

```text
docs/
├── 01-product-requirements.md
├── 02-architecture.md
├── 03-security-model.md
├── 04-crypto-design.md
├── 05-vault-format-v1.md
├── 06-database-schema.md
├── 07-totp-design.md
├── 08-backup-format-v1.md
├── 09-license-integration.md
├── 10-browser-extension.md
├── 11-native-messaging.md
├── 12-ui-design.md
├── 13-testing.md
├── 14-build-and-release.md
└── 15-development-roadmap.md
```

这样后面无论使用 **Claude Code、Codex、Gemini、Cursor 还是其他 AI 编程助手**，都可以把这些文档作为项目约束，而不是每次重新解释整个系统。

**尤其建议下一步先把 `04-crypto-design.md`、`05-vault-format-v1.md`、`06-database-schema.md` 和 `09-license-integration.md` 四份文档做成正式的“不可随意修改”的基础规范。**这四部分一旦定下来，后面的 C# / WinUI 3 开发就会稳定很多。