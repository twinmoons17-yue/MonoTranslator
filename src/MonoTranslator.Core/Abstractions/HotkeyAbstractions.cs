using MonoTranslator.Core.Settings;

namespace MonoTranslator.Core.Abstractions;

public static class HotkeyModifiers
{
    public const uint Alt = 0x0001;
    public const uint Control = 0x0002;
    public const uint Shift = 0x0004;
    public const uint Win = 0x0008;
}

public readonly record struct HotkeyGesture(uint Modifiers, uint VirtualKey)
{
    public static bool TryParse(string? text, out HotkeyGesture gesture, out string? error)
        => HotkeyGestureParser.TryParse(text, out gesture, out error);

    public override string ToString() => HotkeyGestureParser.Format(this);
}
