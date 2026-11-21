# 04 Windows 集成与窗口行为

> 状态：M0 设计稿（需求已确认 2026-11-21，已回写 v0.2） · 本文是 Win32/WPF 互操作的技术基准，M1 起按此文实现并逐项自测。

## 1. 总体原则

1. **能原生就原生**：热键、前台窗口、剪贴板、SendInput 全部直接 P/Invoke，不经 PowerShell/外部进程。
2. **失败可降级**：每个平台动作都有明确失败分支（返回错误码 + 用户提示），不抛异常到 UI。
3. **不抢焦点、不打扰**：隐藏启动、常驻托盘、无后台轮询；只有用户按热键才出现。
4. **STA 线程一致**：所有 Win32 UI 相关调用都在 WPF UI 线程完成。

## 2. 全局热键

### 2.1 实现方式

- 创建**隐藏消息窗口**（`HwndSource`，0×0，`WS_EX_TOOLWINDOW`，不可见），在其 `WndProc` 中处理 `WM_HOTKEY (0x0312)`。
- 调用：

```csharp
RegisterHotKey(hwnd, id, modifiers | MOD_NOREPEAT, virtualKey);
UnregisterHotKey(hwnd, id);
```

- `modifiers`：`MOD_ALT=0x0001`、`MOD_CONTROL=0x0002`、`MOD_SHIFT=0x0004`、`MOD_WIN=0x0008`，固定加 `MOD_NOREPEAT=0x4000` 避免长按连发。
- `id`：固定 `0x4D54`（"MT"），单热键足够；后续多热键再分配。

### 2.2 注册生命周期

| 时机 | 动作 |
| --- | --- |
| 应用启动 | 读设置 → `TryRegister(gesture)` |
| 设置保存 | 先 `Unregister` 旧键 → 注册新键；失败则回滚旧键并提示 |
| 系统休眠唤醒 | 监听 `SystemEvents.PowerModeChanged(Resume)`，校验并重注册（兜底） |
| 退出 | `Unregister` + 销毁隐藏 HwndSource |

### 2.3 冲突处理

- `RegisterHotKey` 返回 `false` 且 `Marshal.GetLastWin32Error() == 1409 (ERROR_HOTKEY_ALREADY_REGISTERED)` → `HOTKEY_CONFLICT`。
- 表现：托盘气泡提示；设置页快捷键输入框下方红色提示；托盘菜单仍可“呼出翻译”，不影响使用。
- 建议默认快捷键 `Ctrl+Alt+T`；用户可改。

### 2.4 热键事件与输入法

- `WM_HOTKEY` 在 UI 线程回调；处理必须极快（捕获焦点 → `Show()` 后立即返回），翻译逻辑全部异步。
- Alt 组合键可能让窗口收到 `WM_SYSKEYUP` 并触发菜单/系统行为；窗口不启用菜单，无需额外处理。

## 3. 前台窗口捕获（记住“上次焦点 APP”）

### 3.1 捕获时机

**必须在显示自己的窗口之前捕获**（`WM_HOTKEY` 回调中第一件事）。窗口一旦 `Show()` 并获得前台，`GetForegroundWindow()` 就变成自己了。

### 3.2 捕获步骤

```csharp
var hwnd = GetForegroundWindow();
if (hwnd == IntPtr.Zero || hwnd == _ownQuickWindowHandle) return null;
if (IsOwnProcessWindow(hwnd)) return null;           // 设置窗口/隐藏消息窗口等
var rootOwner = GetAncestor(hwnd, GA_ROOTOWNER);      // 顶层窗口
if (IsDesktopOrShellWindow(rootOwner)) return null;   // Progrman/WorkerW/Shell_TrayWnd
GetWindowThreadProcessId(rootOwner, out var pid);
var title = GetWindowText(rootOwner);                 // 限长 256
var processName = GetProcessNameSafe(pid);            // Process.GetProcessById，拒绝访问时返回“未知进程”
return new FocusTarget(rootOwner, rootOwner, pid, processName, title, DateTimeOffset.Now);
```

