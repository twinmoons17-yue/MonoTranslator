using MonoTranslator.Core.Settings;

namespace MonoTranslator.Tests.Cases;

internal static class LanguageDetectorTests
{
    public static void Run()
    {
        Assert.Equal("zh-CN", LanguageDetector.Detect("你好，世界"));
        Assert.Equal("ja", LanguageDetector.Detect("こんにちは"));
        Assert.Equal("ko", LanguageDetector.Detect("안녕하세요"));
        Assert.Equal("ru", LanguageDetector.Detect("Привет"));
        Assert.Equal("ar", LanguageDetector.Detect("مرحبا"));
        Assert.Equal("th", LanguageDetector.Detect("สวัสดี"));
        Assert.Equal("en", LanguageDetector.Detect("Hello"));
        Assert.True(LanguageDetector.Detect("   ") is null);
        Assert.True(LanguageDetector.Detect(null) is null);
    }
}
