using MonoTranslator.Core.Models;
using MonoTranslator.Core.Settings;

namespace MonoTranslator.Tests.Cases;

internal static class SettingsMigrationTests
{
    public static void Run()
    {
        var normalized = SettingsMigration.Normalize(null);
        Assert.Equal(SettingsDefaults.DefaultHotkey, normalized.Hotkey.Gesture);
        Assert.Equal(2, normalized.SchemaVersion);

        var settings = new AppSettings
        {
            Hotkey = new HotkeySettings { Gesture = "bad-key" },
            Translation = new TranslationSettings
            {
                BaseUrl = " ",
                Model = "",
                ActivePresetId = "",
                MaxInputCharacters = 999999,
                TimeoutSeconds = 1,
                Temperature = 9
            },
            History = new HistorySettings { MaxEntries = 0 },
            Ui = new UiSettings { WindowWidth = 10, WindowHeight = 10 }
        };

        var result = SettingsMigration.Normalize(settings);
        Assert.Equal(SettingsDefaults.DefaultHotkey, result.Hotkey.Gesture);
        Assert.Equal(SettingsDefaults.DefaultBaseUrl, result.Translation.BaseUrl);
        Assert.Equal(SettingsDefaults.DefaultModel, result.Translation.Model);
        Assert.Equal("translate", result.Translation.ActivePresetId);
        Assert.Equal(16000, result.Translation.MaxInputCharacters);
        Assert.Equal(5, result.Translation.TimeoutSeconds);
        Assert.Equal(2, result.Translation.Temperature);
        Assert.Equal(1, result.History.MaxEntries);
        Assert.Equal(244, result.Ui.WindowWidth);
        Assert.Equal(209, result.Ui.WindowHeight);
    }
}
