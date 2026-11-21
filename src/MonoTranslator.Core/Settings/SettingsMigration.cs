using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Models;

namespace MonoTranslator.Core.Settings;

/// <summary>配置加载后的规范化：补默认值、裁剪非法值、保证 schemaVersion。</summary>
public static class SettingsMigration
{
    private static readonly HashSet<string> ValidTones = new(StringComparer.OrdinalIgnoreCase)
    {
        "standard", "informal", "formal"
    };

    public static AppSettings Normalize(AppSettings? settings)
    {
        settings ??= new AppSettings();

        settings.Hotkey ??= new HotkeySettings();
        settings.Translation ??= new TranslationSettings();
        settings.Behavior ??= new BehaviorSettings();
        settings.History ??= new HistorySettings();
        settings.Ui ??= new UiSettings();
        settings.CustomPresets ??= new List<TranslationPreset>();

        settings.SchemaVersion = SettingsDefaults.CurrentSchemaVersion;

        if (string.IsNullOrWhiteSpace(settings.Hotkey.Gesture) ||
            !HotkeyGesture.TryParse(settings.Hotkey.Gesture, out _, out _))
        {
            settings.Hotkey.Gesture = SettingsDefaults.DefaultHotkey;
        }

        var translation = settings.Translation;
        if (string.IsNullOrWhiteSpace(translation.Provider)) translation.Provider = "openai-compatible";
        if (string.IsNullOrWhiteSpace(translation.BaseUrl)) translation.BaseUrl = SettingsDefaults.DefaultBaseUrl;
        if (string.IsNullOrWhiteSpace(translation.Model)) translation.Model = SettingsDefaults.DefaultModel;
        if (translation.Model.Equals("deepseek-v4-flash", StringComparison.OrdinalIgnoreCase))
        {
            // 2026-11-21 实测官方模型 ID 为 deepseek-flash（DeepSeek-V4.1-Flash）
            translation.Model = SettingsDefaults.DefaultModel;
        }
        if (string.IsNullOrWhiteSpace(translation.ActivePresetId)) translation.ActivePresetId = SettingsDefaults.DefaultPresetId;
        if (string.IsNullOrWhiteSpace(translation.SourceLanguage)) translation.SourceLanguage = "auto";
        if (string.IsNullOrWhiteSpace(translation.TargetLanguage)) translation.TargetLanguage = SettingsDefaults.DefaultTargetLanguage;
        if (!ValidTones.Contains(translation.Tone)) translation.Tone = SettingsDefaults.DefaultTone;

        translation.Temperature = Math.Clamp(translation.Temperature, 0, 2);
        translation.TimeoutSeconds = Math.Clamp(translation.TimeoutSeconds, 5, 120);
        translation.MaxInputCharacters = Math.Clamp(translation.MaxInputCharacters, 1000, 16000);

        settings.Behavior.IdleTranslateDelayMs = Math.Clamp(settings.Behavior.IdleTranslateDelayMs, 200, 5000);
        settings.History.MaxEntries = Math.Clamp(settings.History.MaxEntries, 1, 500);

        var ui = settings.Ui;
        if (string.IsNullOrWhiteSpace(ui.Theme)) ui.Theme = SettingsDefaults.DefaultTheme;
        ui.WindowWidth = Math.Clamp(ui.WindowWidth, 244, 1600);
        ui.WindowHeight = Math.Clamp(ui.WindowHeight, 209, 1200);

        for (var i = 0; i < settings.CustomPresets.Count; i++)
        {
            var preset = settings.CustomPresets[i];
            if (preset is null || string.IsNullOrWhiteSpace(preset.Id) || string.IsNullOrWhiteSpace(preset.Name))
            {
                settings.CustomPresets.RemoveAt(i--);
            }
        }

        return settings;
    }
}
