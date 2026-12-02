# MonoTranslator

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

> **单面性拾月 / Monotober** 出品 · Windows 快速翻译工具

按下全局快捷键 `Ctrl + Alt + T`，呼出一个**毛玻璃 Coder 风格**小窗，输入或粘贴文本，调用 OpenAI 兼容接口**流式翻译**，译文自动复制到剪贴板，关闭窗口时**默认自动粘回原应用**——全程不打断当前工作。

![Coder 风格主窗口](docs/assets/coder-window.png)

---

## ✨ 功能特性

- **全局快捷键**：`Ctrl + Alt + T` 呼出/收起独立窗口，设置中可改，冲突有提示。
- **记住焦点应用**：呼出前捕获前台窗口，关闭时还原焦点；翻译完成可按开关自动粘回。
- **Coder 风格界面**：暗色代码编辑器布局、行号、橙色项目名、语言短码、语气、绿色译文、毛玻璃（Acrylic）背景、JetBrains Mono 字体。
- **流式翻译**：OpenAI 兼容接口（默认 **DeepSeek V4.1 Flash** `deepseek-flash`），边生成边显示，可随时取消。
- **语言短码/名称**：`(EN)` 可直接输入 EN/ZH/JP 等短码，也支持「俄语 / Russian / Русский」等名称；默认 AI 自动识别（中文→EN，英文→ZH）。
- **语气（Tone）**：标准 / 非正式 / 正式（默认正式），点选后按新语气重译。
- **预设翻译模式**：直译 / 润色 / 口语化 / 解释，4 种内置 Agent。
- **自动复制 / 自动粘贴**：翻译完成自动复制；自动粘贴默认开启，可在底栏关闭。
- **历史记录**：本地保存最近 N 条（默认 50），支持回填与清空。
- **托盘常驻后台**：静默后台运行，托盘菜单可呼出 / 设置 / 自启 / 退出。
- **单实例运行**：重复启动自动唤起已有实例。
- **窗口位置记忆**：恢复上次位置，显示器变化时自动居中。
- **首次引导**：无 API Key 时自动弹出引导窗，粘贴 Key → 测试连接 → 保存即用。
- **API Key 安全存储**：Windows DPAPI 加密后写入本地配置，不落明文。
- **主题可定制**：颜色/字体/圆角 Token 化，支持用户主题覆盖，不改代码。

## 📸 界面截图

| 主窗口 | 首次引导 | 设置页 |
| --- | --- | --- |
| ![主窗口](docs/assets/coder-window.png) | ![首次引导](docs/assets/onboarding-window.png) | ![设置页](docs/assets/settings-window.png) |

| 历史面板 | 真实 API 翻译 |
| --- | --- |
| ![历史面板](docs/assets/history-panel.png) | ![API 演示](docs/assets/api-demo.png) |

## ✨ 自动捕获选中文本

呼出翻译窗口前，如果你已在其他应用里选中文本，MonoTranslator 会自动读取该选区填入 Content，并**默认翻译为中文**（目标语言自动切到 ZH），光标停在 Content，按 Enter 即可翻译。

> 通过 Ctrl+C + 剪贴板回读实现，读取后会恢复原剪贴板内容。没有选中文本时保持原有行为。

## ⌨️ 键盘效率

- **Tab / Shift+Tab**：在「目标语言 → Content → T_Content」三个区域之间循环。
- **Enter**：翻译；**Ctrl+Enter / Shift+Enter**：在 Content 内换行。
- 翻译完成后不再弹托盘通知；结果仍会按设置自动复制/粘贴。
- 呼出前若其他应用有选中文本，会自动填入 Content，目标语言切到中文；按 Enter 开始翻译。

## 🚀 快速开始

### 方式一：安装包（推荐）

