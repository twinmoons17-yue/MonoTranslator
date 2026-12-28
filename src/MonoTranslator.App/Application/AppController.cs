using System.Windows;
using MonoTranslator.App.Infrastructure;
using MonoTranslator.App.Platform;
using MonoTranslator.App.ViewModels;
using MonoTranslator.App.Views;
using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Settings;

namespace MonoTranslator.App;

/// <summary>应用总控：热键、托盘、窗口、翻译会话与关闭后粘贴。</summary>
public sealed class AppController : IDisposable
{
    private readonly IAppLogger _logger;
    private readonly IAppSettingsStore _settingsStore;
    private readonly IApiKeyStore _apiKeyStore;
    private readonly IClipboardService _clipboard;
    private readonly IForegroundWindowService _foreground;
    private readonly IAutoPasteService _autoPaste;
    private readonly IGlobalHotkeyService _hotkey;
    private readonly SingleInstanceService _singleInstance;
    private readonly TranslationSessionController _session;
    private readonly IHistoryStore _historyStore;
    private readonly IStartupRegistrationService _startupRegistration;
    private readonly SelectionCaptureService _selectionCapture;

    private TrayIconService? _tray;
    private QuickTranslateWindow? _quickWindow;
    private QuickTranslateViewModel? _quickViewModel;
    private SettingsWindow? _settingsWindow;
    private FirstRunWindow? _firstRunWindow;
    private RunningBadgeWindow? _runningBadge;
    private FocusTarget? _lastFocusTarget;
    private bool _showInProgress;
    private bool _disposed;

    public AppController(
        IAppLogger logger,
        IAppSettingsStore settingsStore,
        IApiKeyStore apiKeyStore,
        IClipboardService clipboard,
        IForegroundWindowService foreground,
        IAutoPasteService autoPaste,
        IGlobalHotkeyService hotkey,
        SingleInstanceService singleInstance,
        TranslationSessionController session,
        IHistoryStore historyStore,
        IStartupRegistrationService startupRegistration)
    {
        _logger = logger;
        _settingsStore = settingsStore;
        _apiKeyStore = apiKeyStore;
        _clipboard = clipboard;
        _foreground = foreground;
        _autoPaste = autoPaste;
        _hotkey = hotkey;
        _singleInstance = singleInstance;
        _session = session;
        _historyStore = historyStore;
        _startupRegistration = startupRegistration;
        _selectionCapture = new SelectionCaptureService(logger);

        _hotkey.Pressed += OnHotkeyPressed;
        _singleInstance.CommandReceived += OnSingleInstanceCommand;
    }

    public void Start()
    {
        try
        {
            _tray = new TrayIconService(_logger, ShowQuickWindow, ShowSettingsWindow, Shutdown);
        }
        catch (Exception ex)
        {
            _logger.Error("托盘图标初始化失败，继续以无托盘模式运行", ex);
        }

        RegisterHotkey();
        _logger.Info("MonoTranslator 已就绪（托盘后台运行）");
        StartupToastWindow.ShowToast(_logger, ShowQuickWindow, AppPaths.IsFallbackConfigDirectory);

        // 受限环境没有可用的系统托盘（Explorer 通知区）时，用桌面右下角小徽标代替托盘。
        if (AppPaths.IsFallbackConfigDirectory || _tray is null)
        {
            ShowRunningBadge();
        }
    }

    public void ToggleQuickWindow()
    {
        if (_quickWindow?.IsVisible == true)
        {
            HideQuickWindow();
        }
        else
        {
            ShowQuickWindow();
        }
    }

    public void ShowQuickWindow() => _ = ShowQuickWindowAsync();