补充规则：
- 若捕获结果为 `null`（前台是桌面/自己的窗口/任务栏），**保留上一次有效的 `LastFocusTarget`**，不覆盖。
- 标题为空（如某些游戏/UWP）时照常记录，展示时用进程名兜底。
- 记录 `CapturedAt`，用于日志与失效判断。

### 3.3 有效性校验

```csharp
bool IsStillValid(FocusTarget t) =>
    IsWindow(t.RootOwnerHandle) &&
    IsWindowVisible(t.RootOwnerHandle) &&
    ProcessExists(t.ProcessId) &&
    !IsOwnProcess(t.ProcessId);
```

## 4. 焦点还原（还原到呼出前应用）

### 4.1 主路径

```
1. 隐藏自己的窗口（必须：自己是前台时才有资格把前台交给别人）
2. 若目标窗口最小化 → ShowWindow(hwnd, SW_RESTORE)
3. SetForegroundWindow(hwnd)
4. 校验：GetForegroundWindow() == hwnd 或 GetAncestor(...) == 目标
5. 未成功 → 进入兜底路径
```

### 4.2 兜底路径（前台锁）

Windows 的前台锁（Foreground Lock）阻止非前台进程随意抢焦点。兜底方案：

```csharp
var foregroundThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
var currentThread = GetCurrentThreadId();
AttachThreadInput(foregroundThread, currentThread, true);
try {
    SetForegroundWindow(targetHwnd);
} finally {
    AttachThreadInput(foregroundThread, currentThread, false);
}
```

- 连续尝试 2~3 次，每次间隔 30~50ms；全部失败返回 `FOCUS_RESTORE_FAILED`。
- **不要**用 `keybd_event` 模拟 Alt 键来绕过前台锁（不可靠且可能被安全软件判定异常）。

### 4.3 已知限制

- 目标应用以管理员权限运行，而本程序不是 → UIPI 限制，还原/粘贴可能失败；提示用户手动 `Ctrl+V`。
- 目标处于 UAC 安全桌面 / 全屏独占游戏 → 放弃自动粘贴，仅保留剪贴板。
- 目标窗口已关闭但进程还在（如多标签应用）→ `IsWindow` 判定失败，降级为仅剪贴板。

## 5. 自动粘贴（SendInput Ctrl+V）

前置：`autoPasteToPreviousApp = true`（**默认开启**，设置可关）+ 剪贴板写入成功 + 焦点还原校验通过。

```csharp
// 等待焦点切换稳定（50~80ms，可用 Stopwatch 轮询 GetForegroundWindow）
if (GetForegroundWindow() != target.RootOwnerHandle) return PASTE_FAILED;

var inputs = new INPUT[4];
inputs[0] = Key(VK_CONTROL, down: true);
inputs[1] = Key('V', down: true);
inputs[2] = Key('V', down: false);
inputs[3] = Key(VK_CONTROL, down: false);
SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
```

- `INPUT` 结构体用 `StructLayout(LayoutKind.Sequential)` + 明确 union 字段，保证 x64 下 40 字节正确。
- 发送前再次确认前台窗口，避免把粘贴发到错误的应用。
- 失败/前台不符 → `PASTE_FAILED`，提示“已复制，请手动 Ctrl+V”。
- 目标应用若拦截全局快捷键或需要 `Ctrl+Shift+V`（如终端），本程序不猜测，提示手动粘贴。
- 自动粘贴完成后按 `hideAfterPaste`（默认 true）隐藏窗口，让用户直接看到结果已粘到原应用。
- 自动粘贴默认开启是用户确认的产品决策；首次启动即生效，风险提示写在设置页。

## 6. 剪贴板

