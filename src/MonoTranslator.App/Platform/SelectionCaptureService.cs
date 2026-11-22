using System.Runtime.InteropServices;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Platform;

/// <summary>在呼出界面前通过 Ctrl+C + 剪贴板回读当前前台应用中选中的文本，随后恢复原剪贴板内容。</summary>
public sealed class SelectionCaptureService
{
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

        var previous = TryGetClipboardData();
        var sequenceBefore = NativeMethods.GetClipboardSequenceNumber();
        var inputs = new[]
        {
            CreateKey(NativeMethods.VkControl, up: false),
            CreateKey(NativeMethods.VkC, up: false),
            CreateKey(NativeMethods.VkC, up: true),
            CreateKey(NativeMethods.VkControl, up: true)
        };

        try
        {
            var sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeMethods.INPUT>());
            if (sent != inputs.Length)
            {
                _logger.Warn($"选中文本捕获：SendInput 只发送了 {sent}/{inputs.Length} 个事件");
                return null;
            }

            for (var i = 0; i < 10; i++)
            {
                await Task.Delay(30, cancellationToken).ConfigureAwait(true);
                if (NativeMethods.GetClipboardSequenceNumber() == sequenceBefore) continue;

                var text = TryGetClipboardText();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    _logger.Info($"已捕获选中文本（{text.Length} 字符）");
                    return text.Trim();
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.Warn("捕获选中文本失败", ex);
            return null;
        }
        finally
        {
            RestoreClipboard(previous);
        }
    }

    private static NativeMethods.INPUT CreateKey(ushort virtualKey, bool up) => new()
    {
        Type = NativeMethods.InputKeyboard,
        Data = new NativeMethods.InputUnion
        {
            Keyboard = new NativeMethods.KEYBDINPUT
            {
                VirtualKey = virtualKey,
                Flags = up ? NativeMethods.KeyEventKeyUp : 0
            }
        }
    };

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

    private void RestoreClipboard(System.Windows.IDataObject? previous)
    {
        try
        {
            if (previous is not null)
            {
                System.Windows.Clipboard.SetDataObject(previous, copy: true);
            }
        }
        catch (Exception ex)
        {
            _logger.Warn("恢复剪贴板失败（不影响翻译）", ex);
        }
    }
}