    /// <summary>呼出前尝试捕获前台应用中选中的文本；有选中文本时填入 Content 并自动翻译为中文。</summary>
    public async Task ShowQuickWindowAsync()
    {
        // 捕获期间窗口还没显示，用户可能连按热键再次触发；不防重入会并发多个捕获任务，
        // 同时读写剪贴板 / 反复调用 OnShown 清空输入。
        if (_disposed || _showInProgress) return;
        _showInProgress = true;
        try
        {
            var captured = _foreground.Capture();
            if (captured is { } focus) _lastFocusTarget = focus;

            string? selection = null;
            var shown = false;

            void ShowWindow()
            {
                if (_disposed) return;
                EnsureQuickWindow();
                _quickViewModel?.OnShown();
                _quickWindow!.ShowAndActivate(focusContent: false);
                shown = true;
            }

            // 前台是桌面 / 任务栏 / 本程序自己的窗口时（Capture 返回 null）没有可供复制的选区，
            // 直接跳过，避免无谓地等待捕获超时、注入 Ctrl+C 或触碰剪贴板。
            if (captured is not null)
            {
                try
                {
                    // 发出 Ctrl+C 后由回调立刻把窗口显示出来（不再等剪贴板轮询结束）；
                    // 捕获到文本后再填进 Content。
                    selection = await _selectionCapture.TryCaptureAsync(ShowWindow).ConfigureAwait(true);
                }
                catch (Exception ex)
                {
                    _logger.Warn("读取选中文本失败（忽略，按普通呼出处理）", ex);
                }
            }

            if (_disposed) return;

            if (!shown)
            {
                ShowWindow();
            }

            if (!string.IsNullOrWhiteSpace(selection))
            {
                _quickViewModel?.ApplyCapturedSelection(selection);
                _quickWindow?.FocusContentBox();
            }
        }
        finally
        {
            _showInProgress = false;
        }
    }

    public void HideQuickWindow(bool restoreFocus = true)
    {
        if (_quickWindow is null) return;

        var wasVisible = _quickWindow.IsVisible;
        RememberQuickWindowPosition();
        _quickWindow.Hide();
        _ = SaveSettingsSafeAsync();

        if (wasVisible && restoreFocus && _settingsStore.Current.Behavior.RestoreFocusOnHide && _lastFocusTarget is { } target)
        {
            if (!_foreground.TryActivate(target))
            {
                _logger.Warn("还原前台窗口失败");
            }
        }
    }

    /// <summary>Enter / 绿点：关闭窗口后按开关决定是否自动粘贴回原应用。</summary>
    public async Task HideForCloseAsync(bool pasteRequested)
    {
        var target = _lastFocusTarget;
        var shouldPaste = pasteRequested && _settingsStore.Current.Behavior.AutoPasteToPreviousApp;

        HideQuickWindow(restoreFocus: !shouldPaste);
        await SaveSettingsSafeAsync().ConfigureAwait(true);

        if (!shouldPaste) return;

        if (target is not { } focusTarget || !_foreground.IsStillValid(focusTarget))
        {
            // 原窗口已失效时不再弹托盘通知，避免每次翻译后被提示打断。
            _logger.Info("自动粘贴跳过：原窗口已不可用，结果仍在剪贴板");
            return;
        }

        var result = await _autoPaste.PasteAsync(focusTarget).ConfigureAwait(true);
        if (!result.Success)
        {
            _logger.Warn($"自动粘贴失败（不弹通知，结果仍在剪贴板）：{result.ErrorCode} {result.ErrorMessage}");
        }
    }

    public void ShowSettingsWindow()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        var viewModel = new SettingsViewModel(
            _settingsStore,
            _apiKeyStore,
            _historyStore,
            _startupRegistration,
            _logger);

        _settingsWindow = new SettingsWindow(viewModel, _logger);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        viewModel.Saved += OnSettingsSaved;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    /// <summary>首次启动引导：无可用 API Key 时展示 Coder 风格引导窗。</summary>
    private void ShowRunningBadge()
    {
        if (_runningBadge is not null) return;

        _runningBadge = new RunningBadgeWindow(ShowQuickWindow, ShowSettingsWindow, Shutdown);
        _runningBadge.Closed += (_, _) => _runningBadge = null;
        _runningBadge.Show();
        _logger.Info("受限环境：已显示桌面“运行中”徽标（替代系统托盘）");
    }

