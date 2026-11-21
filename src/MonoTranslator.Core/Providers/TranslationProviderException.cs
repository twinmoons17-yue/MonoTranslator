namespace MonoTranslator.Core.Providers;

/// <summary>Provider 抛出的可映射异常（错误码来自 ErrorCodes）。</summary>
public sealed class TranslationProviderException : Exception
{
    public TranslationProviderException(
        string errorCode,
        string message,
        int? httpStatusCode = null,
        string? providerMessage = null,
        bool isRetryable = false,
        Exception? innerException = null)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
        HttpStatusCode = httpStatusCode;
        ProviderMessage = providerMessage;
        IsRetryable = isRetryable;
    }

    public string ErrorCode { get; }
    public int? HttpStatusCode { get; }
    public string? ProviderMessage { get; }
    public bool IsRetryable { get; }
}
