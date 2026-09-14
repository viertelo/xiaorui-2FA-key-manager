# 重构与开发指南

## 2026-09-14 审查结论

仓库中存在两个应用：历史 WinUINotes 教程，以及文档要求的 SecureAuthenticator。后者的原型已有 WinUI 和部分业务模块，但以下问题阻碍实际使用：

1. .slnx 将 UI 映射到 x86，项目 RID 却由运行机器动态决定；.NET 10 混用旧 Windows App SDK 1.5。
2. 启动异常被统一标记 Handled 并写入开发者绝对路径；窗口残留调试标语，故障被隐藏。
3. TOTP 固定 SHA1／6 位／30 秒，URI 解析忽略其它参数，Base32 对非法尾部缺少校验。
4. UI 持有 Vault 原始密钥；锁定后数据库增删改查仍能执行；Free 限制只存在于页面中。
5. 服务名称、账号明文落盘，换密码重加密所有 Secret，缺少统一密钥层级。
6. Backup 只有空类；License 使用硬编码测试密钥；BrowserHost 创建独立 Vault，无法访问桌面解锁状态。
7. 缺少可靠构建／发布说明和回归测试；原有 SQLite 原生依赖有 NuGet 漏洞警告。

## 当前结构

| 项目 | 职责 |
| --- | --- |
| Core | 账号模型、业务接口、Native Messaging 有界帧协议 |
| Crypto | Argon2id 与 AES-GCM，临时字节数组尽力清零 |
| Totp | RFC 6238、Base32、严格 URI 参数校验 |
| Vault | SQLite、随机 Vault 密钥、密码包装、事务、迁移、Free 限额 |
| Backup | 独立密码加密、格式验证、先全部解密验证再交给 Vault 合并 |
| WinUI | XAML 窗口、可观察账号行、文件选择、二维码、锁屏、剪贴板、IPC |
| BrowserHost | stdin/stdout 帧与同用户命名管道桥接，不访问 Vault |
| License | 暂不参与 UI，兼容占位实现始终返回 Free |
| Tests | 可执行回归测试，不启动桌面、不接触真实数据库 |

桌面列表采用 CommunityToolkit.Mvvm 的 ObservableObject 和生成属性；窗口级文件选择器、ContentDialog 与 Windows 生命周期由 MainWindow 协调。业务校验与数据库处理独立于 UI。未来界面变复杂时可继续拆分页面和命令，而不改变 Vault 接口。

## 版本与运行方式

固定 .NET 10 SDK feature band（global.json 允许更新补丁／feature band），Windows App SDK 1.8.260804001、Microsoft.Data.Sqlite 10.0.9、SQLitePCLRaw.bundle_e_sqlite3 2.1.13、ZXing.Net 0.16.11。

采用 x64、非 MSIX、自包含发布。EnableMsixTooling 同时保留：资源生成及发布链需要它，并不意味着当前生成 MSIX。实际运行检查发现关闭该选项时 dotnet publish 遗漏应用 PRI／XBF，故已恢复。

不要将旧 publish_output 内 DLL 覆盖到新发布目录。生产目录不得混用不同版本的 XAML 与 Windows App SDK DLL。

## 功能约定

- 主密码新建／变更至少 12 个字符；旧库解锁接受原密码。
- Free 限制在 Vault 新增和整批导入中执行；不限制已有超额账号读取、编辑、删除或导出。
- 冲突规则：服务名和账号不区分大小写相同时拒绝导入；当前版本采用取消策略，不提供自动覆盖。
- 改密码生成新的随机 Vault 密钥，并在同一事务中重新加密账号集合。
- 自动锁定统计 Windows 会话内的系统空闲时间，默认 5 分钟，可设 1／5／15／30／从不。锁屏和系统挂起始终锁定。
- 剪贴板用 Windows 序列号标识所有权；清除前确认没有新的复制操作。禁止进入剪贴板历史与跨设备漫游。
- 界面退出／锁定清空账号行、验证码与密钥引用。Windows 锁定期间异步 KDF 完成也不能重新打开保险库。
- UI 只显示可理解的业务错误；I/O 或未知异常显示通用错误，不写原始账号／密码／URI 日志。
- 同一 Windows 会话内同一用户只允许一个桌面实例，和命名管道边界保持一致。

## 测试

运行 scripts/Build.ps1。109 项检查覆盖：

- RFC 6238 三种 HMAC 算法的 18 个官方向量、位数与周期边界。
- 非法 URI、重复参数、非法 Base32 长度／尾部位。
- Argon2 派生、AES-GCM 随机 nonce、认证失败与清零。
- Vault 增删改、锁定拒绝、密码变更、磁盘不出现明文账号。
- Free 第 10／11 个账号边界、批量导入冲突／超限原子性。
- 备份独立密码、错误密码、未知版本、损坏密文和另一数据库恢复。
- 旧表迁移、错误密码不迁移、迁移后重开及旧明文字段移除。
- 异步解锁期间锁定、Native Messaging 分段读取／截断／超长帧。

测试仅使用系统临时目录内的随机专属目录，结束时清理。不要用真实 TOTP 密钥作测试数据。

已验证发布程序首屏实际显示，以及 Native Host 到桌面的状态查询、锁定拒绝和禁止批量取码。已用相同合成二维码验证桌面 ZXing 与浏览器内置 jsQR 解码。其余完整界面流程与跨浏览器安装验收需要另行检查。测试向量通过不等于已完成独立密码学审计。

## 后续开发

根据用户本次确认，激活暂不接入。之后需提供 Activation System 的接口、产品 ID、签名算法、公钥、安装标识约定和 token 示例；服务端私钥不应进入本仓库。

其余未完成项：摄像头 QR、签名 MSIX、完整浏览器交互矩阵、浏览器匹配／取码／用户确认填充、密码学独立审计和 KDF 多设备性能基线。不要对外宣称这些已经完成。

## 绿色版交付
v0.2.0 新增 portable.mode 与 AppPaths；数据库和设置跟随程序 Data 目录。新增普通路径、绿色路径和迁移目录三项测试。Package-Portable.ps1 用独立 staging 发布，检查 ZIP 必要资源、排除用户数据并生成 SHA-256。GitHub Actions 自动提供绿色 ZIP 构建产物。

## v0.2.1
新增 CSV/TSV 和旧 Xiaorui 备份导入、严格 JSON 校验、有界文件读取、通知自动关闭、设置页数据路径；改密码轮换数据密钥。参见 [导入说明](IMPORT.md) 与 [安全复核](SECURITY-REVIEW-2026-09-14.md)。