| 操作 | 实现 | 失败处理 |
| --- | --- | --- |
| 写入 | `Clipboard.SetDataObject(text, copy: true)`（纯文本） | 捕获 `COMException`（CLIPBRD_E_CANT_OPEN 0x800401D0），50ms 后重试，最多 5 次；仍失败 → `CLIPBOARD_BUSY` |
| 读取 | `Clipboard.ContainsText() ? Clipboard.GetText() : null` | 读取失败静默返回 null（可选功能，不阻塞） |

- 所有调用在 UI 线程（STA）。WPF `Clipboard` 类内部会做重试，但仍需外层兜底。
- 不自动清空剪贴板（后续可加“隐私模式：复制 N 秒后清空”，v1 不做）。

## 7. 窗口外观与行为

### 7.1 窗口属性

| 属性 | 值 | 说明 |
| --- | --- | --- |
| `WindowStyle` | `None` | 无系统标题栏，自绘头部 |
| `ResizeMode` | `NoResize` | 默认 244×209（图示最小），最大 760×620；右下角自定义拖拽手柄调宽度，高度随文本自适应 |
| `AllowsTransparency` | `true` | 透明窗口 + DWM Acrylic 毛玻璃；圆角/阴影由 WPF 根 Border 绘制 |
| `ShowInTaskbar` | `false` | 不占任务栏 |
| `Topmost` | 默认 `true`（可切换） | 默认置顶不被覆盖；点击 📌 或设置页关闭后恢复普通层级 |
| `WindowStartupLocation` | `Manual` | 按目标显示器居中 |
| `ShowActivated` | `true` | 呼出后输入框立即拿到焦点 |

### 7.2 圆角、阴影、Alt+Tab

- 圆角：根 Border `CornerRadius=10`；同时尝试 Win11 DWM 圆角属性（分层窗口可能忽略，不报错）。
- **毛玻璃**：`WindowEffects.TryEnableAcrylic` 调用 `SetWindowCompositionAttribute(ACCENT_ENABLE_ACRYLICBLURBEHIND)`，GradientColor `0xA01E1F22`；失败回退半透明底色。
- **尺寸**：默认 244×209 DIP；`MinWidth=244 / MinHeight=209 / MaxWidth=760 / MaxHeight=620`；`SizeToContent=Height`，内容/译文增高时窗口自动增高，超过上限内部滚动；右下角拖拽手柄只调宽度。
- **字体**：全窗口 JetBrains Mono（本机已装；缺失回退 Cascadia Mono/Consolas/微软雅黑）。
- 阴影：通过 `WindowChrome`（`GlassFrameThickness`/自定义边框）或在 XAML 外层留 1px 边框 + DWM 阴影；具体在 M1 视觉联调时定稿。
- 从 Alt+Tab 隐藏：`SourceInitialized` 时 `GetWindowLongPtr(GWL_EXSTYLE) | WS_EX_TOOLWINDOW` 并 `SetWindowLongPtr`，窗口就不会出现在 Alt+Tab。
- 拖动：头部区域 `MouseLeftButtonDown` → `DragMove()`；双击头部不做最大化。
- 窗口关闭按钮：只 `Hide()`，不 `Close()`（保持实例与状态）。

### 7.3 显示/激活可靠性

```csharp
window.Show();
window.Activate();
SetForegroundWindow(ownHwnd);   // 兜底，保证输入框真的拿到键盘焦点
inputBox.Focus();
inputBox.SelectAll();
```

- 呼出时临时 `Topmost=true` 并 `Activate`，进入 `ApplicationIdle` 后恢复为用户设置值（默认 `true`）；头部 📌 切换后立即保存到 `Ui.AlwaysOnTop`。
- 呼出前若窗口在另一块显示器，按“屏幕居中”重新定位。

## 8. DPI 与多显示器

- `App.manifest` 声明：

```xml
<dpiAwareness xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">PerMonitorV2</dpiAwareness>
<dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true/pm</dpiAware>
```

- .NET 10 的 WPF 原生支持 PerMonitorV2；需在窗口 `DpiChanged` 时重新计算位置与尺寸。
- 定位算法：