下载 [MonoTranslator-Setup-0.4.22.exe](https://github.com/twinmoons17-yue/MonoTranslator/releases/download/v0.4.22/MonoTranslator-Setup-0.4.22.exe)（当前用户安装，无需管理员）。

- **安装**：双击安装包 → 选择目录 → 安装。自动创建桌面/开始菜单快捷方式，并注册到「应用和功能」。
- **静默安装**：`MonoTranslator-Setup-0.4.22.exe /S`
- **卸载**：开始菜单 → `MonoTranslator → 卸载 MonoTranslator`，或 设置 → 应用 → 已安装的应用 → MonoTranslator → 卸载。
- **静默卸载**：`%LOCALAPPDATA%\Programs\MonoTranslator\uninstall.exe /S`（保留用户数据）
- **安装目录**：`%LOCALAPPDATA%\Programs\MonoTranslator`；用户数据仍在 `%USERPROFILE%\.monoTranslator`。

> 依赖 **.NET 10 Desktop Runtime**。

### 方式二：单文件运行

直接运行 `dist\MonoTranslator.exe`（框架依赖单文件，约 883 KB），同样需要 .NET 10 Desktop Runtime。

### 从源码构建

要求：Windows 10 1809+ / Windows 11（x64）、.NET 10 SDK。

```cmd
:: 构建
build.cmd

:: 构建 + 自测
build.cmd -Test

:: 发布单文件到 dist\
build.cmd -Configuration Release -Publish
```

等价的原生命令：

```cmd
dotnet build MonoTranslator.sln -c Debug
dotnet run --project src/MonoTranslator.App
tests\MonoTranslator.Tests\bin\Debug\net10.0\MonoTranslator.Tests.exe
```

> 本项目**不依赖任何第三方 NuGet 包**，离线也可构建。测试使用自写控制台 harness（无 xUnit/NUnit 依赖）。

## 🖱️ 使用说明

首次启动粘贴你的 API Key（DeepSeek 或任意 OpenAI 兼容服务）后即可使用：

```
Ctrl+Alt+T 呼出（屏幕居中，焦点在 (EN)）
→ 改语言短码（或直接 Enter）
→ 输入内容 → Enter 流式翻译
→ 完成自动复制，焦点跳到译文并全选
→ Enter 关闭，并按「粘贴 开/关」自动粘回原应用
→ Esc 直接关闭
```

| 操作 | 说明 |
| --- | --- |
| `Ctrl + Alt + T` | 呼出 / 收起翻译窗口 |
| `Enter`（输入区） | 开始翻译 |
| `Enter`（译文区） | 关闭窗口并自动粘贴 |
| `Esc` | 关闭窗口 |
| 🕘 | 打开历史面板 |
| 📌 | 切换窗口置顶 |

## 🧰 技术栈

| 项 | 选型 | 说明 |
| --- | --- | --- |
| 运行时 | **.NET 10** | 框架依赖单文件分发 |
| 桌面框架 | **WPF**（手写轻量 MVVM） | 原生全局热键、前台窗口捕获/还原、剪贴板、SendInput |
| 托盘 | WinForms `NotifyIcon` | WPF 无自带托盘 |
| 第三方依赖 | **无** | 零 NuGet 包，绿色轻量、离线可构建 |
| 翻译引擎 | **OpenAI 兼容 Chat Completions（SSE 流式）** | 默认 DeepSeek V4.1 Flash（`deepseek-flash`），可换任意兼容服务 |
| 密钥存储 | Windows DPAPI（CurrentUser） | 密文写入 `config.json` 的 `apiKeyProtected` 字段 |
| 字体 | JetBrains Mono | 缺失时回退 Cascadia Mono / Consolas / 微软雅黑 |

## 📁 项目结构

```
MonoTranslator/
├─ src/
│  ├─ MonoTranslator.Core/        # 翻译引擎、提示词、SSE 解析、设置、历史、语言（net10.0）
│  └─ MonoTranslator.App/         # WPF 界面、Windows 集成、平台服务（net10.0-windows）
├─ tests/
│  └─ MonoTranslator.Tests/       # 自写控制台测试 harness
├─ docs/                          # 设计文档（01–07）
├─ assets/                        # 图标与品牌资源
├─ installer/                     # NSIS 安装脚本
├─ tools/                         # 图标生成 / 本地签名 / 中继等脚本
├─ build.ps1 / build.cmd          # 构建入口（build / test / publish）
├─ Directory.Build.props          # 版本与元数据
└─ MonoTranslator.sln
```

## 📚 文档

| # | 文档 | 内容 |
| --- | --- | --- |
| 01 | [架构总览与关键决策](docs/01-架构总览.md) | 目标、约束、分层、模块职责、ADR |
| 02 | [模块划分与接口契约](docs/02-模块与接口契约.md) | 项目结构、C# 接口、配置 Schema、错误码 |
| 03 | [核心流程与时序](docs/03-核心流程与时序.md) | 启动/热键/翻译/复制粘贴/设置/单实例的状态机与时序 |
| 04 | [Windows 集成与窗口行为](docs/04-Windows集成与窗口行为.md) | 热键、焦点还原、SendInput、剪贴板、DPI、托盘、自启、毛玻璃 |
| 05 | [UI 交互与视觉规范](docs/05-UI交互与视觉规范.md) | Coder 线框、尺寸/字体、毛玻璃、键盘流程、主题 Token |
| 06 | [翻译引擎与提示词设计](docs/06-翻译引擎与提示词.md) | OpenAI 兼容协议、SSE 解析、语气/语言短码、提示词与预设 Agent |
| 07 | [工程结构、构建测试与路线图](docs/07-工程结构构建测试与路线图.md) | 目录树、构建脚本、测试策略、里程碑、验证记录 |

## 🔒 数据与隐私

- 数据目录：**`%USERPROFILE%\.monoTranslator\`**

```
%USERPROFILE%\.monoTranslator\
├─ config.json        # 设置 + apiKeyProtected（DPAPI 密文）
├─ history.json       # 最近翻译历史（默认最多 50 条）
├─ logs\              # 运行日志
└─ themes\custom.xaml # 可选：用户主题覆盖
```

- **API Key 经 DPAPI 加密**（绑定当前 Windows 用户），不落明文。
- 历史记录**仅保存在本机**，不上传、不入日志；设置页可关闭/清空。
- 受限环境（用户目录不可写）自动回退：`%APPDATA%\MonoTranslator` → `<exe目录>\.monoTranslator` → `%TEMP%\MonoTranslator`。
- 若已通过回退目录保存过 Key，启动时会自动从用户目录配置读取复用，不会重复弹首次引导。

## 📦 发布与代码签名

- 单文件产物：`dist\MonoTranslator.exe`（框架依赖，需 .NET 10 Desktop Runtime）。
- 安装包：NSIS 构建，见 `installer\MonoTranslator.nsi`；重新构建：`powershell -ExecutionPolicy Bypass -File tools\build-installer.ps1`。
- 发布版使用自签名证书「**单面性拾月 (Monotober)**」签名，公钥证书见 `assets\Monotober-CodeSigning.cer`。

> ⚠️ 自签名证书仅在受信任本机有效。要分发给其他电脑并永久消除 SmartScreen 提示，需购买受信任的代码签名证书（OV/EV）重新签名。

## ❓ 常见问题

### 托盘图标不显示？

Windows 11 默认把新应用图标折叠进任务栏 `^` 区，属系统行为。程序已自动处理（把 `IsPromoted` 置 1），此外可以：

1. 设置页「数据 → 修复托盘图标」立即重试并打开任务栏设置。
2. 右键托盘菜单 →「托盘图标不显示？」重试。
3. 手动把 **MonoTranslator** 从 `^` 区拖到任务栏，或到 设置 → 个性化 → 任务栏 → 其他系统托盘图标 中开启。

> 即使托盘图标被隐藏，再次双击 `MonoTranslator.exe` 也会呼出翻译窗口；启动后右下角另有 6 秒「MonoTranslator 已启动」提示。

### 无托盘环境 / 运行徽标

如果系统托盘不可用（受限桌面、无 Explorer 通知区），启动后会在桌面右下角显示「MonoTranslator 运行中」徽标：

- **按住拖动**：可把徽标拖到任意位置
- **单击**：呼出翻译窗口
- **右键**：打开翻译 / 设置 / 退出

### 安装包报错「Error writing temporary file」？

NSIS 安装器需要写入 `%TEMP%`。请把安装包复制到**项目文件夹外**（桌面、下载目录等）再运行，不要在项目目录内直接安装。

### 安装包打不开 / 无法运行？

如果双击安装包没有反应，通常是 SmartScreen 拦截了自签名安装包：

1. 右键安装包 → 属性 → 常规 → 勾选「解除锁定」→ 确定，再双击。
2. 安装后若仍无法启动，把具体错误截图发我。

### 出现 SmartScreen 提示？

自签名证书仅本机受信任。若因 Mark-of-the-Web 弹窗：右键 exe → 属性 → 常规 → 勾选「解除锁定」；或运行 `dist\Run-MonoTranslator.cmd`（先 Unblock-File 再启动）。新机器首次使用可运行一次 `dist\Initialize-MonoTranslator.cmd` 导入信任证书。

### 提示「已有实例在运行」？

再次启动时若检测到旧实例，会弹窗提示：可结束旧实例并启动当前版本，解决旧版实例静默占用、托盘不刷新的问题。

## 📄 License

本项目基于 [MIT License](LICENSE) 开源。

## 👤 作者

**单面性拾月 / Monotober**

---

**MonoTranslator** · 用最短路径完成「呼出 → 输入 → 翻译 → 取用结果」的翻译闭环，不打断当前工作。
