using MonoTranslator.Core.Diagnostics;
using MonoTranslator.Core.Translation;

namespace MonoTranslator.Tests.Cases;

internal static class TextNormalizerTests
{
    public static void Run()
    {
        Assert.Equal("line1\nline2", TextNormalizer.Normalize("  line1\r\nline2  "));
        Assert.Equal("hello", TextNormalizer.Normalize("\uFEFFhello\u200B"));
        Assert.Equal("", TextNormalizer.Normalize(null));
        Assert.Equal(0, TextNormalizer.CountCharacters("   "));
        Assert.True(TextNormalizer.IsEmptyOrWhiteSpace(" \n "));
        Assert.False(TextNormalizer.IsEmptyOrWhiteSpace("hi"));

        Assert.False(TextNormalizer.TryValidate("", 8000, out _, out var emptyError));
        Assert.Equal(ErrorCodes.EmptyText, emptyError);

        Assert.False(TextNormalizer.TryValidate(new string('a', 10), 5, out _, out var tooLongError));
        Assert.Equal(ErrorCodes.TextTooLong, tooLongError);

        Assert.True(TextNormalizer.TryValidate("hello", 5, out var normalized, out var okError));
        Assert.Equal("hello", normalized);
        Assert.True(okError is null);
    }
}
