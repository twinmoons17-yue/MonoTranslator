using System.Diagnostics;
using System.Reflection;
using MonoTranslator.App.Infrastructure;
using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Diagnostics;
using MonoTranslator.Core.Models;
using MonoTranslator.Core.Providers;
using MonoTranslator.Core.Settings;
using MonoTranslator.Core.Translation;

namespace MonoTranslator.App.ViewModels;

/// <summary>M3 设置页：服务/Key/翻译偏好/行为/快捷键/历史/自启。</summary>
public sealed class SettingsViewModel : ObservableObject
{
    private readonly IAppSettingsStore _settingsStore;
    private readonly IApiKeyStore _apiKeyStore;
    private readonly IHistoryStore _historyStore;
    private readonly IStartupRegistrationService _startupRegistration;
    private readonly IAppLogger _logger;

    private string _baseUrl;
    private string _model;
    private string _targetLanguage;
    private string _hotkeyText;
    private string _statusText = "修改后点击保存生效";
    private string _historyCountText = "历史记录：—";
    private bool _autoCopyResult;
    private bool _autoPasteToPreviousApp;
    private bool _startWithWindows;
    private bool _historyEnabled;
    private bool _alwaysOnTop;
    private bool _isBusy;
    private bool _hasSavedKey;
    private TranslationPreset _selectedPreset;
    private ToneOption _selectedTone;
    private string _historyMaxEntriesText;

    public SettingsViewModel(
        IAppSettingsStore settingsStore,
        IApiKeyStore apiKeyStore,
        IHistoryStore historyStore,
        IStartupRegistrationService startupRegistration,
        IAppLogger logger)
    {
        _settingsStore = settingsStore;
        _apiKeyStore = apiKeyStore;
        _historyStore = historyStore;
        _startupRegistration = startupRegistration;
        _logger = logger;

        var settings = settingsStore.Current;
        _baseUrl = settings.Translation.BaseUrl;
        _model = settings.Translation.Model;
        _targetLanguage = settings.Translation.TargetLanguage;
        _hotkeyText = settings.Hotkey.Gesture;
        _autoCopyResult = settings.Behavior.AutoCopyResult;
        _autoPasteToPreviousApp = settings.Behavior.AutoPasteToPreviousApp;
        _startWithWindows = startupRegistration.IsEnabled;
        _historyEnabled = settings.History.Enabled;
        _alwaysOnTop = settings.Ui.AlwaysOnTop;
        _historyMaxEntriesText = settings.History.MaxEntries.ToString();
        _hasSavedKey = apiKeyStore.HasKey;

        Presets = PresetCatalog.Default.BuiltInPresets;
        _selectedPreset = PresetCatalog.Default.Find(settings.Translation.ActivePresetId) ?? Presets[0];

        Tones =
        [
            new ToneOption("standard", "标准"),
            new ToneOption("informal", "非正式"),
            new ToneOption("formal", "正式")
        ];
        _selectedTone = Tones.FirstOrDefault(t => t.Code.Equals(settings.Translation.Tone, StringComparison.OrdinalIgnoreCase)) ?? Tones[2];

        DataDirectory = AppPaths.ConfigDirectory;
        ConfigFilePath = AppPaths.ConfigFilePath;
        VersionText = $"MonoTranslator {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0"}";
        AuthorText = "作者：单面性拾月 / Monotober";