```
1. GetCursorPos() → MonitorFromPoint(MONITOR_DEFAULTTONEAREST)
2. GetMonitorInfo() → rcWork（物理像素）
3. 用 GetDpiForWindow/GetDpiForMonitor 得到该显示器缩放比（如 1.25/1.5）
4. 物理像素 → DIP：dip = px / scale
5. 在 rcWork 的 DIP 坐标内居中窗口；若窗口尺寸超过工作区，钳制到边界内
```

- 窗口横跨 DPI 显示器时，以主屏为准，WPF 会自动重排。

## 9. 系统托盘

- 受限环境（用户目录不可写 / 无 Explorer 通知区）下，自动在桌面右下角显示“MonoTranslator 运行中”小徽标：点击呼出窗口，右键可设置/退出，不依赖系统托盘。

- 启动后右下角显示 6 秒启动确认提示（可点击呼出窗口）；即使 Windows 11 把托盘图标放入 `^` 折叠区，也能确认程序已运行。
- 再次运行 exe 不再切换隐藏，而是直接呼出快捷窗口（单实例命令 `show`）。

- 实现：`System.Windows.Forms.NotifyIcon`（`UseWindowsForms=true`），图标来自 `assets/icon.ico` 嵌入资源。
- 菜单项：

| 菜单项 | 行为 |
| --- | --- |
| 呼出翻译（Ctrl+Alt+T） | 同热键（显示/收起） |
| 设置… | 打开设置窗口 |
| 开机自启 | 勾选切换（写 HKCU Run） |
| 关于 | 版本/作者/仓库（M4） |
| 退出 | 退出程序（真正的退出） |

- 双击托盘 = 呼出翻译；右键 = 菜单。
- 退出时必须 `NotifyIcon.Dispose()`，避免托盘残留幽灵图标。
- 托盘不可用（Explorer 崩溃重启）时 `TaskbarCreated` 消息重新注册（WinForms NotifyIcon 自带处理，M3 验证）。

## 10. 开机自启

- 位置：`HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`
- 值名：`MonoTranslator`
- 值数据：带引号的 exe 全路径（例如 `"C:\Apps\MonoTranslator\MonoTranslator.exe"`）
- 读取判断：值存在且指向当前 exe 路径才算开启；路径不一致时视为需要修复（更新为新路径）。
- 不支持以管理员自启（asInvoker 清单）；如需覆盖高权限窗口的自动粘贴，需用户手动以管理员运行（不推荐、不默认）。
- 用户版/移动目录后：程序启动时发现 Run 值路径过期 → 自动更新或提示（M3 实现）。

## 11. 单实例

- 互斥体：`Local\\MonoTranslator.Instance.v1`（当前会话唯一；多用户同时登录互不干扰）。
- 命名管道：`MonoTranslator.Instance.v1`，只允许当前用户访问（`PipeSecurity` 限制 `CurrentUserSid`）。
- 协议：一行 UTF-8 JSON + `\n`：

```json
{"command":"show"}
{"command":"settings"}
```

- 主实例收到 `show` 时：若窗口可见则先隐藏再显示（等价于按热键），并捕获当前前台窗口。
- 超时/连接失败：退化为“已有实例提示后退出”，不阻塞。

## 12. 权限与安全边界

| 项目 | 决策 |
| --- | --- |
| 清单权限 | `asInvoker`（不请求管理员） |
| 高权限目标窗口 | 自动粘贴可能被 UIPI 拒绝 → 降级为“已复制，请手动粘贴” |
| 安全桌面（UAC/锁屏） | 不尝试操作，热键不生效（系统行为） |
| 密钥 | DPAPI（CurrentUser）加密后写 config.json 的 `apiKeyProtected`；明文不落盘、不上传、不写日志 |
| 配置文件 | `%USERPROFILE%\\.monoTranslator\\config.json`；用户主目录不可用时回退 `%APPDATA%\\MonoTranslator\\config.json` |
| 历史记录 | `history.json` 同目录明文保存，默认开、最多 50 条、可关闭/清空；日志不记录历史内容 |
| 文本内容 | 默认不落盘（历史记录开启时仅存 history.json）、不写日志；翻译主流程仅内存处理 |
| 网络 | 只访问用户配置的 BaseUrl（HTTPS 优先；允许本地 Ollama 的 http://127.0.0.1） |

