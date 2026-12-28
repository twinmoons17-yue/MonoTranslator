using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Platform;

/// <summary>在呼出界面前通过 Ctrl+C + 剪贴板回读当前前台应用中选中的文本，随后恢复原剪贴板内容。</summary>
public sealed class SelectionCaptureService
{
    private const int PollIntervalMilliseconds = 25;
    private const int MaxPollAttempts = 12; // 约 300ms
    private const int AfterInjectDisplayDelayMilliseconds = 20;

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

    /// <summary>尝试捕获前台选区文本。注入 Ctrl+C 后短暂等待即调用 <paramref name="afterInject"/>（用来立刻显示窗口），
    /// 再继续轮询剪贴板结果；无选区时最多轮询约 300ms。</summary>
    public async Task<string?> TryCaptureAsync(Action? afterInject = null, CancellationToken cancellationToken = default)
    {
        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground == IntPtr.Zero) return null;
        NativeMethods.GetWindowThreadProcessId(foreground, out var processId);
        if (processId == 0 || processId == (uint)Environment.ProcessId) return null;

        // 热键（默认 Ctrl+Alt+T）触发时修饰键往往还按着，此时直接注入 Ctrl+C 会被前台应用
        // 当作 Ctrl+Alt+C 之类的组合键而不会复制。不干等用户松手（按住热键等窗口时永远等不到）：
        // 立即向仍按住的修饰键注入 key-up 清掉逻辑按下状态，再注入 Ctrl+C。
        if (ReleaseHeldModifiers())
        {
            _logger.Info("选中文本捕获：修饰键仍按住，已模拟松开后再注入 Ctrl+C");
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

            // 给前台应用一点时间处理复制命令，然后把翻译窗口显示出来；
            // 不等剪贴板轮询结束，避免呼出被慢应用的超时等待拖住。
            await Task.Delay(AfterInjectDisplayDelayMilliseconds, cancellationToken).ConfigureAwait(true);
            afterInject?.Invoke();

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

    /// <summary>向仍按住的修饰键注入 key-up，清掉它们的逻辑按下状态（不影响用户后续物理松手）。
    /// 返回是否实际发送了 key-up。</summary>
    private static bool ReleaseHeldModifiers()
    {
        var inputs = new List<NativeMethods.INPUT>();
        foreach (var key in ModifierKeys)
        {
            if ((NativeMethods.GetAsyncKeyState(key) & 0x8000) != 0)
            {
                inputs.Add(NativeMethods.CreateKeyInput(key, up: true));
            }
        }

        if (inputs.Count == 0) return false;
        NativeMethods.SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<NativeMethods.INPUT>());
        return true;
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

    /// <summary>恢复捕获前的剪贴板：优先整体恢复；失败（WPF 对图片等格式可能抛 OutOfMemoryException）
    /// 时按 文件列表 → 图片 → 纯文本 逐级降级。</summary>
    private void RestoreClipboard(System.Windows.IDataObject? previous, string? previousText)
    {
        if (previous is not null)
        {
            try
            {
                System.Windows.Clipboard.SetDataObject(previous, copy: true);
                return;
            }
            catch (Exception ex)
            {
                _logger.Warn($"恢复剪贴板失败，改为按格式恢复：{ex.GetType().Name}: {ex.Message}");
            }

            try
            {
                if (previous.GetDataPresent(System.Windows.DataFormats.FileDrop) &&
                    previous.GetData(System.Windows.DataFormats.FileDrop) is string[] { Length: > 0 } files)
                {
                    var collection = new System.Collections.Specialized.StringCollection();
                    collection.AddRange(files);
                    System.Windows.Clipboard.SetFileDropList(collection);
                    return;
                }
            }
            catch (Exception ex)
            {
                _logger.Warn($"恢复剪贴板（文件列表）失败：{ex.GetType().Name}: {ex.Message}");
            }

            try
            {
                if (previous.GetDataPresent(System.Windows.DataFormats.Bitmap) &&
                    previous.GetData(System.Windows.DataFormats.Bitmap) is BitmapSource bitmap)
                {
                    System.Windows.Clipboard.SetImage(bitmap);
                    return;
                }
            }
            catch (Exception ex)
            {
                _logger.Warn($"恢复剪贴板（图片）失败：{ex.GetType().Name}: {ex.Message}");
            }
        }

        if (!string.IsNullOrEmpty(previousText))
        {
            try
            {
                System.Windows.Clipboard.SetText(previousText);
                return;
            }
            catch (Exception ex)
            {
                _logger.Warn("恢复剪贴板文本失败", ex);
            }
        }

        // 捕获前剪贴板就是空的：清掉本次 Ctrl+C 写入的选区文本。
        if (previous is null && string.IsNullOrEmpty(previousText))
        {
            try
            {
                System.Windows.Clipboard.Clear();
            }
            catch
            {
                // 清空失败忽略
            }
        }
    }
}