        _ = RefreshHistoryCountAsync();
    }

    public IReadOnlyList<TranslationPreset> Presets { get; }
    public IReadOnlyList<ToneOption> Tones { get; }
    public string DataDirectory { get; }
    public string ConfigFilePath { get; }
    public string VersionText { get; }
    public string AuthorText { get; }

    public string BaseUrl { get => _baseUrl; set => SetProperty(ref _baseUrl, value); }
    public string Model { get => _model; set => SetProperty(ref _model, value); }
    public string TargetLanguage { get => _targetLanguage; set => SetProperty(ref _targetLanguage, value); }
    public string HotkeyText { get => _hotkeyText; set => SetProperty(ref _hotkeyText, value); }
    public string StatusText { get => _statusText; set => SetProperty(ref _statusText, value); }
    public string HistoryCountText { get => _historyCountText; set => SetProperty(ref _historyCountText, value); }
    public string HistoryMaxEntriesText { get => _historyMaxEntriesText; set => SetProperty(ref _historyMaxEntriesText, value); }
    public bool AutoCopyResult { get => _autoCopyResult; set => SetProperty(ref _autoCopyResult, value); }
    public bool AutoPasteToPreviousApp { get => _autoPasteToPreviousApp; set => SetProperty(ref _autoPasteToPreviousApp, value); }
    public bool StartWithWindows { get => _startWithWindows; set => SetProperty(ref _startWithWindows, value); }
    public bool HistoryEnabled { get => _historyEnabled; set => SetProperty(ref _historyEnabled, value); }
    public bool AlwaysOnTop { get => _alwaysOnTop; set => SetProperty(ref _alwaysOnTop, value); }
    public bool IsBusy { get => _isBusy; set => SetProperty(ref _isBusy, value); }
    public bool HasSavedKey { get => _hasSavedKey; set => SetProperty(ref _hasSavedKey, value); }

    public TranslationPreset SelectedPreset
    {
        get => _selectedPreset;
        set { if (SetProperty(ref _selectedPreset, value)) OnPropertyChanged(nameof(PresetHint)); }
    }

    public ToneOption SelectedTone
    {
        get => _selectedTone;
        set => SetProperty(ref _selectedTone, value);
    }

    public string PresetHint => _selectedPreset.Description;
    public string KeyStatusText => HasSavedKey ? "已保存（留空则不修改）" : "尚未保存，请填写后保存";

    public event EventHandler? Saved;

    public async Task<string?> GetStoredKeyAsync()
    {
        try
        {
            return await _apiKeyStore.GetAsync();
        }
        catch (Exception ex)
        {
            _logger.Warn("读取 API Key 失败", ex);
            return null;
        }
    }

    public bool TrySetHotkey(string text)
    {
        if (!HotkeyGesture.TryParse(text, out var gesture, out var error))
        {
            StatusText = "⚠ 快捷键无效：" + (error ?? text);
            return false;
        }

        HotkeyText = gesture.ToString();
        return true;
    }

    public async Task<bool> SaveAsync(string apiKey)
    {
        if (IsBusy) return false;

        try
        {
            var baseUrl = BaseUrl.Trim();
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                StatusText = "⚠ BaseUrl 必须是 http/https 绝对地址";
                return false;
            }

            if (string.IsNullOrWhiteSpace(Model))
            {
                StatusText = "⚠ 模型名不能为空";
                return false;
            }

            if (!HotkeyGesture.TryParse(HotkeyText, out var hotkey, out var hotkeyError))
            {
                StatusText = "⚠ 快捷键无效：" + (hotkeyError ?? HotkeyText);
                return false;
            }

            var target = TargetLanguage.Trim();
            if (string.IsNullOrEmpty(target)) target = "auto";
            if (!target.Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                if (!LanguageCodes.TryResolve(target, out var resolvedTarget))
                {
                    StatusText = "⚠ 目标语言无效：auto / EN / ZH / JP…";
                    return false;
                }

                target = resolvedTarget;
            }

            if (!int.TryParse(HistoryMaxEntriesText.Trim(), out var maxEntries) || maxEntries is < 1 or > 500)
            {
                StatusText = "⚠ 历史条数需为 1–500";
                return false;
            }

            IsBusy = true;
            StatusText = "保存中…";

            var settings = _settingsStore.Current;
            settings.Translation.BaseUrl = baseUrl;
            settings.Translation.Model = Model.Trim();
            settings.Translation.ActivePresetId = SelectedPreset.Id;
            settings.Translation.Tone = SelectedTone.Code;
            settings.Translation.TargetLanguage = target;
            settings.Translation.SourceLanguage = "auto";
            settings.Hotkey.Gesture = hotkey.ToString();
            settings.Behavior.AutoCopyResult = AutoCopyResult;
            settings.Behavior.AutoPasteToPreviousApp = AutoPasteToPreviousApp;
            settings.History.Enabled = HistoryEnabled;
            settings.History.MaxEntries = maxEntries;
            settings.Ui.AlwaysOnTop = AlwaysOnTop;

            await _settingsStore.SaveAsync(settings);

            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                await _apiKeyStore.SetAsync(apiKey.Trim());
                HasSavedKey = true;
                OnPropertyChanged(nameof(KeyStatusText));
            }

            var startupOk = _startupRegistration.TrySetEnabled(StartWithWindows, out var startupError);
            if (!startupOk)
            {
                StatusText = "⚠ 设置已保存，但开机自启写入失败：" + startupError;
            }
            else
            {
                StatusText = "已保存 ✓";
            }

            Saved?.Invoke(this, EventArgs.Empty);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error("保存设置失败", ex);
            StatusText = "⚠ 保存失败：" + ex.Message;
            return false;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(KeyStatusText));
        }
    }

    public async Task TestConnectionAsync(string apiKey)
    {
        if (IsBusy) return;

        IsBusy = true;
        StatusText = "测试连接中…";

        try
        {
            var key = string.IsNullOrWhiteSpace(apiKey) ? await _apiKeyStore.GetAsync() : apiKey.Trim();
            if (string.IsNullOrWhiteSpace(key))
            {
                StatusText = "⚠ 请先填写 API Key";
                return;
            }

            if (!Uri.TryCreate(BaseUrl.Trim(), UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                StatusText = "⚠ BaseUrl 无效";
                return;
            }

            var target = TargetLanguage.Trim();
            if (string.IsNullOrEmpty(target) || target.Equals("auto", StringComparison.OrdinalIgnoreCase) ||
                !LanguageCodes.TryResolve(target, out target))
            {
                target = "zh-CN";
            }

            var useProxy = Environment.GetEnvironmentVariable("MONOTRANSLATOR_DISABLE_PROXY") != "1";
            var options = new OpenAiCompatibleOptions(BaseUrl.Trim(), Model.Trim(), key, 0.2, 15, UseProxy: useProxy);
            using var provider = new OpenAiCompatibleTranslationProvider(options);
            var request = new TranslationRequest("hello", "auto", target, SelectedPreset.Id, SelectedTone.Code);
            var stopwatch = Stopwatch.StartNew();
            var builder = new System.Text.StringBuilder();
            await foreach (var delta in provider.TranslateAsync(request, CancellationToken.None))
            {
                builder.Append(delta.Text);
                if (builder.Length > 40) break;
            }

            stopwatch.Stop();
            if (builder.Length == 0)
            {
                StatusText = "⚠ 连接成功但返回为空";
            }
            else
            {
                var preview = builder.ToString().Replace("\n", " ").Trim();
                if (preview.Length > 40) preview = preview[..40] + "…";
                StatusText = $"连接成功 ✓ {stopwatch.ElapsedMilliseconds}ms · {preview}";
            }
        }
        catch (TranslationProviderException ex)
        {
            StatusText = $"⚠ 连接失败 [{ex.ErrorCode}] {ex.ProviderMessage ?? ex.Message}";
        }
        catch (Exception ex)
        {
            _logger.Warn("测试连接失败", ex);
            StatusText = "⚠ 连接失败：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ClearStoredKeyAsync()
    {
        try
        {
            await _apiKeyStore.SetAsync(null);
            HasSavedKey = false;
            OnPropertyChanged(nameof(KeyStatusText));
            StatusText = "已清除 API Key";
        }
        catch (Exception ex)
        {
            StatusText = "⚠ 清除失败：" + ex.Message;
        }
    }

    public async Task ClearHistoryAsync()
    {
        try
        {
            await _historyStore.ClearAsync();
            await RefreshHistoryCountAsync();
            StatusText = "历史记录已清空 ✓";
        }
        catch (Exception ex)
        {
            _logger.Warn("清空历史失败", ex);
            StatusText = "⚠ 清空历史失败：" + ex.Message;
        }
    }

    public async Task RefreshHistoryCountAsync()
    {
        try
        {
            var entries = await _historyStore.LoadAsync();
            HistoryCountText = $"历史记录：{entries.Count} 条";
        }
        catch
        {
            HistoryCountText = "历史记录：读取失败";
        }
    }
}
