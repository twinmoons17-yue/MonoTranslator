# MonoTranslator

> 作者：**单面性拾月 / Monotober**

一款 Windows 上的**快速翻译工具**：按下全局快捷键 `Ctrl + Alt + T` 呼出一个毛玻璃 Coder 风格小窗（自动记住呼出前的前台应用），输入或粘贴待翻译文本，调用翻译 API **流式**翻译，结果自动复制到剪贴板，并在关闭时**默认自动粘回原应用**。

> **当前阶段：M4 主要功能已完成（2026-11-21）**
> Coder UI、语言短码/语气、流式翻译（OpenAI 兼容）、自动复制/自动粘贴、历史记录均已接入。
> **已使用你的 API Key 完成真实 DeepSeek 翻译联调**：实际模型 ID 为 `deepseek-flash`（DeepSeek-V4.1-Flash）；Key 经 DPAPI 加密后保存在 `C:\Users\26343\.monoTranslator\config.json`。
> M3 设置页 + 首次引导已完成；M4 的历史面板、发布打包（0.4.0 单文件）已完成；只剩最终主题替换（等你提供设计）与 M5 发布验收。

![Coder 风格主窗口（实机毛玻璃，放大预览）](docs/assets/coder-window.png)

> 默认打开为图示最小尺寸（[244×209 实机截图](docs/assets/coder-window-min.png)），随输入/译文自动增高，窗口居中于屏幕。
> 真实 API 翻译实机截图：[docs/assets/api-demo.png](docs/assets/api-demo.png)。

![首次引导（Coder 毛玻璃）](docs/assets/onboarding-window.png)

![设置页](docs/assets/settings-window.png)

![历史面板（M4）](docs/assets/history-panel.png)

**当前可运行**：`Ctrl+Alt+T` 呼出毛玻璃 Coder 窗口；语言短码（EN/ZH/JP…）编辑；语气（标准/非正式/正式）；内容 Enter 流式翻译；完成自动复制；译文点击全选；译文区 Enter 关闭并按「粘贴 开/关」自动粘回原应用；历史写入 `history.json`。

## 功能特性（v1）

- **全局快捷键** `Ctrl+Alt+T`：呼出/收起独立窗口；设置中可改，冲突有提示。
- **记住上次焦点应用**：呼出前捕获前台窗口；关闭时还原焦点；翻译完成后可按开关自动粘回。
- **Coder 风格界面**：暗色代码编辑器布局、行号 1–7、橙色项目名、浅蓝语言短码、红色语气、绿色译文、毛玻璃（Acrylic）背景、JetBrains Mono 字体。
- **默认置顶 + 可切换**：翻译窗口默认始终显示在其他窗口上方（不会被覆盖）；点击头部 📌 或设置页「翻译窗口置顶」可关闭，关闭后可被其他窗口覆盖。
- **窗口位置记忆**：首次启动居中于屏幕；之后每次呼出恢复上次关闭/隐藏时的位置（显示器变化导致位置无效时自动回到居中）。
- **图示最小尺寸**
- **流式翻译**：OpenAI 兼容接口（默认 **DeepSeek V4.1 Flash**，`deepseek-flash`），边生成边显示，可取消。
- **目标语言短码/名称**：`(EN)` 可直接输入 EN/ZH/JP 等短码，也可输入 **俄语 / Russian / Русский** 等语言名称；Enter 或失去焦点即生效；默认 AI 识别（中文→EN，英文→ZH）。
- **手动启动即显示窗口**：从资源管理器/文件卡片启动时直接弹出翻译窗口，明确可见；只有开机自启（`--autostart`）保持静默后台。
- **语气（Tone）**：标准 / 非正式 / 正式，默认正式；点选后直接按新语气重译。
- **剪贴板优先**：翻译完成自动复制；**自动粘贴默认开启**（可在底栏关闭）。
- **历史记录**：本地保存最近 N 条（默认 50）；快捷窗口 🕘 打开历史面板，点击回填，可清空；设置页可关闭/调整条数。
- **托盘常驻后台**：隐藏启动、无窗口打扰；托盘菜单呼出/设置/自启/退出。
- **用户目录配置**：`%USERPROFILE%\.monoTranslator\config.json`（设置 + DPAPI 加密的 API Key）；`history.json` 存历史。
- **首次引导**：首次启动/无 Key 时自动弹出 Coder 风格毛玻璃引导窗，粘贴 Key、测试连接、保存并继续。
- **设置页**：服务/模型/API Key、预设 Agent、语气、目标语言、全局快捷键录制、自动复制/粘贴、开机自启、历史管理、测试连接、打开数据目录。
- **主题**：默认 Coder；Token 化，最终视觉以你提供的设计为准。

