using MonoTranslator.Core.Settings;

namespace MonoTranslator.Tests.Cases;

internal static class LanguageCodesTests
{
    public static void Run()
    {
        Assert.True(LanguageCodes.TryResolve("JP", out var ja));
        Assert.Equal("ja", ja);
        Assert.True(LanguageCodes.TryResolve("cn", out var zh));
        Assert.Equal("zh-CN", zh);
        Assert.True(LanguageCodes.TryResolve("ZHT", out var zht));
        Assert.Equal("zh-TW", zht);
        Assert.False(LanguageCodes.TryResolve("XX", out _));

        // 语言名称输入（中文名 / 英文名 / 母语名）
        Assert.True(LanguageCodes.TryResolve("俄语", out var ru));
        Assert.Equal("ru", ru);
        Assert.True(LanguageCodes.TryResolve("Russian", out var ru2));
        Assert.Equal("ru", ru2);
        Assert.True(LanguageCodes.TryResolve("Русский", out var ru3));
        Assert.Equal("ru", ru3);
        Assert.True(LanguageCodes.TryResolve("英文", out var en));
        Assert.Equal("en", en);
        Assert.True(LanguageCodes.TryResolve("日本語", out var jp));
        Assert.Equal("ja", jp);
        Assert.True(LanguageCodes.TryResolve("简体中文", out var zhName));
        Assert.Equal("zh-CN", zhName);
        Assert.True(LanguageCodes.TryResolve("自动检测", out var auto));
        Assert.Equal("auto", auto);

        Assert.Equal("JP", LanguageCodes.ToBadge("ja"));
        Assert.Equal("ZH", LanguageCodes.ToBadge("zh-CN"));
        Assert.Equal("EN", LanguageCodes.ToBadge(null));
        Assert.True(LanguageCodes.IsSameLanguage("EN", "en"));

        Assert.Equal("en", LanguageCodes.ResolveAutoTarget("zh-CN"));
        Assert.Equal("zh-CN", LanguageCodes.ResolveAutoTarget("en"));
        Assert.Equal("zh-CN", LanguageCodes.ResolveAutoTarget("ja"));
        Assert.Equal("zh-CN", LanguageCodes.ResolveAutoTarget(null));
    }
}
