using MonoTranslator.Core.Diagnostics;

namespace MonoTranslator.Core.Translation;

public static class TextNormalizer
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var value = text.Replace("\r\n", "\n").Replace('\r', '\n');
        value = value.Trim('\uFEFF', '\u200B', '\u200C', '\u200D');
        return value.Trim();
    }

    public static bool IsEmptyOrWhiteSpace(string? text) => Normalize(text).Length == 0;

    public static int CountCharacters(string? text) => Normalize(text).Length;

    public static bool TryValidate(string? text, int maxCharacters, out string normalized, out string? errorCode)
    {
        normalized = Normalize(text);

        if (normalized.Length == 0)
        {
            errorCode = ErrorCodes.EmptyText;
            return false;
        }

        if (maxCharacters > 0 && normalized.Length > maxCharacters)
        {
            errorCode = ErrorCodes.TextTooLong;
            return false;
        }

        errorCode = null;
        return true;
    }
}
