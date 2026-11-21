using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.Core.Settings;

public sealed class LanguageCatalog : ILanguageCatalog
{
    private static readonly LanguageOption Auto = new("auto", "自动检测");

    /// <summary>语言名称别名：支持中文名、英文名、母语名直接输入（如 俄语 / Russian / Русский）。</summary>
    private static readonly Dictionary<string, string> NameAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["中文"] = "zh-CN", ["汉语"] = "zh-CN", ["简体中文"] = "zh-CN", ["简体"] = "zh-CN",
        ["Chinese"] = "zh-CN", ["Simplified Chinese"] = "zh-CN", ["zh-CN"] = "zh-CN",
        ["繁體中文"] = "zh-TW", ["繁体中文"] = "zh-TW", ["繁體"] = "zh-TW", ["繁体"] = "zh-TW",
        ["Traditional Chinese"] = "zh-TW", ["zh-TW"] = "zh-TW",
        ["英文"] = "en", ["英语"] = "en", ["English"] = "en", ["en"] = "en",
        ["日文"] = "ja", ["日语"] = "ja", ["Japanese"] = "ja", ["日本語"] = "ja", ["ja"] = "ja",
        ["韩文"] = "ko", ["韩语"] = "ko", ["Korean"] = "ko", ["한국어"] = "ko", ["ko"] = "ko",
        ["法文"] = "fr", ["法语"] = "fr", ["French"] = "fr", ["Français"] = "fr", ["fr"] = "fr",
        ["德文"] = "de", ["德语"] = "de", ["German"] = "de", ["Deutsch"] = "de", ["de"] = "de",
        ["西班牙文"] = "es", ["西班牙语"] = "es", ["Spanish"] = "es", ["Español"] = "es", ["es"] = "es",
        ["俄文"] = "ru", ["俄语"] = "ru", ["Russian"] = "ru", ["Русский"] = "ru", ["ru"] = "ru",
        ["葡萄牙文"] = "pt", ["葡萄牙语"] = "pt", ["Portuguese"] = "pt", ["Português"] = "pt", ["pt"] = "pt",
        ["意大利文"] = "it", ["意大利语"] = "it", ["Italian"] = "it", ["Italiano"] = "it", ["it"] = "it",
        ["阿拉伯语"] = "ar", ["阿拉伯文"] = "ar", ["Arabic"] = "ar", ["العربية"] = "ar", ["ar"] = "ar",
        ["泰文"] = "th", ["泰语"] = "th", ["Thai"] = "th", ["ไทย"] = "th", ["th"] = "th",
        ["越南文"] = "vi", ["越南语"] = "vi", ["Vietnamese"] = "vi", ["Tiếng Việt"] = "vi", ["vi"] = "vi",
        ["印尼文"] = "id", ["印尼语"] = "id", ["Indonesian"] = "id", ["Bahasa Indonesia"] = "id", ["id"] = "id",
        ["马来文"] = "ms", ["马来语"] = "ms", ["Malay"] = "ms", ["Bahasa Melayu"] = "ms", ["ms"] = "ms",
        ["土耳其文"] = "tr", ["土耳其语"] = "tr", ["Turkish"] = "tr", ["Türkçe"] = "tr", ["tr"] = "tr",
        ["波兰文"] = "pl", ["波兰语"] = "pl", ["Polish"] = "pl", ["Polski"] = "pl", ["pl"] = "pl",
        ["荷兰文"] = "nl", ["荷兰语"] = "nl", ["Dutch"] = "nl", ["Nederlands"] = "nl", ["nl"] = "nl",
        ["乌克兰文"] = "uk", ["乌克兰语"] = "uk", ["Ukrainian"] = "uk", ["Українська"] = "uk", ["uk"] = "uk",
        ["印地文"] = "hi", ["印地语"] = "hi", ["Hindi"] = "hi", ["हिन्दी"] = "hi", ["hi"] = "hi",
        ["自动"] = "auto", ["自动检测"] = "auto", ["Auto"] = "auto", ["Automatic"] = "auto", ["auto"] = "auto",
    };

    private static readonly LanguageOption[] Targets =
    [
        new("zh-CN", "简体中文"),
        new("zh-TW", "繁體中文"),
        new("en", "英语"),
        new("ja", "日语"),
        new("ko", "韩语"),
        new("fr", "法语"),
        new("de", "德语"),
        new("es", "西班牙语"),
        new("ru", "俄语"),
        new("pt", "葡萄牙语"),
        new("it", "意大利语"),
        new("ar", "阿拉伯语"),
        new("th", "泰语"),
        new("vi", "越南语"),
        new("id", "印尼语"),
        new("ms", "马来语"),
        new("tr", "土耳其语"),
        new("pl", "波兰语"),
        new("nl", "荷兰语"),
        new("uk", "乌克兰语"),
        new("hi", "印地语"),
    ];

    public static LanguageCatalog Default { get; } = new();

    public IReadOnlyList<LanguageOption> SourceLanguages { get; }
    public IReadOnlyList<LanguageOption> TargetLanguages { get; } = Targets;

    public LanguageCatalog()
    {
        var sources = new LanguageOption[Targets.Length + 1];
        sources[0] = Auto;
        Targets.CopyTo(sources, 1);
        SourceLanguages = sources;
    }

    public LanguageOption? Find(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var normalized = code.Trim();
        if (normalized.Equals("auto", StringComparison.OrdinalIgnoreCase)) return Auto;

        if (NameAliases.TryGetValue(normalized, out var alias))
        {
            normalized = alias;
            if (normalized.Equals("auto", StringComparison.OrdinalIgnoreCase)) return Auto;
        }

        foreach (var option in Targets)
        {
            if (option.Code.Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
                option.DisplayName.Equals(normalized, StringComparison.OrdinalIgnoreCase))
            {
                return option;
            }
        }

        return normalized.ToLowerInvariant() switch
        {
            "zh" or "chs" or "cn" => Targets[0],
            "zh-hans" => Targets[0],
            "zh-hant" => Targets[1],
            "jp" => Targets[3],
            _ => null
        };
    }
}
