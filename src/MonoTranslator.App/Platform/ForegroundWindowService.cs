using System.Diagnostics;
using System.Text;
using System.Threading;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Platform;

/// <summary>捕获呼出前的前台窗口，并在需要时还原焦点。</summary>
public sealed class ForegroundWindowService : IForegroundWindowService
{
    private static readonly HashSet<string> ShellWindowClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "TaskListThumbnailWnd"
    };

    public FocusTarget? Capture()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;
        if (IsOwnProcessWindow(hwnd)) return null;

        var rootOwner = NativeMethods.GetAncestor(hwnd, NativeMethods.GaRootOwner);
        if (rootOwner == IntPtr.Zero) rootOwner = hwnd;
        if (IsOwnProcessWindow(rootOwner)) return null;

        var className = GetClassName(rootOwner);
        if (ShellWindowClasses.Contains(className)) return null;

        NativeMethods.GetWindowThreadProcessId(rootOwner, out var processId);
        if (processId == 0 || processId == (uint)Environment.ProcessId) return null;

        var title = GetWindowTitle(rootOwner);
        var processName = GetProcessName((int)processId);

        return new FocusTarget(
            rootOwner,
            rootOwner,
            (int)processId,
            processName,
            title,
            DateTimeOffset.Now);
    }

    public bool TryActivate(FocusTarget target)
    {
        if (!IsStillValid(target)) return false;

        var hwnd = target.RootOwnerHandle;
        if (NativeMethods.IsIconic(hwnd))
        {
            NativeMethods.ShowWindow(hwnd, NativeMethods.SwRestore);
        }

        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (NativeMethods.SetForegroundWindow(hwnd) && IsForegroundTarget(hwnd)) return true;

            var foreground = NativeMethods.GetForegroundWindow();
            var foregroundThread = NativeMethods.GetWindowThreadProcessId(foreground, out _);
            var currentThread = NativeMethods.GetCurrentThreadId();
            if (foregroundThread != currentThread)
            {
                NativeMethods.AttachThreadInput(foregroundThread, currentThread, true);
                try
                {
                    NativeMethods.SetForegroundWindow(hwnd);
                }
                finally
                {
                    NativeMethods.AttachThreadInput(foregroundThread, currentThread, false);
                }
            }

            if (IsForegroundTarget(hwnd)) return true;
            Thread.Sleep(40);
        }

        return IsForegroundTarget(hwnd);
    }

    public bool IsStillValid(FocusTarget target)
    {
        if (target.RootOwnerHandle == IntPtr.Zero) return false;
        if (!NativeMethods.IsWindow(target.RootOwnerHandle)) return false;
        if (!NativeMethods.IsWindowVisible(target.RootOwnerHandle)) return false;

        try
        {
            using var _ = Process.GetProcessById(target.ProcessId);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsForegroundTarget(IntPtr hwnd)
    {
        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground == hwnd) return true;
        var root = NativeMethods.GetAncestor(foreground, NativeMethods.GaRootOwner);
        return root == hwnd;
    }

    private static bool IsOwnProcessWindow(IntPtr hwnd)
    {
        NativeMethods.GetWindowThreadProcessId(hwnd, out var processId);
        return processId == (uint)Environment.ProcessId;
    }

    private static string GetClassName(IntPtr hwnd)
    {
        var buffer = new StringBuilder(256);
        NativeMethods.GetClassName(hwnd, buffer, buffer.Capacity);
        return buffer.ToString();
    }

    private static string GetWindowTitle(IntPtr hwnd)
    {
        var length = NativeMethods.GetWindowTextLength(hwnd);
        if (length <= 0) return string.Empty;

        var buffer = new StringBuilder(Math.Min(length + 1, 512));
        NativeMethods.GetWindowText(hwnd, buffer, buffer.Capacity);
        return buffer.ToString();
    }

    private static string GetProcessName(int processId)
    {
        try
        {
            return Process.GetProcessById(processId).ProcessName;
        }
        catch
        {
            return "未知进程";
        }
    }
}
