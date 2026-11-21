using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MonoTranslator.App.Platform;

/// <summary>把窗口放到鼠标所在显示器的工作区居中，并启用圆角/隐藏 Alt+Tab。</summary>
public static class WindowPlacement
{
    /// <summary>把窗口置于主屏工作区中心（默认位置）。</summary>
    public static void CenterOnPrimaryScreen(Window window)
    {
        var workArea = SystemParameters.WorkArea;
        var width = window.ActualWidth > 0 ? window.ActualWidth : window.Width;
        var height = window.ActualHeight > 0 ? window.ActualHeight : Math.Max(window.MinHeight, 209);

        if (double.IsNaN(width) || width <= 0) width = 244;
        if (double.IsNaN(height) || height <= 0) height = 209;

        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = workArea.Left + Math.Max(0, (workArea.Width - width) / 2);
        window.Top = workArea.Top + Math.Max(0, (workArea.Height - height) / 2);
    }

    /// <summary>呼出时尽量把窗口拉到前台（后台启动时 Activate 可能被系统拒绝）。</summary>
    public static void BringToForeground(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            var foreground = NativeMethods.GetForegroundWindow();
            var foregroundThread = foreground == IntPtr.Zero
                ? 0
                : NativeMethods.GetWindowThreadProcessId(foreground, out _);
            var currentThread = NativeMethods.GetCurrentThreadId();
            var attached = false;

            if (foregroundThread != 0 && foregroundThread != currentThread)
            {
                attached = NativeMethods.AttachThreadInput(currentThread, foregroundThread, true);
            }

            _ = NativeMethods.SetForegroundWindow(hwnd);
            window.Activate();

            if (attached)
            {
                _ = NativeMethods.AttachThreadInput(currentThread, foregroundThread, false);
            }
        }
        catch
        {
            // 前台切换失败不影响窗口显示
        }
    }

    public static void ApplyWindowChrome(Window window)
    {
        var hwnd = new WindowInteropHelper(window).EnsureHandle();

        // Win11 圆角（Win10 忽略失败）
        var preference = NativeMethods.DwmwcpRound;
        _ = NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DwmwaWindowCornerPreference, ref preference, sizeof(int));

        // 不出现在 Alt+Tab
        var exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GwlExStyle).ToInt64();
        exStyle |= NativeMethods.WsExToolWindow;
        _ = NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GwlExStyle, new IntPtr(exStyle));
    }
}
