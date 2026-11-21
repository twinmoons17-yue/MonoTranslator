using System.Runtime.InteropServices;
using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Diagnostics;

namespace MonoTranslator.App.Platform;

/// <summary>还原焦点后 SendInput Ctrl+V（自动粘贴）。</summary>
public sealed class AutoPasteService : IAutoPasteService
{
    private readonly IForegroundWindowService _foreground;
    private readonly IAppLogger _logger;

    public AutoPasteService(IForegroundWindowService foreground, IAppLogger logger)
    {
        _foreground = foreground;
        _logger = logger;
    }

    public async Task<AutoPasteResult> PasteAsync(FocusTarget target, CancellationToken cancellationToken = default)
    {
        if (!_foreground.IsStillValid(target))
        {
            return new AutoPasteResult(false, ErrorCodes.FocusRestoreFailed, "原窗口已关闭");
        }

        if (!_foreground.TryActivate(target))
        {
            return new AutoPasteResult(false, ErrorCodes.FocusRestoreFailed, "无法切回原窗口");
        }

        // 等待前台切换稳定
        for (var i = 0; i < 6; i++)
        {
            if (NativeMethods.GetForegroundWindow() == target.RootOwnerHandle) break;
            await Task.Delay(30, cancellationToken).ConfigureAwait(true);
        }

        if (NativeMethods.GetForegroundWindow() != target.RootOwnerHandle)
        {
            return new AutoPasteResult(false, ErrorCodes.PasteFailed, "前台窗口不匹配");
        }

        var inputs = new[]
        {
            CreateKey(NativeMethods.VkControl, up: false),
            CreateKey(NativeMethods.VkV, up: false),
            CreateKey(NativeMethods.VkV, up: true),
            CreateKey(NativeMethods.VkControl, up: true)
        };

        var sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeMethods.INPUT>());
        if (sent != inputs.Length)
        {
            _logger.Warn($"SendInput 只发送了 {sent}/{inputs.Length} 个事件");
            return new AutoPasteResult(false, ErrorCodes.PasteFailed, "自动粘贴失败");
        }

        return new AutoPasteResult(true);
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
}
