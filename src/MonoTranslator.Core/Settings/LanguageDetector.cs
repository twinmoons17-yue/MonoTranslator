namespace MonoTranslator.Core.Settings;

/// <summary>纯本地启发式语言检测，仅用于 UI 标签与提示词兜底。</summary>
public static class LanguageDetector
{
    public static string? Detect(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var han = 0;
        var kana = 0;
        var hangul = 0;
        var cyrillic = 0;
        var arabic = 0;
        var thai = 0;
        var latin = 0;

        foreach (var c in text)
        {
            if (c is >= '一' and <= '鿿' or >= '㐀' and <= '䶿') han++;
            else if (c is >= '぀' and <= 'ヿ') kana++;
            else if (c is >= '가' and <= '힯' or >= 'ᄀ' and <= 'ᇿ') hangul++;
            else if (c is >= 'Ѐ' and <= 'ӿ') cyrillic++;
            else if (c is >= '؀' and <= 'ۿ') arabic++;
            else if (c is >= '฀' and <= '๿') thai++;
            else if (c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= 'À' and <= 'ɏ') latin++;
        }

        if (kana > 0) return "ja";
        if (hangul > 0) return "ko";
        if (han > 0) return "zh-CN";
        if (cyrillic > 0) return "ru";
        if (arabic > 0) return "ar";
        if (thai > 0) return "th";
        if (latin > 0) return "en";
        return null;
    }
}
