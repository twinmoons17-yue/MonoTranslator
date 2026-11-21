using MonoTranslator.Core.Translation;

namespace MonoTranslator.Tests.Cases;

internal static class ResultCleanerTests
{
    public static void Run()
    {
        Assert.Equal("你好", ResultCleaner.Clean("“你好”", "hello"));
        Assert.Equal("你好", ResultCleaner.Clean("译文：你好", "hello"));
        Assert.Equal("\"原文引用\"", ResultCleaner.Clean("\"原文引用\"", "\"原文引用\""));
        Assert.Equal("你好\n", ResultCleaner.Clean("你好", "hello\n"));
        Assert.Equal("", ResultCleaner.Clean(null, "hello"));
        Assert.Equal("hello", ResultCleaner.Clean(" hello ", "你好"));
    }
}
