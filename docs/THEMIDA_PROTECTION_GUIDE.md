# Themida 最高加密系数保护与终端打包指南

本指南详细说明如何使用 **Themida**，为 `SecureAuthenticator`（WinUI 3 + .NET 10）配置**最高加密防护系数**，并通过终端脚本一键生成加壳后的 Windows 安装包应用（Setup EXE）。

> [!TIP]
> 如果您的 Themida 安装在特定私有目录，请在本地私密配置文件 `build.secrets.local.json` 中配置实际路径。公共文档中统一使用 `<THEMIDA_INSTALL_DIR>` 占位符指代。

---

## 一、Themida 保护机制与 WinUI 3 特性说明

1. **入口 Native PE 加壳与防护**：
   - WinUI 3 的桌面主程序 `SecureAuthenticator.WinUI.exe` 以及浏览器扩展通信组件 `SecureAuthenticator.BrowserHost.exe` 是原生 x64 可执行文件（AppHost）。
   - Themida 保护通过将 SecureEngine 引擎嵌入这两个原生入口点，提供深度的虚拟机指令重构、反内存转储、反调试与防篡改防护。
2. **终端自动化的工作方式**：
   - Themida 保护引擎使用 `.tmd` 专用工程文件保存虚拟机种子、反调试策略等加密参数。
   - 在首次配置并保存 `SecureAuthenticator.tmd` 后，终端打包脚本 `Package-ProtectedInstaller.ps1` 会全自动通过命令行 `/protect` 调用加壳，无需人工再次操作。

---

## 二、Themida“最高加密系数”配置指引（一次性设置）

启动 `<THEMIDA_INSTALL_DIR>\Themida.exe`（或运行 `Package-ProtectedInstaller.ps1 -OpenThemidaGui` 自动调出），按如下步骤配置最高防护：

### 1. Application Information（应用程序基础信息）
- **Input Filename**：选择项目中任一编译出的 exe，例如：
  `<PROJECT_ROOT>\SecureAuthenticator\artifacts\desktop\SecureAuthenticator.WinUI.exe`
- **Output Filename**：可设置为相同路径或目标测试路径。
  > 注：脚本在终端中运行时会通过 `/inputfile` 和 `/outputfile` 动态覆盖此路径。

### 2. Protection Options（保护选项 —— 全部拉满）
进入左侧 **Protection Options** 面板：
- **Anti-Debugger（反调试保护）**：
  - [x] Enable Anti-Debugger Protection（启用多层反调试）
  - [x] Detect Kernel-Mode Debuggers（检测内核调试器）
  - [x] Detect Hooking / Memory Breakpoints（检测 API 挂钩与内存断点）
- **Memory Protection（内存保护与反 Dump）**：
  - [x] Anti-Memory Dumping（拦截 Scylla、Process Hacker 等工具对解密内存的 Dump）
  - [x] Real-time Memory Verification（运行时内存指令校验，防止内存内挂钩/打补丁）
- **Entry Point Obfuscation（入口点深度混淆）**：
  - [x] Entry Point Obfuscation（将程序启动第一条指令虚拟机化，阻断逆向分析真实入口）
- **Anti-File Patching（防文件篡改）**：
  - [x] Anti-File Patching（完整性哈希与 PE 头防爆破，被修改后拒绝运行）
- **Anti-API Monitors（反系统监控）**：
  - [x] Detect File/Registry Monitors（拦截 API Monitor、ProcMon 等监控工具）
- **Compression & Encryption（压缩与加密）**：
  - Compression Level 设置为 **Maximum / High**，最大化加密代码段与资源段。

### 3. Virtual Machine（虚拟机技术 —— 终极防护）
进入左侧 **Virtual Machine** 面板：
- **Architecture Selection（多 CPU 虚拟机架构）**：
  - 在列表中勾选或添加多个独立的虚拟机架构：
    - `TIGER-RED`（高复杂度架构）
    - `FISH-BLACK`（强变异架构）
    - `PUMA-WHITE`（防跟踪架构）
    - `LION-RED`（深度混淆架构）
- **Instances（虚拟机实例数）**：
  - 将关键 VM 的 Instances 设置为 `2` 或 `3`。这样每次加壳都会生成完全随机的寄存器映射与专用 Opcode 执行流，逆向人员无法通用分析。
- **Boot Loader VM**：
  - 右键选择 `TIGER-RED` 或 `FISH-BLACK`，设为 **Use it in Protection Boot**（保护启动引导程序自身）。

### 4. 保存工程文件
- 点击顶部工具栏的 **Save Project**。
- 将工程文件保存为以下位置之一（终端脚本会自动识别）：
  ```text
  <PROJECT_ROOT>\SecureAuthenticator\SecureAuthenticator.tmd
  ```
  或保存在项目根目录下：
  ```text
  <PROJECT_ROOT>\SecureAuthenticator.tmd
  ```

---

## 三、终端一键打包与安装包应用生成

完成上述一次性工程配置后，在终端运行以下 PowerShell 命令即可全自动完成加壳与制作安装包：

### 1. 标准完整打包（编译 -> 自动化测试 -> Themida加壳 -> Inno Setup安装包制作）
```powershell
pwsh -File ./SecureAuthenticator/scripts/Package-ProtectedInstaller.ps1
```

### 2. 跳过单元测试加速打包
```powershell
pwsh -File ./SecureAuthenticator/scripts/Package-ProtectedInstaller.ps1 -SkipTests
```

### 3. 首次未保存 TMD 时交互式配置
```powershell
pwsh -File ./SecureAuthenticator/scripts/Package-ProtectedInstaller.ps1 -OpenThemidaGui
```

### 4. 仅验证安装包流程（不加壳对比）
```powershell
pwsh -File ./SecureAuthenticator/scripts/Package-ProtectedInstaller.ps1 -SkipThemida -SkipTests
```

---

## 四、输出结果

打包完成后，最终产物存放于 `artifacts/` 目录：
- **安装包程序**：`artifacts/SecureAuthenticator-<Version>-win-x64-Setup.exe`
- **校验和文件**：`artifacts/SecureAuthenticator-<Version>-win-x64-Setup.exe.sha256`

### 安装包特性：
1. **单文件运行安装向导**：支持简体中文/英文环境，自动适应 Windows 10/11。
2. **快捷方式与图标**：自动创建高分辨率桌面图标与开始菜单程序组。
3. **干净卸载**：注册于 Windows“已安装应用”/“添加或删除程序”，提供标准卸载程序。
4. **高压缩比**：通过 `lzma2/ultra64` 固实压缩，体积精简。
5. **数据隔离**：普通安装运行模式下，保险库数据库保存在 `%LOCALAPPDATA%\SecureAuthenticator`，升级与重装不丢失数据。
