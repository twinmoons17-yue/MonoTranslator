using System.Text;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.Core.Settings;

/// <summary>HotkeyGesture 的解析与格式化（"Ctrl+Alt+T"）。</summary>
public static class HotkeyGestureParser
{
    private static readonly Dictionary<string, uint> NamedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["space"] = 0x20,
        ["enter"] = 0x0D,
        ["tab"] = 0x09,
        ["esc"] = 0x1B,
        ["escape"] = 0x1B,
        ["backspace"] = 0x08,
        ["delete"] = 0x2E,
        ["insert"] = 0x2D,
        ["home"] = 0x24,
        ["end"] = 0x23,
        ["pageup"] = 0x21,
        ["pagedown"] = 0x22,
        ["up"] = 0x26,
        ["down"] = 0x28,
        ["left"] = 0x25,
        ["right"] = 0x27,
    };

    private static readonly Dictionary<uint, string> DisplayNames = new()
    {
        [0x20] = "Space", [0x0D] = "Enter", [0x09] = "Tab", [0x1B] = "Esc",
        [0x08] = "Backspace", [0x2E] = "Delete", [0x2D] = "Insert", [0x24] = "Home",
        [0x23] = "End", [0x21] = "PageUp", [0x22] = "PageDown", [0x26] = "Up",
        [0x28] = "Down", [0x25] = "Left", [0x27] = "Right",
    };

    public static bool TryParse(string? text, out HotkeyGesture gesture, out string? error)
    {
        gesture = default;
        error = null;

        if (string.IsNullOrWhiteSpace(text))
        {
            error = "快捷键不能为空";
            return false;
        }

        var parts = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            error = "快捷键不能为空";
            return false;
        }

        if (parts.Length == 1)
        {
            if (TryParseKey(parts[0], out var singleKey, out error) &&
                singleKey is >= 0x70 and <= 0x87)
            {
                gesture = new HotkeyGesture(0, singleKey);
                return true;
            }

            error ??= "快捷键至少需要一个修饰键 + 一个主键";
            return false;
        }

        uint modifiers = 0;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    modifiers |= HotkeyModifiers.Control;
                    break;
                case "alt":
                    modifiers |= HotkeyModifiers.Alt;
                    break;
                case "shift":
                    modifiers |= HotkeyModifiers.Shift;
                    break;
                case "win":
                case "windows":
                case "meta":
                    modifiers |= HotkeyModifiers.Win;
                    break;
                default:
                    error = $"无法识别的修饰键：{parts[i]}";
                    return false;
            }
        }

        if (!TryParseKey(parts[^1], out var virtualKey, out error))
        {
            return false;
        }

        var isFunctionKey = virtualKey is >= 0x70 and <= 0x87;
        if (modifiers == 0 && !isFunctionKey)
        {
            error = "除 F1-F24 外，快捷键至少需要一个修饰键";
            return false;
        }

        gesture = new HotkeyGesture(modifiers, virtualKey);
        return true;
    }

    public static string Format(HotkeyGesture gesture)
    {
        var builder = new StringBuilder();
        if ((gesture.Modifiers & HotkeyModifiers.Control) != 0) builder.Append("Ctrl+");
        if ((gesture.Modifiers & HotkeyModifiers.Alt) != 0) builder.Append("Alt+");
        if ((gesture.Modifiers & HotkeyModifiers.Shift) != 0) builder.Append("Shift+");
        if ((gesture.Modifiers & HotkeyModifiers.Win) != 0) builder.Append("Win+");
        builder.Append(GetKeyName(gesture.VirtualKey));
        return builder.ToString();
    }

    private static bool TryParseKey(string raw, out uint virtualKey, out string? error)
    {
        virtualKey = 0;
        error = null;

        if (NamedKeys.TryGetValue(raw, out virtualKey)) return true;

        if (raw.Length == 1)
        {
            var c = char.ToUpperInvariant(raw[0]);
            if (c is >= 'A' and <= 'Z') { virtualKey = c; return true; }
            if (c is >= '0' and <= '9') { virtualKey = (uint)(0x30 + (c - '0')); return true; }
        }

        if (raw.Length is 2 or 3 && char.ToUpperInvariant(raw[0]) == 'F' &&
            int.TryParse(raw[1..], out var functionNumber) && functionNumber is >= 1 and <= 24)
        {
            virtualKey = (uint)(0x70 + functionNumber - 1);
            return true;
        }

        error = $"无法识别的主键：{raw}";
        return false;
    }

    private static string GetKeyName(uint virtualKey)
    {
        if (DisplayNames.TryGetValue(virtualKey, out var name)) return name;
        if (virtualKey is >= 'A' and <= 'Z') return ((char)virtualKey).ToString();
        if (virtualKey is >= '0' and <= '9') return ((char)virtualKey).ToString();
        if (virtualKey is >= 0x70 and <= 0x87) return "F" + (virtualKey - 0x70 + 1);
        return $"0x{virtualKey:X2}";
    }
}
