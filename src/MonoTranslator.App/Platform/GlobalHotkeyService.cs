using System.Runtime.InteropServices;
using System.Windows.Interop;
using MonoTranslator.App.Infrastructure;
using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Diagnostics;

namespace MonoTranslator.App.Platform;

/// <summary>隐藏 HwndSource + RegisterHotKey 的全局热键实现。</summary>
public sealed class GlobalHotkeyService : IGlobalHotkeyService
{
    private const int HotkeyId = 0x4D54;

    private readonly IAppLogger _logger;
    private readonly HwndSourceHook _hook;
    private HwndSource? _source;
    private bool _registered;

    public GlobalHotkeyService(IAppLogger logger)
    {
        _logger = logger;
        _hook = WndProc;
    }

    public event EventHandler? Pressed;

    public bool IsRegistered => _registered;

    public HotkeyRegistrationResult TryRegister(HotkeyGesture gesture)
    {
        Unregister();
        EnsureSource();

        var hotkeyWindow = _source!.Handle;
        var modifiers = gesture.Modifiers | NativeMethods.ModNoRepeat;
        if (!NativeMethods.RegisterHotKey(hotkeyWindow, HotkeyId, modifiers, gesture.VirtualKey))
        {
            var error = Marshal.GetLastWin32Error();
            var code = error == NativeMethods.ErrorHotkeyAlreadyRegistered
                ? ErrorCodes.HotkeyConflict
                : "HOTKEY_REGISTER_FAILED";
            _logger.Warn($"RegisterHotKey 失败：{gesture}，Win32Error={error}");
            return new HotkeyRegistrationResult(false, code, ErrorCodes.UserMessage(code));
        }

        _registered = true;
        _logger.Info($"全局热键已注册：{gesture}");
        return new HotkeyRegistrationResult(true);
    }

    public void Unregister()
    {
        if (!_registered || _source is null) return;

        try
        {
            NativeMethods.UnregisterHotKey(_source.Handle, HotkeyId);
        }
        catch (Exception ex)
        {
            _logger.Warn("注销全局热键失败", ex);
        }

        _registered = false;
    }

    public void Dispose()
    {
        Unregister();
        if (_source is not null)
        {
            _source.RemoveHook(_hook);
            _source.Dispose();
            _source = null;
        }
    }

    private void EnsureSource()
    {
        if (_source is not null) return;

        var parameters = new HwndSourceParameters("MonoTranslator.HotkeySink")
        {
            Width = 0,
            Height = 0,
            PositionX = -32000,
            PositionY = -32000,
            WindowStyle = 0,
            ExtendedWindowStyle = 0x00000080
        };

        _source = new HwndSource(parameters);
        _source.AddHook(_hook);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            Pressed?.Invoke(this, EventArgs.Empty);
        }

        return IntPtr.Zero;
    }
}