## 技术栈

| 项 | 选型 | 说明 |
| --- | --- | --- |
| 运行时 | **.NET 10**（`net10.0-windows`） | 本机已装 SDK 10.0.203 / 11.0.100，可离线构建 |
| 桌面框架 | **WPF**（MVVM，手写轻量实现） | 原生全局热键、前台窗口捕获/还原、剪贴板、SendInput |
| 托盘 | WinForms `NotifyIcon`（`UseWindowsForms`） | WPF 无自带托盘，WinForms 实现最省事 |
| 第三方依赖 | **无**（不引入任何 NuGet 包） | 保持绿色轻量、离线可构建 |
| 翻译引擎 | **OpenAI 兼容 Chat Completions（SSE 流式）** | 默认 DeepSeek V4.1 Flash（`deepseek-flash`），可换任意兼容服务 |
| 密钥存储 | Windows DPAPI（CurrentUser） | 加密后写入用户目录 `config.json` 的 `apiKeyProtected` 字段 |
| 数据目录 | `C:\Users\<用户名>\.monoTranslator\` | config.json / history.json / logs / themes |
| 主题/字体 | 资源字典 + 用户覆盖文件；JetBrains Mono | 默认 Coder；字体缺失回退 Cascadia Mono/Consolas/微软雅黑 |

## 文档导航

1. [01 架构总览与关键决策](docs/01-架构总览.md) —— 目标、约束、分层、模块职责、ADR
2. [02 模块划分与接口契约](docs/02-模块与接口契约.md) —— 项目结构、C# 接口、配置 Schema、错误码
3. [03 核心流程与时序](docs/03-核心流程与时序.md) —— 启动/热键/翻译/复制粘贴/设置/单实例的状态机与时序
4. [04 Windows 集成与窗口行为](docs/04-Windows集成与窗口行为.md) —— 热键、焦点还原、SendInput、剪贴板、DPI、托盘、自启、毛玻璃
5. [05 UI 交互与视觉规范](docs/05-UI交互与视觉规范.md) —— Coder 线框、尺寸/字体、毛玻璃、键盘流程、主题 Token
6. [06 翻译引擎与提示词设计](docs/06-翻译引擎与提示词.md) —— OpenAI 兼容协议、SSE 解析、语气/语言短码、提示词与预设 Agent
7. [07 工程结构、构建测试与路线图](docs/07-工程结构构建测试与路线图.md) —— 目录树、构建脚本、测试策略、里程碑、验证记录

## 核心交互（一句话版）

`Ctrl+Alt+T` 呼出（屏幕居中，焦点在 `(EN)`）→ 改语言或直接 `Enter` → 输入内容（`Content……`）→ `Enter` 流式翻译 → 完成自动复制，焦点跳到译文并全选 → `Enter` 关闭并按「粘贴 开/关」自动粘回原应用；`Esc` 关闭，托盘常驻。

- **受限上下文启动**：若应用被沙箱/受限环境启动而无法写入用户目录，会自动回退到 `<exe目录>\.monoTranslator` 或临时目录，保证能启动；从资源管理器正常启动时仍使用 `C:\Users\<用户名>\.monoTranslator`。

## 本地文件

数据目录：**`C:\Users\<用户名>\.monoTranslator\`**

```
%USERPROFILE%\.monoTranslator\
├─ config.json        # 设置 + apiKeyProtected（DPAPI 密文）
├─ history.json       # 最近翻译历史（默认最多 50 条）
├─ logs\              # 运行日志
└─ themes\custom.xaml # 可选：用户主题覆盖
```

- 若用户主目录不可用（极少数受限环境）：回退 `%APPDATA%\MonoTranslator` → `<exe目录>\.monoTranslator` → `%TEMP%\MonoTranslator`。
- `config.json` 与 `history.json` 为本地文件；**API Key 字段经 DPAPI 加密**（绑定当前 Windows 用户）。
- 当前 Key 已用 `MonoTranslator.exe --import-key API-key.txt` 导入并加密；若应用因受限环境回退到 exe 同目录配置，启动时会自动从用户目录配置读取并复用该 Key，不会重复弹首次引导。
- 只有所有已知配置位置都没有可用 Key 时，才会显示首次引导。
- 历史记录仅保存在本机；设置页可关闭/清空。

## 开发环境

- Windows 10 1809+ / Windows 11（x64）；.NET 10 SDK
- 构建：`dotnet build MonoTranslator.sln -c Debug`（本沙箱用 `build.cmd -Sandbox -Test`）
- 运行：直接运行 `dist\MonoTranslator.exe`（推荐从资源管理器启动）；`dotnet run --project src/MonoTranslator.App` 可开发运行。
- 自测：`tests/MonoTranslator.Tests/bin/Debug/net10.0/MonoTranslator.Tests.exe`
- 调试模式：`--selftest` / `--smoke` / `--screenshot` / `--glass` / `--api-demo` / `--import-key` / `--settings-shot` / `--onboarding-shot` / `--history-shot`
- 本 DSH 沙箱：`dotnet build` 因命名管道受限，使用 VS MSBuild / `build.cmd -Sandbox -Test`；.NET 直连 HTTPS 也受限，真实 API 联调使用 `tools/local-api-relay.mjs` 中继（仅测试用；正常环境直连即可）。

- **启动确认**：启动后右下角显示 6 秒「MonoTranslator 已启动」提示，点击可直接呼出翻译窗口；即使托盘图标被 Windows 隐藏也能确认程序在后台运行；再次双击 exe 会直接呼出窗口。

## 发布

- 产物：`dist\MonoTranslator.exe`（v0.4.19，框架依赖单文件，约 894KB；需 .NET 10 Desktop Runtime）+ `dist\icon.ico` + `README.md`。
- 发布命令：`build.cmd -Configuration Release -Publish`（正常网络环境）；本沙箱为离线 NuGet 恢复后完成发布。

## 旧实例/托盘排查

- 再次启动 exe 时，若检测到已有实例，会弹出提示：可结束旧实例并启动当前版本（解决旧版实例静默占用、托盘不刷新的问题）。
- 若日志出现「当前为受限环境（用户目录不可写，使用回退配置目录）」或「写入开机自启失败：HKCU Run denied」，说明当前启动上下文被沙箱限制，系统托盘图标无法显示；请从资源管理器直接启动 exe，而不是通过文件卡片/沙箱终端启动。

## 托盘图标不显示？

Windows 11 默认把新应用的托盘图标放进任务栏 `^` 折叠区，这属于系统行为。程序已尽量自动处理：

1. 启动后延迟尝试把本程序在 `HKCU\Control Panel\NotifyIconSettings` 中的 `IsPromoted` 设为 `1`（若系统未建立条目则预创建）。
2. 设置页「数据 → 修复托盘图标」可立即重试并打开任务栏设置。
2. 右键托盘菜单 →「托盘图标不显示？」：可立即重试，并打开任务栏设置。
3. 首次未成功时显示一次气泡提示。

手动显示：点击任务栏 `^` → 把 **MonoTranslator** 拖到任务栏；或「设置 → 个性化 → 任务栏 → 其他系统托盘图标」中打开。即使托盘图标被隐藏，再次双击 `MonoTranslator.exe` 也会呼出翻译窗口。

## 状态

- [x] M0 架构设计
- [x] 需求确认（2026-11-21）：DeepSeek V4.1 Flash / 语气 / Coder UI / 用户目录 config.json / 自动粘贴默认开 / 历史记录 / 框架依赖单文件 / 主题由用户提供
- [x] M1 工程骨架（三项目、托盘、全局热键、窗口、配置、日志、单实例、自测 harness）
- [x] M2 翻译链路 + Coder UI（2026-11-21）：Provider/SSE、语气/语言短码、毛玻璃窗口、复制/自动粘贴、历史；**真实 DeepSeek API 已验证**，Key 已 DPAPI 加密导入
- [x] M3 设置页 + 首次引导（2026-11-21）：服务/Key/语气/语言/快捷键/自启/历史管理/测试连接；Coder 风格毛玻璃引导窗
- [x] M4 打磨（除最终主题）：历史面板、单文件发布（0.4.19）、1–7 行等间距、T_Content 底部留白、Ctrl+Enter 换行、受限环境桌面运行徽标、窗口位置记忆、旧实例重启提示、托盘条目预创建/修复、高 DPI/居中、语言名称输入、提示文本聚焦自动隐藏、API Key 跨配置目录自动复用、手动启动显示窗口、翻译窗口默认置顶并可切换
- [ ] M5 发布验收：干净环境回归、CHANGELOG/README、分发说明

## 作者

**单面性拾月 / Monotober**


## SmartScreen / 代码签名

- 发布版已使用本机自签名证书签名：**单面性拾月 (Monotober)**；`dist\Monotober-CodeSigning.cer` 为对应公钥证书。
- 本机已将该证书加入「受信任的发布者/根证书」，正常双击可显示发布者，不再显示“发布者未知”。
- 如果 Windows 仍因文件来源（Mark-of-the-Web）弹出 SmartScreen：右键 exe → 属性 → 常规 → 勾选“解除锁定”；或直接运行 `dist\Run-MonoTranslator.cmd`（会先 Unblock-File 再启动）。
- 自签名证书只在本机受信任；要分发给其他电脑并永久消除 SmartScreen，需要购买受信任的代码签名证书（OV/EV）并重新签名。

## 项目初始化（本机信任）

首次在新机器上使用，运行一次：

```
dist\Initialize-MonoTranslator.cmd
```

它会将 `Monotober-CodeSigning.cer` 加入当前用户的「受信任的根证书 / 受信任的发布者」，解除 exe 的 Mark-of-the-Web，然后启动。目的是让 SmartScreen 显示发布者为 **单面性拾月 (Monotober)** 而不是“发布者未知”。

也可以手动执行初始化脚本：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\init-trust.ps1
```

## 安装 / 卸载

安装包：`release\MonoTranslator-Setup-0.4.19.exe`（当前用户安装，无需管理员）。

- 安装：双击安装包 → 选择目录 → 安装；会创建桌面/开始菜单快捷方式，并写入 Windows「应用和功能」。
- 卸载：开始菜单 → `MonoTranslator → 卸载 MonoTranslator`，或 Windows 设置 → 应用 → 已安装的应用 → MonoTranslator → 卸载。
- 静默安装：`MonoTranslator-Setup-0.4.19.exe /S`
- 静默卸载：`%LOCALAPPDATA%\Programs\MonoTranslator\uninstall.exe /S`（静默卸载会保留用户数据）
- 安装目录：`%LOCALAPPDATA%\Programs\MonoTranslator`；用户数据仍在 `%USERPROFILE%\.monoTranslator`。
- 安装时会自动把代码签名证书加入当前用户受信任存储，并解除 exe 的 Mark-of-the-Web。
- 依赖：.NET 10 Desktop Runtime。

重新构建安装包：

```powershell
powershell -ExecutionPolicy Bypass -File tools\build-installer.ps1
```
