namespace MonoTranslator.Core.Translation;

/// <summary>对模型输出做保守清洗：只去除高置信度的噪声，不重写内容。</summary>
public static class ResultCleaner
{
    private static readonly (char Open, char Close)[] QuotePairs =
    [
        ('"', '"'),
        ('\'', '\''),
        ('“', '”'),
        ('‘', '’'),
        ('「', '」'),
        ('『', '』'),
    ];

    private static readonly string[] Prefixes =
    [
        "译文：", "译文:", "翻译：", "翻译:", "Translation:", "Translation：", "Translated text:"
    ];

    public static string Clean(string? output, string? sourceText)
    {
        var text = (output ?? string.Empty).Trim();
        if (text.Length == 0) return text;

        foreach (var prefix in Prefixes)
        {
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                text = text[prefix.Length..].TrimStart();
                break;
            }
        }

        var source = (sourceText ?? string.Empty).Trim();
        if (!IsWrappedInSameQuotes(source) && IsWrappedInSameQuotes(text) && text.Length >= 2)
        {
            text = text[1..^1].Trim();
        }

        if ((sourceText ?? string.Empty).EndsWith('\n') && !text.EndsWith('\n'))
        {
            text += "\n";
        }

        return text;
    }

    private static bool IsWrappedInSameQuotes(string value)
    {
        if (value.Length < 2) return false;
        var first = value[0];
        var last = value[^1];
        foreach (var (open, close) in QuotePairs)
        {
            if (first == open && last == close) return true;
        }

        return false;
    }
}
