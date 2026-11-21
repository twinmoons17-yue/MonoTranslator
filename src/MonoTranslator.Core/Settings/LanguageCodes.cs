using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.Core.Settings;

/// <summary>Coder UI 的语言短码（EN/ZH/JP…）与 BCP-47 映射。</summary>
public static class LanguageCodes
{
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["EN"] = "en",
        ["ENG"] = "en",
        ["ZH"] = "zh-CN",
        ["CN"] = "zh-CN",
        ["CHS"] = "zh-CN",
        ["ZHT"] = "zh-TW",
        ["TW"] = "zh-TW",
        ["HANT"] = "zh-TW",
        ["JP"] = "ja",
        ["JA"] = "ja",
        ["JPN"] = "ja",
        ["KR"] = "ko",
        ["KO"] = "ko",
        ["KOR"] = "ko",
        ["FR"] = "fr",
        ["DE"] = "de",
        ["ES"] = "es",
        ["RU"] = "ru",
        ["PT"] = "pt",
        ["IT"] = "it",
        ["AR"] = "ar",
        ["TH"] = "th",
        ["VI"] = "vi",
        ["ID"] = "id",
        ["MS"] = "ms",
        ["TR"] = "tr",
        ["PL"] = "pl",
        ["NL"] = "nl",
        ["UA"] = "uk",
        ["UK"] = "uk",
        ["HI"] = "hi",
        ["AUTO"] = "auto"
    };

    private static readonly Dictionary<string, string> Badges = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = "EN",
        ["zh-CN"] = "ZH",
        ["zh-TW"] = "ZHT",
        ["ja"] = "JP",
        ["ko"] = "KO",
        ["fr"] = "FR",
        ["de"] = "DE",
        ["es"] = "ES",
        ["ru"] = "RU",
        ["pt"] = "PT",
        ["it"] = "IT",
        ["ar"] = "AR",
        ["th"] = "TH",
        ["vi"] = "VI",
        ["id"] = "ID",
        ["ms"] = "MS",
        ["tr"] = "TR",
        ["pl"] = "PL",
        ["nl"] = "NL",
        ["uk"] = "UA",
        ["hi"] = "HI",
        ["auto"] = "AUTO"
    };

    public static bool TryResolve(string? input, out string code)
    {
        code = string.Empty;
        if (string.IsNullOrWhiteSpace(input)) return false;

        var normalized = input.Trim();
        if (Aliases.TryGetValue(normalized, out var alias))
        {
            code = alias;
            return true;
        }

        var found = LanguageCatalog.Default.Find(normalized);
        if (found is null) return false;

        code = found.Code;
        return true;
    }

    public static string ToBadge(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return "EN";
        return Badges.TryGetValue(code.Trim(), out var badge) ? badge : code.Trim().ToUpperInvariant();
    }

    public static bool IsSameLanguage(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right)) return false;
        var a = LanguageCatalog.Default.Find(left)?.Code ?? left.Trim();
        var b = LanguageCatalog.Default.Find(right)?.Code ?? right.Trim();
        return a.Equals(b, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>目标语言 auto：源语言是中文 → EN，否则 → ZH。</summary>
    public static string ResolveAutoTarget(string? sourceCode)
    {
        var source = LanguageCatalog.Default.Find(sourceCode ?? string.Empty)?.Code ?? sourceCode ?? string.Empty;
        if (source.Equals("zh-CN", StringComparison.OrdinalIgnoreCase) ||
            source.Equals("zh-TW", StringComparison.OrdinalIgnoreCase) ||
            source.Equals("zh", StringComparison.OrdinalIgnoreCase))
        {
            return "en";
        }

        return "zh-CN";
    }
}
