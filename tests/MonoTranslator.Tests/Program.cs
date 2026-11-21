using MonoTranslator.Tests.Cases;

namespace MonoTranslator.Tests;

internal static class Program
{
    private static int Main()
    {
        var tests = new List<(string Name, Action Run)>
        {
            ("HotkeyGesture", HotkeyGestureTests.Run),
            ("Settings", SettingsTests.Run),
            ("SettingsMigration", SettingsMigrationTests.Run),
            ("PresetCatalog", PresetCatalogTests.Run),
            ("PromptBuilder", PromptBuilderTests.Run),
            ("TextNormalizer", TextNormalizerTests.Run),
            ("ResultCleaner", ResultCleanerTests.Run),
            ("SseParser", SseParserTests.Run),
            ("LanguageDetector", LanguageDetectorTests.Run),
            ("LanguageCodes", LanguageCodesTests.Run),
            ("Provider", ProviderTests.Run),
            ("ErrorCodes", ErrorCodesTests.Run),
        };

        var failures = 0;
        foreach (var (name, run) in tests)
        {
            var started = DateTime.UtcNow;
            try
            {
                run();
                Console.WriteLine($"PASS  {name}  ({(DateTime.UtcNow - started).TotalMilliseconds:F0} ms)");
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine($"FAIL  {name}  ->  {ex.Message}");
            }
        }

        Console.WriteLine();
        Console.WriteLine(failures == 0
            ? $"ALL PASSED ({tests.Count} cases)"
            : $"{failures} FAILED / {tests.Count} cases");

        return failures == 0 ? 0 : 1;
    }
}
