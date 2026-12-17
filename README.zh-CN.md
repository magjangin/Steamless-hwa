[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> 本文是韩文 README 的翻译。链接的文档均为韩文。

# Steamless-hwa

Steamless 是由 atom0s 开发的 SteamStub DRM 脱壳工具。本仓库（`Steamless-hwa`）是由 **화영왕 (Hwa-young-wang)** 维护的分支（fork）版本。

Steamless 可以从已编译的可执行文件（PE32/PE64）中脱去 SteamStub DRM，帮助顺利开展逆向工程（Reverse Engineering）和模组制作。

---

## 🚀 主要功能

- **移除 SteamStub DRM**：支持 SteamStub 1.x、2.x、3.x 版本，并同时面向 x86 和 x64 架构。
- **同时支持 GUI 和 CLI**：
  - 用户友好的基于 WPF 的图形界面（`Steamless`）
  - 针对自动化脚本优化的命令行界面（`Steamless.CLI`）
- **可扩展的插件架构**：利用 Steamless API，可以轻松添加自定义脱壳模块和新的脱壳变体。

---

## 🛠️ 项目结构

- **Steamless**：基于 WPF 的主桌面程序。
- **Steamless.CLI**：基于命令行（CLI）的脱壳工具。
- **Steamless.API**：用于开发自定义插件的核心 API 库。
- **Steamless.Unpacker.Variant***：内置的 SteamStub 脱壳算法实现。
- **Steamless.Tests**：用于验证核心 API（AES 解密、特征码扫描、PE 解析、SteamStub 加密、选项模型）的单元测试项目。
- **ExamplePlugin**：使用 Steamless API 的插件示例项目。

---

## 💻 环境要求

- **.NET Framework 4.8** 或更高版本
- Windows 操作系统（用于运行 GUI）

---

## ⚙️ 构建与发布方法

### 快速构建脚本（推荐）
在 PowerShell 中使用 `build.ps1`，会自动检测 Visual Studio 的 `MSBuild.exe`，一次性完成并行构建、测试和发布包暂存：

```powershell
.\build.ps1 -Configuration Release -Test                 # 增量构建 + 暂存到 build\Release\ + 单元测试
.\build.ps1 -Configuration Release -Clean -Test          # 清理 bin/obj/build 后进行干净构建 + 单元测试
.\build.ps1 -Configuration Release -Clean -Test -Package # 干净构建 + 测试 + 生成发布用 ZIP 压缩包
```

- 可执行产物路径：`build\Release\`（`Steamless.exe`、`Steamless.CLI.exe`、`Plugins\*.dll`）
- 发布用压缩包：`build\Steamless-hwa-v<version>.zip`

### 在 Visual Studio 中手动构建
1. 使用 **Visual Studio 2022** 或更高版本打开 `Steamless.sln` 解决方案文件。
2. 将构建配置设为 `Release`，然后构建解决方案。

---

## 📜 使用方法

### GUI (Steamless)
1. 运行 `Steamless.exe`。
2. 浏览并打开、或拖放应用了 SteamStub DRM 的目标可执行文件。
3. 配置脱壳选项（保留节头、导入绑定等）。
4. 点击 **Unpack File** 按钮。脱壳后的可执行文件会以附加 `.unpacked` 的名称保存在与原文件相同的路径下。

### CLI (Steamless.CLI)
在命令提示符（CMD）或终端中运行：
```cmd
Steamless.CLI.exe [选项] <可执行文件路径>
Steamless.CLI.exe --file <可执行文件路径> [选项]
```

主要选项：
- `--quiet`：禁用调试日志输出
- `--keepbind`：在脱壳后的文件中保留 `.bind` 节
- `--keepstub`：在脱壳后的文件中保留 DOS 存根
- `--dumppayload`：将存根载荷转储到磁盘
- `--dumpdrmp`：将 `SteamDRMP.dll` 转储到磁盘
- `--realign`：重新对齐脱壳后文件的节
- `--recalcchecksum`：重新计算脱壳后文件的 PE 校验和
- `--exp`：使用实验性功能
- `--file <path>`：显式指定输入文件路径
- `-v`, `--version`：输出 Steamless CLI 版本
- `-h`, `--help`：输出帮助

---

## 📋 更新日志

详细的改进和修复内容请参阅 [CHANGELOG.md](CHANGELOG.md)。

---

## 🤝 署名与致谢

- **atom0s**：Steamless 的最初开发者。
- 感谢所有分析 SteamStub DRM 变体并总结出绕过方法的逆向工程研究人员和贡献者。
