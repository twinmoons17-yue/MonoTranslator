using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using MonoTranslator.App.Infrastructure;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Platform;

/// <summary>托盘图标与菜单（WinForms NotifyIcon）+ Windows 11 图标常驻显示引导。</summary>
public sealed class TrayIconService : IDisposable
{
    private readonly IAppLogger _logger;
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _hotkeyHintItem;
    private readonly string _iconPath;
    private bool _trayHintShown;

    public TrayIconService(IAppLogger logger, Action showQuickWindow, Action showSettings, Action exit)
    {
        _logger = logger;
        _iconPath = Path.Combine(AppPaths.AppDirectory, "icon.ico");

        var menu = new ContextMenuStrip();
        var showItem = new ToolStripMenuItem("呼出翻译");
        showItem.Click += (_, _) => showQuickWindow();
        menu.Items.Add(showItem);

        _hotkeyHintItem = new ToolStripMenuItem("快捷键：Ctrl+Alt+T") { Enabled = false };
        menu.Items.Add(_hotkeyHintItem);
        menu.Items.Add(new ToolStripSeparator());

        var settingsItem = new ToolStripMenuItem("设置…");
        settingsItem.Click += (_, _) => showSettings();
        menu.Items.Add(settingsItem);

        menu.Items.Add(new ToolStripSeparator());
        var trayHelpItem = new ToolStripMenuItem("托盘图标不显示？");
        trayHelpItem.Click += (_, _) => ShowTrayHelp();
        menu.Items.Add(trayHelpItem);

        var aboutItem = new ToolStripMenuItem("关于 MonoTranslator…");
        aboutItem.Click += (_, _) => ShowAbout();
        menu.Items.Add(aboutItem);

        menu.Items.Add(new ToolStripSeparator());
        var exitItem = new ToolStripMenuItem("退出");
        exitItem.Click += (_, _) => exit();
        menu.Items.Add(exitItem);

        var icon = LoadIcon(out var iconDescription);
        _notifyIcon = new NotifyIcon
        {
            Text = "MonoTranslator",
            Icon = icon,
            Visible = true,
            ContextMenuStrip = menu
        };
        _notifyIcon.DoubleClick += (_, _) => showQuickWindow();

        _logger.Info($"托盘图标已创建：{iconDescription}");
        _ = PromoteTrayIconAsync();
    }

    public void UpdateHotkeyHint(string gesture)
    {
        _hotkeyHintItem.Text = $"快捷键：{gesture}";
    }

    public void ShowBalloon(string title, string message)
    {
        try
        {
            _notifyIcon.ShowBalloonTip(5000, title, message, ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            _logger.Warn("托盘气泡显示失败", ex);
        }
    }

    /// <summary>Windows 11 默认把新图标放进 ^ 折叠区；尝试改为常驻显示，并给用户可操作提示。</summary>
    private async Task PromoteTrayIconAsync()
    {
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await Task.Delay(attempt == 0 ? 1200 : 2500);
            if (TrayIconPromoter.TryPromote(_logger))
            {
                _logger.Info("托盘图标已确认常驻显示");
                return;
            }
        }

        _logger.Warn("Windows 托盘设置中暂未找到本程序项，图标可能位于任务栏 ^ 折叠区");

        var hintMarker = Path.Combine(AppPaths.ConfigDirectory, "tray-hint.shown");
        if (File.Exists(hintMarker)) return;

        try
        {
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
            {
                if (_trayHintShown) return;
                _trayHintShown = true;
                ShowBalloon("MonoTranslator 已在后台运行",
                    "如果任务栏没有图标：点击任务栏 ^ 展开，把 MonoTranslator 拖到任务栏；也可再次双击程序呼出窗口。");
            });

            await File.WriteAllTextAsync(hintMarker, "1");
        }
        catch (Exception ex)
        {
            _logger.Warn("显示托盘提示失败（应用可能正在退出）", ex);
        }
    }

    private static void ShowAbout()
    {
        var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";
        System.Windows.MessageBox.Show(
            $"MonoTranslator {version}\n\n作者：单面性拾月 / Monotober\n\n快速翻译工具 · Coder 风格毛玻璃窗口 · DeepSeek 兼容 API",
            "关于 MonoTranslator",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Information);
    }

    private void ShowTrayHelp()
    {
        _ = PromoteTrayIconAsync();

        var result = System.Windows.MessageBox.Show(
            "Windows 11 默认会把新应用的托盘图标收进任务栏的 ^ 折叠区。\n\n" +
            "1. 点击任务栏上的 ^（显示隐藏的图标）\n" +
            "2. 找到 MonoTranslator，按住拖到任务栏\n" +
            "3. 或在「设置 → 个性化 → 任务栏 → 其他系统托盘图标」中打开 MonoTranslator\n\n" +
            "即使托盘图标被隐藏，也可以再次双击 MonoTranslator.exe 呼出翻译窗口。\n\n" +
            "是否现在打开任务栏设置？",
            "MonoTranslator 托盘图标",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Information);

        if (result != System.Windows.MessageBoxResult.Yes) return;

        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:taskbar") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _logger.Warn("打开任务栏设置失败", ex);
        }
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }

    private static Icon LoadIcon(out string description)
    {
        try
        {
            var path = Path.Combine(AppPaths.AppDirectory, "icon.ico");
            if (File.Exists(path))
            {
                var icon = new Icon(path, new Size(16, 16));
                description = $"icon.ico ({icon.Width}x{icon.Height})";
                return icon;
            }

            description = "icon.ico 不存在，使用系统默认图标";
        }
        catch
        {
            description = "icon.ico 读取失败，使用系统默认图标";
        }

        return SystemIcons.Application;
    }
}
