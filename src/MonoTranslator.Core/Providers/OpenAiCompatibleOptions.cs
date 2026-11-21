namespace MonoTranslator.Core.Providers;

/// <summary>OpenAI 兼容 Provider 的连接参数（由 App 层从 settings + DPAPI Key 构造）。</summary>
public sealed record OpenAiCompatibleOptions(
    string BaseUrl,
    string Model,
    string ApiKey,
    double Temperature = 0.2,
    int TimeoutSeconds = 20,
    int MaxTokens = 2048,
    bool UseProxy = true);
