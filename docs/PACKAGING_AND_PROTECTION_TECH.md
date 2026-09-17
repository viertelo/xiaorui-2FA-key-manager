# Secure Authenticator 软件防护与安装包打包技术规范

本文档为 `Secure Authenticator`（基于 WinUI 3 与 .NET 10 的现代化两步验证管理器）的完整打包、加壳与发布工程技术白皮书。详细阐述了应用程序发布、Themida 深度代码虚拟化加壳、Inno Setup 6 安装包构建以及机密数据隔离管理的技术实现。

---

## 目录
1. [系统整体架构与发布模型](#一系统整体架构与发布模型)
2. [Themida 深度加壳与高防护系数原理](#二themida-深度加壳与高防护系数原理)
3. [Inno Setup 6 现代化安装包工程化设计](#三inno-setup-6-现代化安装包工程化设计)
4. [机密数据隔离与防泄密机制（Zero-Leak Policy）](#四机密数据隔离与防泄密机制zero-leak-policy)
5. [终端全流程自动化操作指南](#五终端全流程自动化操作指南)
6. [产物校验与故障排查矩阵](#六产物校验与故障排查矩阵)

---

## 一、系统整体架构与发布模型

### 1.1 双进程架构设计
`SecureAuthenticator` 采用双进程协同架构：
1. **主界面进程（UI Client）**：
   - 对应工程：`src/SecureAuthenticator.WinUI`
   - 运行时：.NET 10（`net10.0-windows10.0.26100.0`），WinUI 3 / Windows App SDK 1.8。
   - 二进制产物：`SecureAuthenticator.WinUI.exe`（原生 64 位 PE AppHost 引导器）与 `SecureAuthenticator.WinUI.dll`（托管 UI 实现）。
2. **浏览器原生扩展通信进程（Native Messaging Host）**：
   - 对应工程：`src/SecureAuthenticator.BrowserHost`
   - 负责与 Chrome、Edge、Firefox 扩展进行标准 I/O 原生消息通信。
   - 二进制产物：`BrowserHost/SecureAuthenticator.BrowserHost.exe`。

### 1.2 独立发布模型（Self-Contained Deployment）
为保证软件在任意 Windows 10/11 计算机上“开箱即用”，无需用户预先安装 .NET 运行时或 Windows App SDK 框架，项目采用独立部署：
```powershell
dotnet publish src/SecureAuthenticator.WinUI/SecureAuthenticator.WinUI.csproj `
    -c Release -r win-x64 --self-contained true `
    -p:DebugType=None -p:GenerateResourcePriorities=false
```
- **依赖整合**：内置 CoreCLR、Windows App Runtime Bootstrap 与 XAML 控件库。
- **剥离调试信息**：设置 `-p:DebugType=None`，不生成任何 `.pdb` 符号文件，防止内部符号、类名与函数地址泄漏。

### 1.3 数据存储环境自适应（隔离策略）
程序通过核心层 `AppPaths.cs` 实现安装版与便携版的自动环境隔离：
```csharp
File.Exists(Path.Combine(applicationDirectory, "portable.mode"))
    ? Path.Combine(Path.GetFullPath(applicationDirectory), "Data")
    : Path.Combine(localAppDataDirectory, "SecureAuthenticator");
```
- **安装版模式（默认）**：程序安装至受 UAC 保护的 `C:\Program Files` 目录，无 `portable.mode` 标记文件。用户数据与设置安全存储于 `%LOCALAPPDATA%\SecureAuthenticator`，完美兼容多用户隔离与受限账户运行权限。
- **升级安全**：软件覆盖升级或重新安装时，安装包绝不触碰 `%LOCALAPPDATA%` 中的用户数据库，数据零风险保留。

---

## 二、Themida 深度加壳与高防护系数原理

项目集成 Oreans Technologies 的企业级原生防护软件 **Themida**（SecureEngine 技术），对编译生成的原生入口引导程序实施高强度安全加固。

### 2.1 保护切入点与原理
在现代 .NET 独立应用中，`SecureAuthenticator.WinUI.exe` 是一个原生的 64 位 PE 启动壳（AppHost），其职责是初始化运行时环境、校验宿主完整性并调用 `hostfxr.dll` 加载核心模块。
通过 Themida 保护原生 AppHost，可以：
1. 在进程初始化最早期注入 SecureEngine 安全守护，接管进程环境。
2. 阻止任何第三方调试器、注入工具或内存读取工具在 CoreCLR 启动前附加或分析。
3. 对入口点进行深度指令级虚拟化混淆，彻底抹除入口特征。

### 2.2 “最高加密防护系数”策略矩阵

| 防护维度 | 技术实现原理 | 安全收益 |
| :--- | :--- | :--- |
| **多架构虚拟机技术（Multi-VM）** | 将原始 x86_64 机器码编译为专有的私有 RISC 伪指令，由随机生成的虚拟 CPU 解释执行（启用 `TIGER`、`FISH`、`PUMA`、`LION` 四大架构）。 | 静态反编译器（如 IDA Pro、Ghidra）输出不可读的乱码，逆向人员无法通用分析。 |
| **架构实例随机化（Instances > 1）** | 设置虚拟机实例副本数为 2~3，每次保护均生成不同的虚拟寄存器映射、指令调度表和 Opcode 编码。 | 彻底瓦解特征码匹配与自动化逆向脚本，每次生成的保护二进制均具有唯一性。 |
| **深度反调试（Anti-Debugger）** | 结合主动检测（PEB 标志、Hardware Breakpoints、Timing Checks）与被动拦截（API 挂钩防护、内核调试器检测）。 | 阻断 x64dbg、Cheat Engine、WinDbg 等常见动态分析工具附加与跟踪。 |
| **内存保护与反转储（Memory Guard & Anti-Dump）** | 内存页面属性实时动态置换，监测内存读取请求，阻止对已解密代码段的非法读取与内存转储。 | 免疫 Scylla 等内存 Dump 工具，攻击者无法从内存还原干净的 PE 映像。 |
| **入口点深度混淆（Entry Point Obfuscation）** | 将 PE 头部的真实入口地址指向 SecureEngine 混淆外壳，原始入口跳转被拆分为多个虚拟机代码片段。 | 隐藏真实入口点，使自动化脱壳工具无法定位 OEP（Original Entry Point）。 |
| **代码与文件防篡改（Anti-Patching）** | 运行中持续执行跨内存与磁盘的哈希校验，发现内存挂钩或文件字节修改立即熔断退出。 | 防止破解补丁注入或字节级跳转爆破（如将权限校验跳转 nop 掉）。 |
| **高强度数据加密（High Compression & Encryption）** | 采用专有高阶对称流密码算法对非执行资源与代码块实施多层加密封包。 | 静态 Hex 搜索无法提取文本、配置或内嵌资源。 |

### 2.3 终端命令行交互规范
Themida 命令行防护机制严格遵守以下参数模式：
```cmd
Themida.exe /protect <ProjectFile.tmd> /inputfile <Target.exe> /outputfile <Protected.exe> /shareconsole /q
```
- `/shareconsole`：让 Themida 继承调用终端的标准输出/错误句柄，实现控制台静默集成。
- `/q`：安静模式，抑制图形弹窗与额外控制台刷新。
- **返回码校验**：
  - `0`：加壳成功。
  - `1`：工程文件不存在或已损坏。
  - `2`：目标输入文件无法打开或被占用。
  - `3`：目标文件已处于加壳状态。
  - `5`：SecureEngine 内部加壳致命异常。

---

## 三、Inno Setup 6 现代化安装包工程化设计

安装包制作脚本位于 [`SecureAuthenticator/scripts/installer.iss`](file:///c:/XMWJJ/windows-topic-specific-samples-winui-3-tutorials-winui-notes/SecureAuthenticator/scripts/installer.iss)，基于 **Inno Setup 6.7.3** 引擎开发。

### 3.1 极限压缩工程实现
- **压缩算法**：`lzma2/ultra64`，启用 `SolidCompression=yes`（固实压缩）与 `LZMAUseSeparateProcess=yes`（多核独立压缩进程）。
- **空间优化效果**：
  - 未压缩原始发布包体积：约 **270 MB**。
  - Inno Setup 固实压缩后安装包体积：约 **82.8 MB**（压缩率达 **69.3%**）。

### 3.2 安装向导与系统集成
1. **安装权限弹性适应**：
   - 配置 `PrivilegesRequired=lowest` 与 `PrivilegesRequiredOverridesAllowed=dialog`。
   - 普通用户可在无管理员权限下安装到当前用户目录，企业环境亦可提权安装到全机 `Program Files`。
2. **快捷方式与图标资源**：
   - 嵌入高分辨率矢量转换图标 [`AppIcon.ico`](file:///c:/XMWJJ/windows-topic-specific-samples-winui-3-tutorials-winui-notes/SecureAuthenticator/src/SecureAuthenticator.WinUI/Assets/AppIcon.ico)。
   - 自动生成桌面快捷方式与开始菜单程序组，支持可选创建。
3. **标准化卸载生命周期**：
   - 生成由 Windows 统一管理的 `unins000.exe`，正确注册于 Windows 11 设置“已安装应用”与控制面板“程序和功能”。
   - 卸载时智能清理应用安装目录、子模块及无残留空目录，同时不删除用户的个人保险库数据。
4. **浏览器扩展通信注册集成**：
   - 安装向导包含可选任务“注册浏览器扩展通信（Register Native Messaging）”，安装完毕可静默执行配置脚本。

---

## 四、机密数据隔离与防泄密机制（Zero-Leak Policy）

为防止将开发者本地敏感信息（如本地用户名、专用磁盘路径、加密软件存放目录、签名证书密钥等）意外提交至 GitHub 等公开版本库，项目建立了严格的机密隔离机制。

### 4.1 敏感信息定义与脱敏映射表

| 敏感信息类别 | 生产/公开文档规范 | 真实本地数据示例（严禁外传） |
| :--- | :--- | :--- |
| **加壳工具安装路径** | `<THEMIDA_INSTALL_DIR>\Themida.exe` | 包含哈希或内部特征的安装目录（如 `D:\Security\Themida\...`） |
| **工程配置模板文件** | `<PROJECT_ROOT>\SecureAuthenticator.tmd` | 本机保存的包含自定义密钥种子的 `.tmd` 文件 |
| **签名证书私钥** | `<PATH_TO_YOUR_PFX_FILE>` | 开发者或企业代码签名证书（`*.pfx`、`*.p12`） |
| **证书私钥密码** | `<YOUR_CERTIFICATE_PASSWORD>` | 证书保护密码 |
| **本机绝对目录路径** | `<WORKSPACE_DIR>` | 本机盘符及私人文件夹名称 |

### 4.2 双层配置文件架构
1. **公开模板文件（纳入 Git 版本控制）**：
   - 文件名：[`build.secrets.example.json`](file:///c:/XMWJJ/windows-topic-specific-samples-winui-3-tutorials-winui-notes/build.secrets.example.json)
   - 内容只包含标准 JSON Schema 与通用占位符，可安全公开。
2. **私密配置文件（本地独占，严格禁止上传）**：
   - 文件名：`build.secrets.local.json`
   - 开发者将模板复制后填入本机的绝对路径。
   - 自动化终端打包脚本会自动读取该文件中的路径，无需在控制台输入或在脚本代码中硬编码任何私密数据。

### 4.3 `.gitignore` 规则级防御
项目根目录 `.gitignore` 已配置全方位的模式防御：
```gitignore
# 机密数据与本地构建密钥
*.secrets.local.*
*secrets.local.json
build.secrets.local.json
*.local.json
*.local.md
*.tmd
*.tm
*.pfx
*.p12
*.snk
*.key
```
- **自动化验证**：通过 `git check-ignore -v build.secrets.local.json` 校验，确保文件被 Git 引擎 100% 阻断，彻底消除泄漏风险。

---

## 五、终端全流程自动化操作指南

所有打包逻辑由 PowerShell 脚本 [`Package-ProtectedInstaller.ps1`](file:///c:/XMWJJ/windows-topic-specific-samples-winui-3-tutorials-winui-notes/SecureAuthenticator/scripts/Package-ProtectedInstaller.ps1) 驱动。

### 5.1 首次环境准备（仅需一次）
1. **配置本地私密配置文件**：
   复制模板并创建本地私密文件：
   ```powershell
   Copy-Item build.secrets.example.json build.secrets.local.json
   ```
   用文本编辑器打开 `build.secrets.local.json`，将 `<THEMIDA_INSTALL_DIR>` 替换为您电脑上的实际 Themida 安装目录（例如 `"C:\\Path\\To\\Themida.exe"`）。
2. **生成一次性 Themida 高防工程模板**：
   运行以下命令调出 Themida 界面：
   ```powershell
   pwsh -File ./SecureAuthenticator/scripts/Package-ProtectedInstaller.ps1 -OpenThemidaGui -SkipTests
   ```
   按照 [第二节](#二themida-深度加壳与高防护系数原理) 的指引，在界面中开启虚拟机多架构（TIGER/FISH等）、反调试、内存防护与入口混淆，点击 **Save Project** 保存至：
   `SecureAuthenticator\SecureAuthenticator.tmd`

---

### 5.2 日常终端打包命令

#### 场景 1：标准全流程构建（推荐发布使用）
执行 120 项单元测试 -> 编译发布 -> Themida 加壳 -> Inno Setup 编译 -> SHA256 校验：
```powershell
pwsh -File ./SecureAuthenticator/scripts/Package-ProtectedInstaller.ps1
```

#### 场景 2：跳过测试加速出包
适用于已经完成逻辑测试、仅需重新打包安装包的场景：
```powershell
pwsh -File ./SecureAuthenticator/scripts/Package-ProtectedInstaller.ps1 -SkipTests
```

#### 场景 3：指定自定义版本号
```powershell
pwsh -File ./SecureAuthenticator/scripts/Package-ProtectedInstaller.ps1 -Version "1.0.0" -SkipTests
```

#### 场景 4：仅编译安装包（跳过加壳测试）
```powershell
pwsh -File ./SecureAuthenticator/scripts/Package-ProtectedInstaller.ps1 -SkipThemida -SkipTests
```

---

## 六、产物校验与故障排查矩阵

### 6.1 产物目录与验证指标
打包成功后，产物集中输出至 `artifacts/` 目录：
- **安装包文件**：`artifacts/SecureAuthenticator-<Version>-win-x64-Setup.exe`
- **哈希校验文件**：`artifacts/SecureAuthenticator-<Version>-win-x64-Setup.exe.sha256`

### 6.2 常见错误与排查方案

| 故障现象 | 根因定位 | 解决方案 |
| :--- | :--- | :--- |
| **`Themida project file (.tmd) not found` 警告** | 未找到有效的 `.tmd` 工程文件模板。 | 运行 `Package-ProtectedInstaller.ps1 -OpenThemidaGui`，在 Themida 界面中配置并保存 `SecureAuthenticator.tmd`。 |
| **Themida 加壳返回代码 `1`** | 工程文件损坏或与当前 Themida 版本不兼容。 | 重新在当前 Themida GUI 中打开并另存一次 `.tmd` 文件。 |
| **Themida 加壳返回代码 `2`** | 待加壳目标文件正在运行，被系统独占锁定。 | 关闭所有正在运行的 `SecureAuthenticator` 进程，重新执行打包。 |
| **Inno Setup 报错 `iscc not found`** | 环境中缺失 Inno Setup 编译器。 | 通过 Scoop 安装：`scoop install inno-setup`，或在系统中安装 Inno Setup 6 并将 `iscc.exe` 所在目录添加至环境变量 `PATH`。 |
| **应用启动提示缺少 PRI 资源** | 打包漏掉了 XAML 资源索引文件。 | 检查发布目录中是否存在 `SecureAuthenticator.WinUI.pri`，打包脚本已包含此强制断言，若丢失会自动中止构建并报警。 |
