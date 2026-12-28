using System.Diagnostics;
using System.Runtime.InteropServices;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Platform;

/// <summary>在呼出界面前通过 Ctrl+C + 剪贴板回读当前前台应用中选中的文本，随后恢复原剪贴板内容。</summary>
public sealed class SelectionCaptureService
{
    private const int PollIntervalMilliseconds = 25;
    private const int MaxPollAttempts = 12; // 约 300ms
    private const int ModifierReleaseTimeoutMilliseconds = 600;

    private static readonly ushort[] ModifierKeys =
    {
        NativeMethods.VkShift, NativeMethods.VkControl, NativeMethods.VkMenu,
        NativeMethods.VkLWin, NativeMethods.VkRWin
    };

    private readonly IAppLogger _logger;

    public SelectionCaptureService(IAppLogger logger)
    {
        _logger = logger;
    }

    public async Task<string?> TryCaptureAsync(CancellationToken cancellationToken = default)
    {
        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground == IntPtr.Zero) return null;
        NativeMethods.GetWindowThreadProcessId(foreground, out var processId);
        if (processId == 0 || processId == (uint)Environment.ProcessId) return null;

        // 热键（默认 Ctrl+Alt+T）触发时修饰键往往还按着：立即注入 Ctrl+C 会被前台应用
        // 当作 Ctrl+Alt+C 之类的组合键而不会复制。先等用户松开修饰键再注入。
        if (!await WaitForModifiersReleasedAsync(cancellationToken).ConfigureAwait(true))
        {
            _logger.Info("选中文本捕获：修饰键持续按住，跳过捕获");
            return null;
        }

        var previous = TryGetClipboardData();
        var previousText = TryGetClipboardText();
        var sequenceBefore = NativeMethods.GetClipboardSequenceNumber();
        var clipboardChanged = false;
        string? captured = null;

        try
        {
            var inputs = new[]
            {
                NativeMethods.CreateKeyInput(NativeMethods.VkControl, up: false),
                NativeMethods.CreateKeyInput(NativeMethods.VkC, up: false),
                NativeMethods.CreateKeyInput(NativeMethods.VkC, up: true),
                NativeMethods.CreateKeyInput(NativeMethods.VkControl, up: true)
            };

            var sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeMethods.INPUT>());
            if (sent != inputs.Length)
            {
                _logger.Warn($"选中文本捕获：SendInput 只发送了 {sent}/{inputs.Length} 个事件（Win32Error={Marshal.GetLastWin32Error()}）");
                return null;
            }

            for (var i = 0; i < MaxPollAttempts; i++)
            {
                await Task.Delay(PollIntervalMilliseconds, cancellationToken).ConfigureAwait(true);
                if (NativeMethods.GetClipboardSequenceNumber() == sequenceBefore) continue;

                clipboardChanged = true;
                var text = TryGetClipboardText();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    captured = text.Trim();
                    break;
                }
            }

            if (captured is not null)
            {
                _logger.Info($"已捕获选中文本（{captured.Length} 字符）");
            }

            return captured;
        }
        catch (Exception ex)
        {
            _logger.Warn("捕获选中文本失败", ex);
            return null;
        }
        finally
        {
            // 只有剪贴板确实被本次 Ctrl+C 改过、且复制出的文本与原剪贴板文本不同时才恢复。
            // 之前无论成败都 SetDataObject(previous) 会无故重写用户的剪贴板（甚至损坏富文本/文件等格式）。
            var sameAsPrevious = captured is not null &&
                                 string.Equals(captured, previousText?.Trim(), StringComparison.Ordinal);
            if (clipboardChanged && !sameAsPrevious)
            {
                RestoreClipboard(previous, previousText);
            }
        }
    }

    private static async Task<bool> WaitForModifiersReleasedAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        while (IsAnyModifierDown())
        {
            if (stopwatch.ElapsedMilliseconds >= ModifierReleaseTimeoutMilliseconds) return false;
            await Task.Delay(15, cancellationToken).ConfigureAwait(true);
        }

        return true;
    }

    private static bool IsAnyModifierDown()
    {
        foreach (var key in ModifierKeys)
        {
            if ((NativeMethods.GetAsyncKeyState(key) & 0x8000) != 0) return true;
        }

        return false;
    }

    private static System.Windows.IDataObject? TryGetClipboardData()
    {
        try
        {
            return System.Windows.Clipboard.GetDataObject();
        }
        catch
        {
            return null;
        }
    }

    private static string? TryGetClipboardText()
    {
        try
        {
            return System.Windows.Clipboard.ContainsText() ? System.Windows.Clipboard.GetText() : null;
        }
        catch
        {
            return null;
        }
    }

    private void RestoreClipboard(System.Windows.IDataObject? previous, string? previousText)
    {
        try
        {
            if (previous is not null)
            {
                System.Windows.Clipboard.SetDataObject(previous, copy: true);
                return;
            }

            if (!string.IsNullOrEmpty(previousText))
            {
                System.Windows.Clipboard.SetText(previousText);
                return;
            }

            // 捕获前剪贴板为空：清掉本次 Ctrl+C 写入的选区文本。
            System.Windows.Clipboard.Clear();
        }
        catch (Exception ex)
        {
            _logger.Warn("恢复剪贴板失败（不影响翻译）", ex);
            try
            {
                if (!string.IsNullOrEmpty(previousText)) System.Windows.Clipboard.SetText(previousText);
            }
            catch
            {
                // 纯文本兜底恢复也失败时忽略
            }
        }
    }
}
