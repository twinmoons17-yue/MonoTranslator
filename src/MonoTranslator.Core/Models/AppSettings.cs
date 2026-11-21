namespace MonoTranslator.Core.Models;

/// <summary>应用设置（对应 用户目录 `.monoTranslator\config.json`，Schema v2）。</summary>
public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 2;
    public HotkeySettings Hotkey { get; set; } = new();
    public TranslationSettings Translation { get; set; } = new();
    public BehaviorSettings Behavior { get; set; } = new();
    public HistorySettings History { get; set; } = new();
    public List<TranslationPreset> CustomPresets { get; set; } = new();
    public UiSettings Ui { get; set; } = new();
}

public sealed class HotkeySettings
{
    public bool Enabled { get; set; } = true;
    public string Gesture { get; set; } = "Ctrl+Alt+T";
}

public sealed class TranslationSettings
{
    public string Provider { get; set; } = "openai-compatible";
    public string BaseUrl { get; set; } = "https://api.deepseek.com/v1";
    public string Model { get; set; } = "deepseek-flash";

    /// <summary>DPAPI 加密后的 API Key（Base64）。null/空 = 未配置。明文绝不写盘。</summary>
    public string? ApiKeyProtected { get; set; }

    public string ActivePresetId { get; set; } = "translate";
    public string SourceLanguage { get; set; } = "auto";

    /// <summary>目标语言；Coder 风格 UI 默认 "auto"（源中文→EN，否则→ZH）。</summary>
    public string TargetLanguage { get; set; } = "auto";

    /// <summary>语气：standard / informal / formal（默认正式）。</summary>
    public string Tone { get; set; } = "formal";

    public bool Stream { get; set; } = true;
    public double Temperature { get; set; } = 0.2;
    public int TimeoutSeconds { get; set; } = 20;
    public int MaxInputCharacters { get; set; } = 8000;
}

public sealed class BehaviorSettings
{
    public bool AutoCopyResult { get; set; } = true;
    public bool AutoPasteToPreviousApp { get; set; } = true;
    public bool HideAfterPaste { get; set; } = true;
    public bool AutoTranslateOnIdle { get; set; }
    public int IdleTranslateDelayMs { get; set; } = 700;
    public bool HideOnDeactivate { get; set; }
    public bool RestoreFocusOnHide { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool KeepInputBetweenSessions { get; set; }
}

public sealed class HistorySettings
{
    public bool Enabled { get; set; } = true;
    public int MaxEntries { get; set; } = 50;
}

public sealed class UiSettings
{
    public string Theme { get; set; } = "coder";
    public double WindowWidth { get; set; } = 244;
    public double WindowHeight { get; set; } = 209;
    public string? LastScreenDeviceName { get; set; }

    /// <summary>上次关闭/隐藏时的窗口位置（DIP，虚拟屏幕坐标）；null = 首次启动，居中。</summary>
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }

    /// <summary>翻译窗口是否置顶显示（默认 true，不被其他窗口覆盖；可通过窗口 📌 或设置页关闭）。</summary>
    public bool AlwaysOnTop { get; set; } = true;
}
