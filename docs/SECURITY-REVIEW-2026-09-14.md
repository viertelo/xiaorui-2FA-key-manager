# 2026-09-14 安全复核

范围：当前 SecureAuthenticator 的导入、加密存储、改密码和桌面 IPC；同时只读检查用户提供的 xiaorui-2FA-key-managerv2 备份实现、存储仓储、Electron 安全配置与依赖锁文件。本次并非独立渗透测试或所有平台的完整审计。

用户提供的 .sav 仅检查外层结构，没有解密真实备份。兼容性测试由旧项目原始 TypeScript createEncryptedBackup 生成虚构账号备份，再交给 C# 解密、导入新库并重新解锁。真实附件、密码与密钥未进入源码或发布包。

## 新版已修复

- 改主密码同步生成新随机数据密钥，在同一事务中重写 Header 和 Payload。捕获旧 Header 并知道旧密码的人，不能因此解密此次轮换后的数据；回归验证旧数据密钥解密新 Payload 失败。轮换无法撤回过去的备份。
- 严格拒绝重复 JSON 字段、缺失版本、超深嵌套和异常 KDF 参数；CSV 有界读取、格式校验、错误不回显字段值。
- 解密后重新校验账号，失败不提交；尽力清空临时字节和对象中的密钥引用，不承诺托管字符串的物理擦除。
- 桌面实例互斥与同用户 IPC 对齐，避免两个不同数据目录的窗口同时争用同一管道；监听失败增加退避；超时请求取消对应添加对话框。
- 设置页显示当前数据库绝对路径；成功提示约 4 秒、错误提示约 8 秒自动关闭，锁定时清除旧提示。

NuGet 的包含传递依赖漏洞查询未返回已知漏洞。此结果只代表查询时公告库中匹配的 NuGet 依赖，不覆盖手工内置脚本、操作系统及所有未知漏洞。

## 旧项目待改进（本次未修改该仓库）

1. **离线猜测风险**：packages/core/src/crypto/kdf.ts 默认 16 MiB / 2 次 / 1 并行；BackupService.ts 和桌面页面允许 6 字符密码。加密算法正确也无法弥补弱密码。作为比较，[OWASP 密码存储指引](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html)推荐 Argon2id 至少 19 MiB / 2 次 / 1 并行的基线。建议提高新密码门槛与 KDF，并配套旧库迁移。
2. **依赖公告**：bun audit --json 查到 3 个包共 5 条 high 公告。extract-zip 2.0.1（Electron 下载/安装链）、image-size 1.2.1（Metro）、js-yaml 4.3.1（Expo/Electron builder）。已确认锁文件存在这些版本；未证明这些漏洞能通过账号导入界面直接利用。应更新兼容的上游工具链并重做构建测试，不能据此直接宣称账号已泄露。
3. **元数据可见**：repositories/index.ts 将保险库名称、时间、条目数量、收藏和排序等元数据独立保存。账号载荷使用密文，但并非整个数据库的每一字段都加密。Electron 的持久化分区位于用户应用数据目录；原项目文档给出的目录是 %APPDATA%/Xiaorui 2FA Security Vault/Partitions/xiaorui_vault/。不同平台及旧安装名称可能不同。
4. **删除和内存承诺过强**：旧 SECURITY.md 称删除目录可保证物理抹除、不可恢复，这不成立。SSD、文件系统快照、备份、交换文件及进程转储都可能保留副本。JS 字符串和 CryptoKey 也不能凭清零一个 Uint8Array 就保证全部副本被清除。

依赖公告：
- [extract-zip 路径穿越](https://github.com/advisories/GHSA-jmr9-qjv8-65gv)、[符号链接任意文件写入](https://github.com/advisories/GHSA-7pqw-9j4j-h8q3)
- [image-size ICNS](https://github.com/advisories/GHSA-w3rx-r6r6-pgpr)、[JXL/HEIF](https://github.com/advisories/GHSA-5p2g-fcmc-qvqq)
- [js-yaml CPU 消耗](https://github.com/advisories/GHSA-2883-xcg3-v3hh)：4.x 分支修复版本为 4.3.2。升级需验证锁文件实际解析版本。

观察到旧 Electron 主进程关闭 nodeIntegration，开启 contextIsolation，拒绝新窗口与跨源导航，使用本地 CSP；这些是正向控制，不能抵消上述风险，也不能替代完整审计。

## 新版数据究竟放在哪里、能否被解密

绿色版：可执行文件旁 Data/vault.db；普通版：%LOCALAPPDATA%/SecureAuthenticator/vault.db。设置页显示实际路径；开发环境变量 SECUREAUTHENTICATOR_VAULT_PATH 可覆盖数据库位置。settings.json 仅存主题和自动锁定时长，不加密。

数据库是普通 SQLite 容器，Header、文件大小和结构可见；账号、服务、TOTP 密钥和参数位于 AES-256-GCM 加密的 Payload 中。主密码不保存。密码正确时必须在内存中解密才能生成验证码；拿到文件的人仍可离线猜密码。强密码与当前 KDF 增加猜测成本，不等于绝对无法解密。

已控制当前 Windows 用户、管理员、调试器、恶意输入法或读取已解锁进程内存的攻击者超出本地加密的保护能力。剪贴板清理、锁屏和文件加密不能替代可信终端。旧备份仍受旧密码保护，改主密码不会改变已有副本。回滚整个旧数据库无法由当前格式自动发现。

## 验证

109 项回归检查通过，包含 RFC 6238、AES-GCM 篡改拒绝、密码轮换、数据库无账号明文、CSV 方言、旧 TypeScript 备份互通、编码与体积限制、事务原子性及本地帧协议。发布前重新执行 Release 构建、回归和 ZIP 完整性校验。界面倒计时通过代码路径审查，尚未完成全流程人工点击验收。
