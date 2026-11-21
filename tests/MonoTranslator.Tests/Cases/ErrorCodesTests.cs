using MonoTranslator.Core.Diagnostics;

namespace MonoTranslator.Tests.Cases;

internal static class ErrorCodesTests
{
    public static void Run()
    {
        Assert.True(ErrorCodes.IsRetryable(ErrorCodes.NetworkError));
        Assert.True(ErrorCodes.IsRetryable(ErrorCodes.Timeout));
        Assert.True(ErrorCodes.IsRetryable(ErrorCodes.RateLimited));
        Assert.False(ErrorCodes.IsRetryable(ErrorCodes.AuthFailed));
        Assert.False(ErrorCodes.IsRetryable(null));
        Assert.True(ErrorCodes.UserMessage(ErrorCodes.AuthFailed).Length > 0);
        Assert.True(ErrorCodes.UserMessage("unknown").Length > 0);
    }
}