## 13. 资源释放

- `IGlobalHotkeyService.Dispose()`：UnregisterHotKey + 销毁 HwndSource。
- `TrayIconService.Dispose()`：移除图标 + Dispose。
- `SingleInstanceService.Dispose()`：断开管道 + 释放 Mutex。
- `HttpClient`：应用级单例，退出时 Dispose。
- 所有 `CancellationTokenSource` 在退出时 Cancel。
- 历史记录在退出前 flush（异步队列等待完成，超时 500ms 不阻塞退出）。

## 14. 手工集成测试清单（M2/M3 验收用）

| ID | 场景 | 步骤 | 预期 |
| --- | --- | --- | --- |
| W-01 | 热键呼出 | 记事本中按 Ctrl+Alt+T | 窗口居中于屏幕并聚焦输入框 |
| W-02 | 热键收起 | 再按 Ctrl+Alt+T | 窗口隐藏，焦点回到记事本 |
| W-03 | 焦点记录 | 在浏览器/编辑器/资源管理器分别呼出 | 关闭后焦点回到对应应用 |
| W-04 | 热键冲突 | 用另一程序占用 Ctrl+Alt+T 后启动 | 托盘提示冲突，托盘仍可呼出 |
| W-05 | 多显示器 | 鼠标移到副屏后呼出 | 窗口仍居中于主屏，不跨屏 |
| W-06 | 不同 DPI | 主屏 100%、副屏 150% 来回呼出 | 窗口大小/位置正确，文字清晰 |
| W-07 | 自动粘贴 | 在记事本中呼出→翻译→译文区按 Enter | 窗口隐藏，记事本中粘贴出译文 |
| W-08 | 目标已关闭 | 呼出后关闭原应用再完成翻译 | 不崩溃，提示仅剪贴板 |
| W-09 | 高权限目标 | 对管理员权限的记事本自动粘贴 | 提示手动粘贴，剪贴板有内容 |
| W-10 | 剪贴板占用 | 用剪贴板占用工具锁住后翻译 | 提示复制失败，可手动复制 |
| W-11 | 单实例 | 连按两次 exe | 只有一个进程，第二次驱动第一次呼出 |
| W-12 | 开机自启 | 勾选自启→注销→登录 | 托盘出现、无窗口弹出 |
| W-13 | 托盘退出 | 托盘菜单退出→再启动 | 进程干净退出；再次启动正常 |
| W-14 | 休眠唤醒 | 睡眠→唤醒→按热键 | 热键仍有效 |
| W-15 | IME 组词 | 中文输入法组词中按 Enter | 只确认候选词，不触发翻译 |
| W-16 | 用户目录配置 | 正常启动 | 配置写入 `%USERPROFILE%\\.monoTranslator\\config.json`；主目录不可用才回退 `%APPDATA%` |
| W-17 | 历史记录 | 连续翻译 3 次后打开历史面板 | 显示 3 条，可回填；清空后为空 |
| W-18 | 自动粘贴默认开 | 全新配置下首次翻译完成 | 自动复制；译文区 Enter 后自动粘回原应用（默认开） |
| W-19 | Coder 最小尺寸 | 呼出窗口 | 244×209 居中，行号 1–7/语气/占位可见 |
| W-20 | Coder 自适应 | 输入多行文本 / 译文变长 | 窗口高度自动增长；拖右下角加宽；超过 760×620 内部滚动 |
| W-21 | 毛玻璃 | 呼出窗口 | 背景呈 Acrylic 模糊；不支持时回退半透明深色 |
