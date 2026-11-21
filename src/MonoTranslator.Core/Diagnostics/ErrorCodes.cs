namespace MonoTranslator.Core.Diagnostics;

public static class ErrorCodes
{
    public const string EmptyText = "EMPTY_TEXT";
    public const string TextTooLong = "TEXT_TOO_LONG";
    public const string ProviderNotConfigured = "PROVIDER_NOT_CONFIGURED";
    public const string InvalidRequest = "INVALID_REQUEST";
    public const string AuthFailed = "AUTH_FAILED";
    public const string RateLimited = "RATE_LIMITED";
    public const string NetworkError = "NETWORK_ERROR";
    public const string Timeout = "TIMEOUT";
    public const string ServerError = "SERVER_ERROR";
    public const string InvalidResponse = "INVALID_RESPONSE";
    public const string Canceled = "CANCELED";
    public const string ClipboardBusy = "CLIPBOARD_BUSY";
    public const string FocusRestoreFailed = "FOCUS_RESTORE_FAILED";
    public const string PasteFailed = "PASTE_FAILED";
    public const string HotkeyConflict = "HOTKEY_CONFLICT";
    public const string SettingsCorrupted = "SETTINGS_CORRUPTED";
    public const string ApiKeyDecryptFailed = "API_KEY_DECRYPT_FAILED";
    public const string ConfigFileUnwritable = "CONFIG_FILE_UNWRITABLE";
    public const string HistoryWriteFailed = "HISTORY_WRITE_FAILED";

    private static readonly HashSet<string> Retryable = new(StringComparer.Ordinal)
    {
        RateLimited, NetworkError, Timeout, ServerError, InvalidResponse
    };

    public static bool IsRetryable(string? code) => code is not null && Retryable.Contains(code);

    public static string UserMessage(string? code) => code switch
    {
        EmptyText => "请先输入要翻译的文本",
        TextTooLong => "文本过长，请分段翻译",
        ProviderNotConfigured => "尚未配置翻译服务，请到设置中填写 API Key",
        InvalidRequest => "翻译服务参数有误，请检查服务设置",
        AuthFailed => "API Key 无效或已过期，请检查设置",
        RateLimited => "请求太频繁或额度不足，请稍后重试",
        NetworkError => "网络连接失败，请检查网络后重试",
        Timeout => "请求超时，请重试",
        ServerError => "翻译服务暂时不可用，请稍后重试",
        InvalidResponse => "翻译服务返回异常，请重试",
        ClipboardBusy => "已翻译，但复制到剪贴板失败，请手动复制",
        FocusRestoreFailed => "无法切回原窗口，结果已复制到剪贴板",
        PasteFailed => "自动粘贴失败，结果已复制到剪贴板，请手动粘贴",
        HotkeyConflict => "快捷键被其他程序占用，请在设置中更换",
        SettingsCorrupted => "配置已损坏，已恢复默认设置",
        ApiKeyDecryptFailed => "无法读取已保存的 API Key，请重新输入",
        ConfigFileUnwritable => "配置文件无法保存，请检查目录权限",
        HistoryWriteFailed => "历史记录保存失败（不影响翻译）",
        _ => "发生未知错误"
    };
}
