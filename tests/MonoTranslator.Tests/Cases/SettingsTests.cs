using System.Text.Json;
using MonoTranslator.Core.Models;
using MonoTranslator.Core.Settings;

namespace MonoTranslator.Tests.Cases;

internal static class SettingsTests
{
    public static void Run()
    {
        var settings = SettingsDefaults.Create();
        Assert.Equal(2, settings.SchemaVersion);
        Assert.Equal(settings.Translation.BaseUrl, SettingsDefaults.DefaultBaseUrl);
        Assert.Equal(settings.Translation.Model, SettingsDefaults.DefaultModel);
        Assert.Equal("auto", settings.Translation.TargetLanguage);
        Assert.Equal("formal", settings.Translation.Tone);
        Assert.Equal("coder", settings.Ui.Theme);
        Assert.True(settings.Behavior.AutoPasteToPreviousApp);
        Assert.True(settings.History.Enabled);
        Assert.Equal(50, settings.History.MaxEntries);

        settings.Translation.ApiKeyProtected = "cipher-base64";
        var json = JsonSerializer.Serialize(settings);
        var roundtrip = JsonSerializer.Deserialize<AppSettings>(json);
        Assert.NotNull(roundtrip);
        Assert.Equal("cipher-base64", roundtrip!.Translation.ApiKeyProtected);
        Assert.Equal("deepseek-flash", roundtrip.Translation.Model);
    }
}
