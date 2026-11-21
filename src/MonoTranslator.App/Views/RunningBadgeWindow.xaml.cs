using System.Windows;
using System.Windows.Input;
using MonoTranslator.App.Infrastructure;

namespace MonoTranslator.App.Views;

/// <summary>无系统托盘时的桌面运行状态徽标：常驻右下角，点击呼出窗口，右键菜单退出。</summary>
public partial class RunningBadgeWindow : Window
{
    private readonly Action _showQuickWindow;
    private readonly Action _showSettings;
    private readonly Action _exit;

    public RunningBadgeWindow(Action showQuickWindow, Action showSettings, Action exit)
    {
        _showQuickWindow = showQuickWindow;
        _showSettings = showSettings;
        _exit = exit;
        InitializeComponent();
        Loaded += (_, _) => PositionBottomRight();
    }

    private void PositionBottomRight()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - Width - 12;
        Top = workArea.Bottom - Height - 12;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            _showQuickWindow();
        }
    }

    private void Open_Click(object sender, RoutedEventArgs e) => _showQuickWindow();
    private void Settings_Click(object sender, RoutedEventArgs e) => _showSettings();
    private void Exit_Click(object sender, RoutedEventArgs e) => _exit();
}
