namespace MonoTranslator.Tests;

internal static class Assert
{
    public static void True(bool condition, string? message = null)
    {
        if (!condition) throw new Exception(message ?? "expected true");
    }

    public static void False(bool condition, string? message = null) => True(!condition, message ?? "expected false");

    public static void Equal<T>(T expected, T actual, string? message = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new Exception(message ?? $"expected '{expected}' but got '{actual}'");
        }
    }

    public static void NotNull(object? value, string? message = null) => True(value is not null, message ?? "expected not null");

    public static void Contains(string expected, string? actual, string? message = null)
    {
        if (actual is null || !actual.Contains(expected, StringComparison.Ordinal))
        {
            throw new Exception(message ?? $"expected '{actual}' to contain '{expected}'");
        }
    }

    public static void Throws<TException>(Action action, string? message = null) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new Exception(message ?? $"expected {typeof(TException).Name}");
    }
}
