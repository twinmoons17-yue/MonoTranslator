using MonoTranslator.Core.Translation;

namespace MonoTranslator.Tests.Cases;

internal static class PresetCatalogTests
{
    public static void Run()
    {
        var catalog = PresetCatalog.Default;
        Assert.Equal(4, catalog.BuiltInPresets.Count);
        Assert.Equal("translate", catalog.BuiltInPresets[0].Id);
        Assert.NotNull(catalog.Find("polish"));
        Assert.NotNull(catalog.Find("colloquial"));
        Assert.NotNull(catalog.Find("explain"));
        Assert.True(catalog.Find("unknown") is null);

        foreach (var preset in catalog.BuiltInPresets)
        {
            Assert.True(preset.Name.Length > 0);
            Assert.True(preset.Description.Length > 0);
            Assert.Contains("{targetLanguageName}", preset.SystemPrompt);
        }
    }
}
