using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using MonoTranslator.App.Infrastructure;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Views;

/// <summary>启动确认小提示：即使 Windows 11 把托盘图标藏在 ^ 里，也能确认程序已在后台运行。</summary>
public partial class StartupToastWindow : Window
{
    public StartupToastWindow()
    {
        InitializeComponent();
        PositionBottomRight();
        Loaded += OnLoaded;
    }

    private Action? _onClick;

    public static void ShowToast(IAppLogger logger, Action? onClick = null, bool restricted = false)
    {
        try
        {
            var toast = new StartupToastWindow { _onClick = onClick };
            if (restricted)
            {
                toast.HintText.Text = "受限启动：系统托盘不可用；请从资源管理器运行";
            }
            toast.Show();
        }
        catch (Exception ex)
        {
            logger.Warn("启动提示窗口显示失败（不影响后台运行）", ex);
        }
    }

    private void PositionBottomRight()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - Width - 16;
        Top = workArea.Bottom - Height - 16;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        PositionBottomRight();

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Close();
        };
        timer.Start();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _onClick?.Invoke();
        Close();
    }
}