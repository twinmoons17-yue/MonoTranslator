using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Models;

namespace MonoTranslator.Core.Settings;

public static class SettingsDefaults
{
    public const int CurrentSchemaVersion = 2;
    public const string DefaultHotkey = "Ctrl+Alt+T";
    public const string DefaultBaseUrl = "https://api.deepseek.com/v1";
    public const string DefaultModel = "deepseek-flash";
    public const string DefaultPresetId = "translate";
    public const string DefaultTargetLanguage = "auto";
    public const string DefaultTone = "formal";
    public const string DefaultTheme = "coder";

    public static AppSettings Create() => new();

    public static HotkeyGesture DefaultHotkeyGesture()
    {
        if (HotkeyGesture.TryParse(DefaultHotkey, out var gesture, out _)) return gesture;
        return new HotkeyGesture(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x54);
    }
}
