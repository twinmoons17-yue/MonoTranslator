using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using Key = System.Windows.Input.Key;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Keyboard = System.Windows.Input.Keyboard;
using ModifierKeys = System.Windows.Input.ModifierKeys;
using MonoTranslator.App.Infrastructure;
using MonoTranslator.App.Platform;
using MonoTranslator.App.ViewModels;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;
    private readonly IAppLogger _logger;

    public SettingsWindow(SettingsViewModel viewModel, IAppLogger logger)
    {
        _viewModel = viewModel;
        _logger = logger;
        InitializeComponent();
        DataContext = viewModel;
        BrandIcon.Source = Infrastructure.BrandAssets.LoadIcon();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        var key = await _viewModel.GetStoredKeyAsync();
        KeyBox.Password = key ?? string.Empty;
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        WindowPlacement.ApplyWindowChrome(this);
        WindowEffects.TryEnableAcrylic(this);
    }

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        Close();
        e.Handled = true;
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void HotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            return;
        }

        var modifiers = Keyboard.Modifiers;
        if (modifiers == ModifierKeys.None && key is < Key.F1 or > Key.F24)
        {
            _viewModel.StatusText = "⚠ 请至少按下一个修饰键（Ctrl/Alt/Shift/Win）";
            return;
        }

        var keyName = GetKeyName(key);
        if (keyName is null) return;

        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(keyName);
        _viewModel.TrySetHotkey(string.Join("+", parts));
    }

    private static string? GetKeyName(Key key)
    {
        if (key is >= Key.A and <= Key.Z) return key.ToString();
        if (key is >= Key.D0 and <= Key.D9) return ((char)('0' + (key - Key.D0))).ToString();
        if (key is >= Key.F1 and <= Key.F24) return key.ToString();
        return key switch
        {
            Key.Space => "Space",
            Key.Enter => "Enter",
            Key.Tab => "Tab",
            Key.Escape => "Esc",
            Key.Up => "Up",
            Key.Down => "Down",
            Key.Left => "Left",
            Key.Right => "Right",
            Key.Home => "Home",
            Key.End => "End",
            Key.PageUp => "PageUp",
            Key.PageDown => "PageDown",
            _ => null
        };
    }

    private async void TestConnectionButton_Click(object sender, RoutedEventArgs e)
        => await _viewModel.TestConnectionAsync(KeyBox.Password);

    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var ok = await _viewModel.SaveAsync(KeyBox.Password);
        if (ok) Close();
    }

    private async void ClearKeyButton_Click(object sender, RoutedEventArgs e)
    {
        var result = System.Windows.MessageBox.Show(
            "确定清除已保存的 API Key？清除后需要重新填写才能翻译。",
            "MonoTranslator",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        await _viewModel.ClearStoredKeyAsync();
        KeyBox.Clear();
    }

    private async void ClearHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        var result = System.Windows.MessageBox.Show(
            "确定清空全部历史记录？此操作不可恢复。",
            "MonoTranslator",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        await _viewModel.ClearHistoryAsync();
    }

    private void RepairTrayButton_Click(object sender, RoutedEventArgs e)
    {
        var promoted = TrayIconPromoter.TryPromote(_logger);
        var result = System.Windows.MessageBox.Show(
            promoted
                ? "已尝试将 MonoTranslator 设为常驻托盘图标。\n\n如果任务栏仍没有图标：\n1. 点击任务栏 ^ 展开隐藏图标\n2. 把 MonoTranslator 拖到任务栏\n3. 或在 设置 → 个性化 → 任务栏 → 其他系统托盘图标 中开启\n\n是否打开任务栏设置？"
                : "暂时无法修改托盘设置（可能被系统策略限制）。\n\n你也可以直接再运行一次 exe，它会直接呼出翻译窗口。\n\n是否打开任务栏设置？",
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

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = AppPaths.ConfigDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _logger.Warn("打开数据目录失败", ex);
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
    private void CancelButton_Click(object sender, RoutedEventArgs e) => Close();
}
