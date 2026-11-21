using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.Tests.Cases;

internal static class HotkeyGestureTests
{
    public static void Run()
    {
        Assert.True(HotkeyGesture.TryParse("Ctrl+Alt+T", out var gesture, out var error), error);
        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Alt, gesture.Modifiers);
        Assert.Equal(0x54u, gesture.VirtualKey);
        Assert.Equal("Ctrl+Alt+T", gesture.ToString());

        Assert.True(HotkeyGesture.TryParse("ctrl+shift+f12", out var lower, out _));
        Assert.Equal("Ctrl+Shift+F12", lower.ToString());

        Assert.True(HotkeyGesture.TryParse("F12", out var functionOnly, out _));
        Assert.Equal((uint)0x7B, functionOnly.VirtualKey);

        Assert.False(HotkeyGesture.TryParse("T", out _, out _));
        Assert.False(HotkeyGesture.TryParse("Ctrl+Alt+", out _, out _));
        Assert.False(HotkeyGesture.TryParse("Ctrl+Alt+UnknownKey", out _, out _));
        Assert.False(HotkeyGesture.TryParse("", out _, out _));
        Assert.False(HotkeyGesture.TryParse("Hyper+T", out _, out _));
    }
}