    public void ShowOnboarding()
    {
        if (_firstRunWindow is not null)
        {
            _firstRunWindow.Activate();
            return;
        }

        _firstRunWindow = new FirstRunWindow(_settingsStore, _apiKeyStore, _logger, ShowQuickWindow);
        _firstRunWindow.Closed += (_, _) => _firstRunWindow = null;
        _firstRunWindow.Show();
        _firstRunWindow.Activate();
    }

    private void OnSettingsSaved(object? sender, EventArgs e)
    {
        RegisterHotkey();
        ResetQuickWindow();
    }

    private void ResetQuickWindow()
    {
        if (_quickWindow is null) return;
        RememberQuickWindowPosition();
        _quickWindow.Close();
        _quickViewModel?.Dispose();
        _quickWindow = null;
        _quickViewModel = null;
    }

    public void Shutdown()
    {
        Dispose();
        System.Windows.Application.Current.Shutdown();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _hotkey.Pressed -= OnHotkeyPressed;
        _singleInstance.CommandReceived -= OnSingleInstanceCommand;
        _session.Cancel();
        _hotkey.Dispose();

        _tray?.Dispose();
        _tray = null;

        RememberQuickWindowPosition();
        _runningBadge?.Close();
        _runningBadge = null;
        _quickWindow?.Close();
        _quickWindow = null;
        _settingsWindow?.Close();
        _settingsWindow = null;

        try
        {
            _settingsStore.SaveAsync(_settingsStore.Current).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _logger.Warn("退出时保存设置失败", ex);
        }
    }

    private void RememberQuickWindowPosition()
    {
        if (_quickWindow is null) return;
        if (double.IsNaN(_quickWindow.Left) || double.IsNaN(_quickWindow.Top)) return;
        _settingsStore.Current.Ui.WindowLeft = _quickWindow.Left;
        _settingsStore.Current.Ui.WindowTop = _quickWindow.Top;
    }

    private void EnsureQuickWindow()
    {
        if (_quickWindow is not null) return;

        _quickViewModel = new QuickTranslateViewModel(
            _settingsStore.Current,
            _settingsStore,
            _clipboard,
            _session,
            _logger,
            HideForCloseAsync,
            ShowSettingsWindow,
            _historyStore);

        _quickWindow = new QuickTranslateWindow(_quickViewModel);
    }

    private async Task SaveSettingsSafeAsync()
    {
        try
        {
            await _settingsStore.SaveAsync(_settingsStore.Current).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _logger.Warn("保存设置失败", ex);
        }
    }

    private void RegisterHotkey()
    {
        var settings = _settingsStore.Current;
        if (!settings.Hotkey.Enabled)
        {
            _logger.Info("全局热键已在设置中关闭");
            return;
        }

        if (!HotkeyGesture.TryParse(settings.Hotkey.Gesture, out var gesture, out var parseError))
        {
            _logger.Warn($"热键配置非法：{parseError}");
            _tray?.ShowBalloon("快捷键无效", parseError ?? "请到设置中修改快捷键");
            return;
        }

        var result = _hotkey.TryRegister(gesture);
        if (!result.Success)
        {
            _tray?.ShowBalloon("快捷键冲突", result.ErrorMessage ?? "请到设置中更换快捷键");
            _logger.Warn($"热键注册失败：{result.ErrorCode} {result.ErrorMessage}");
            return;
        }

        _tray?.UpdateHotkeyHint(gesture.ToString());
    }

    private void OnHotkeyPressed(object? sender, EventArgs e) => ToggleQuickWindow();

    private void OnSingleInstanceCommand(object? sender, string command)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            if (command.Equals("settings", StringComparison.OrdinalIgnoreCase))
            {
                ShowSettingsWindow();
            }
            else
            {
                // 再次运行 exe：明确呼出窗口，而不是切换（避免用户想确认运行状态时反而隐藏）。
                ShowQuickWindow();
            }
        });
    }
}
