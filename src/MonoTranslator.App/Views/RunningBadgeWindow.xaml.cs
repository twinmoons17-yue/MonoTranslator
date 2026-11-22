using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Point = System.Windows.Point;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Cursors = System.Windows.Input.Cursors;

namespace MonoTranslator.App.Views;

/// <summary>无系统托盘时的桌面运行状态徽标：可拖动，单击呼出窗口，右键菜单退出。</summary>
public partial class RunningBadgeWindow : Window
{
    private readonly Action _showQuickWindow;
    private readonly Action _showSettings;
    private readonly Action _exit;

    private Point _dragStartScreen;
    private Point _windowStart;
    private bool _pointerDown;
    private bool _dragging;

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

    private void Window_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;

        _pointerDown = true;
        _dragging = false;
        _dragStartScreen = PointToScreen(e.GetPosition(this));
        _windowStart = new Point(Left, Top);
        CaptureMouse();
        e.Handled = true;
    }

    private void Window_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_pointerDown || e.LeftButton != MouseButtonState.Pressed) return;

        var current = PointToScreen(e.GetPosition(this));
        var dpi = VisualTreeHelper.GetDpi(this);
        var dx = (current.X - _dragStartScreen.X) / dpi.DpiScaleX;
        var dy = (current.Y - _dragStartScreen.Y) / dpi.DpiScaleY;

        if (!_dragging && (Math.Abs(dx) > 3 || Math.Abs(dy) > 3))
        {
            _dragging = true;
            Cursor = Cursors.SizeAll;
        }

        if (_dragging)
        {
            Left = _windowStart.X + dx;
            Top = _windowStart.Y + dy;
        }

        e.Handled = true;
    }

    private void Window_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_pointerDown) return;

        var wasDragging = _dragging;
        _pointerDown = false;
        _dragging = false;
        Cursor = Cursors.Arrow;
        ReleaseMouseCapture();

        // 没有发生拖动时保持原来的“单击呼出窗口”行为。
        if (!wasDragging) _showQuickWindow();
        e.Handled = true;
    }

    private void Open_Click(object sender, RoutedEventArgs e) => _showQuickWindow();
    private void Settings_Click(object sender, RoutedEventArgs e) => _showSettings();
    private void Exit_Click(object sender, RoutedEventArgs e) => _exit();
}
