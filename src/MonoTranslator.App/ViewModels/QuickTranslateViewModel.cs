using System.Collections.ObjectModel;
using System.Windows.Input;
using MonoTranslator.App.Infrastructure;
using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Diagnostics;
using MonoTranslator.Core.Models;
using MonoTranslator.Core.Settings;
using MonoTranslator.Core.Translation;

namespace MonoTranslator.App.ViewModels;

public sealed record ToneOption(string Code, string Label);

/// <summary>Coder 风格主窗口 ViewModel：语言短码、内容、语气、流式译文、关闭并粘贴。</summary>
public sealed class QuickTranslateViewModel : ObservableObject
{
    private static readonly ToneOption[] AllTones =
    [
        new("standard", "标准"),
        new("informal", "非正式"),
        new("formal", "正式")
    ];

    private readonly AppSettings _settings;
    private readonly IAppSettingsStore _settingsStore;
    private readonly IClipboardService _clipboard;
    private readonly TranslationSessionController _session;
    private readonly IAppLogger _logger;
    private readonly Func<bool, Task> _hideRequested;
    private readonly Action _openSettingsRequested;
    private readonly IHistoryStore? _historyStore;

    private string _languageCode = "EN";
    private string _inputText = string.Empty;
    private string _resultText = string.Empty;
    private string _statusText = "Enter 进入输入";
    private string _toneLabel = "正式";
    private bool _isTonePopupOpen;
    private bool _isTranslating;
    private bool _pasteEnabled;
    private bool _isHistoryOpen;
    private bool _isContentFocused;
    private bool _isResultFocused;

    public QuickTranslateViewModel(
        AppSettings settings,
        IAppSettingsStore settingsStore,
        IClipboardService clipboard,
        TranslationSessionController session,
        IAppLogger logger,
        Func<bool, Task> hideRequested,
        Action openSettingsRequested,
        IHistoryStore? historyStore = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settingsStore = settingsStore;
        _clipboard = clipboard;
        _session = session;
        _logger = logger;
        _hideRequested = hideRequested;
        _openSettingsRequested = openSettingsRequested;
        _historyStore = historyStore;

        ToneOptions = AllTones;
        ToneLabel = AllTones.FirstOrDefault(t => t.Code.Equals(settings.Translation.Tone, StringComparison.OrdinalIgnoreCase))?.Label ?? "正式";
        _pasteEnabled = settings.Behavior.AutoPasteToPreviousApp;
        _languageCode = LanguageCodes.ToBadge(ResolveTargetCode());

        TranslateCommand = new RelayCommand(() => _ = TranslateAsync());
        CopyCommand = new RelayCommand(() => _ = CopyResultAsync());
        CloseCommand = new RelayCommand(() => _ = RequestCloseAsync(false));
        PasteAndCloseCommand = new RelayCommand(() => _ = RequestCloseAsync(true));
        TogglePasteCommand = new RelayCommand(TogglePaste);
        SelectToneCommand = new RelayCommand(parameter =>
        {
            if (parameter is ToneOption option) _ = SelectToneAsync(option.Code);
        });
        OpenSettingsCommand = new RelayCommand(() => _openSettingsRequested());
        ToggleHistoryCommand = new RelayCommand(() => IsHistoryOpen = !IsHistoryOpen);
        ClearHistoryCommand = new RelayCommand(() => _ = ClearHistoryAsync());

        if (_historyStore is not null)
        {
            _historyStore.Changed += OnHistoryChanged;
            _ = LoadHistoryAsync();
        }
    }

    public event EventHandler? ResultFocusRequested;

    public IReadOnlyList<ToneOption> ToneOptions { get; }

    public string LanguageCode
    {
        get => _languageCode;
        set
        {
            var normalized = NormalizeLanguageInput(value);
            SetProperty(ref _languageCode, normalized);
        }
    }

    public string InputText
    {
        get => _inputText;
        set
        {
            if (!SetProperty(ref _inputText, value)) return;
            OnPropertyChanged(nameof(IsInputEmpty));
            OnPropertyChanged(nameof(ShowContentPlaceholder));
            if (IsAutoTarget) LanguageCode = LanguageCodes.ToBadge(ResolveTargetCode());
        }
    }

    public string ResultText
    {
        get => _resultText;
        set
        {
            if (!SetProperty(ref _resultText, value)) return;
            OnPropertyChanged(nameof(IsResultEmpty));
            OnPropertyChanged(nameof(ShowResultPlaceholder));
        }
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public string ToneLabel
    {
        get => _toneLabel;
        set => SetProperty(ref _toneLabel, value);
    }

    public bool IsTonePopupOpen
    {
        get => _isTonePopupOpen;
        set => SetProperty(ref _isTonePopupOpen, value);
    }

    public bool IsTranslating
    {
        get => _isTranslating;
        private set => SetProperty(ref _isTranslating, value);
    }

    public bool IsHistoryOpen
    {
        get => _isHistoryOpen;
        set => SetProperty(ref _isHistoryOpen, value);
    }

    public ObservableCollection<HistoryEntry> HistoryEntries { get; } = new();
    public bool HasHistory => HistoryEntries.Count > 0;

    public bool PasteEnabled
    {
        get => _pasteEnabled;
        set
        {
            if (!SetProperty(ref _pasteEnabled, value)) return;
            _settings.Behavior.AutoPasteToPreviousApp = value;
            SaveSettings();
            StatusText = value ? "关闭时将自动粘贴到原应用" : "仅复制到剪贴板";
        }
    }

    public bool IsInputEmpty => string.IsNullOrEmpty(InputText);
    public bool IsResultEmpty => string.IsNullOrEmpty(ResultText);

    /// <summary>本次呼出是否通过选中文本捕获填入了 Content（决定初始焦点落在 Content 而不是语言行）。</summary>
    public bool HasCapturedSelection { get; private set; }

    public bool IsContentFocused
    {
        get => _isContentFocused;
        private set
        {
            if (SetProperty(ref _isContentFocused, value)) OnPropertyChanged(nameof(ShowContentPlaceholder));
        }
    }

    public bool IsResultFocused
    {
        get => _isResultFocused;
        private set
        {
            if (SetProperty(ref _isResultFocused, value)) OnPropertyChanged(nameof(ShowResultPlaceholder));
        }
    }

    public bool ShowContentPlaceholder => IsInputEmpty && !IsContentFocused;
    public bool ShowResultPlaceholder => IsResultEmpty && !IsResultFocused;
    public string PasteLabel => PasteEnabled ? "粘贴 开" : "粘贴 关";
    public string ModelDisplay => _settings.Translation.Model;
    public double? SavedWindowLeft => _settings.Ui.WindowLeft;
    public double? SavedWindowTop => _settings.Ui.WindowTop;

    /// <summary>翻译窗口置顶；切换后立即保存，可通过头部 📌 或设置页修改。</summary>
    public bool AlwaysOnTop
    {
        get => _settings.Ui.AlwaysOnTop;
        set
        {
            if (_settings.Ui.AlwaysOnTop == value) return;
            _settings.Ui.AlwaysOnTop = value;
            OnPropertyChanged();
            SaveSettings();
            StatusText = value ? "窗口置顶：开" : "窗口置顶：关（可被其他窗口覆盖）";
        }
    }

    public ICommand TranslateCommand { get; }
    public ICommand CopyCommand { get; }
    public ICommand CloseCommand { get; }
    public ICommand PasteAndCloseCommand { get; }
    public ICommand TogglePasteCommand { get; }
    public ICommand SelectToneCommand { get; }
    public ICommand OpenSettingsCommand { get; }
    public ICommand ToggleHistoryCommand { get; }
    public ICommand ClearHistoryCommand { get; }

    private bool IsAutoTarget => _settings.Translation.TargetLanguage.Equals("auto", StringComparison.OrdinalIgnoreCase);

    public void OnShown()
    {
        HasCapturedSelection = false;
        if (!_settings.Behavior.KeepInputBetweenSessions)
        {
            InputText = string.Empty;
            ResultText = string.Empty;
        }

        IsTonePopupOpen = false;
        IsTranslating = false;
        LanguageCode = LanguageCodes.ToBadge(ResolveTargetCode());
        StatusText = "Enter 进入输入";
    }

    public bool CommitLanguage()
    {
        var raw = LanguageCode.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            StatusText = "请输入语言代码或名称，如 EN / 俄语 / Russian";
            LanguageCode = LanguageCodes.ToBadge(ResolveTargetCode());
            return false;
        }

        if (raw.Equals("AUTO", StringComparison.OrdinalIgnoreCase))
        {
            _settings.Translation.TargetLanguage = "auto";
            SaveSettings();
            LanguageCode = LanguageCodes.ToBadge(ResolveTargetCode());
            StatusText = "目标语言：AI 识别（中文 ↔ 英文）";
            return true;
        }

        if (!LanguageCodes.TryResolve(raw, out var code) || code.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            StatusText = $"不支持的语言：{raw}（可输入 EN / 俄语 / Russian）";
            LanguageCode = LanguageCodes.ToBadge(ResolveTargetCode());
            return false;
        }

        _settings.Translation.TargetLanguage = code;
        SaveSettings();
        LanguageCode = LanguageCodes.ToBadge(code);
        StatusText = $"目标语言：{LanguageCatalog.Default.Find(code)?.DisplayName ?? code}";
        return true;
    }

    public async Task TranslateAsync()
    {
        var text = TextNormalizer.Normalize(InputText);
        if (text.Length == 0)
        {
            StatusText = "请输入要翻译的内容";
            return;
        }

        if (text.Length > _settings.Translation.MaxInputCharacters)
        {
            StatusText = $"内容过长（最多 {_settings.Translation.MaxInputCharacters} 字符）";
            return;
        }

        var target = ResolveTargetCode();
        if (target.Equals("auto", StringComparison.OrdinalIgnoreCase)) target = "zh-CN";

        IsTranslating = true;
        ResultText = string.Empty;
        StatusText = "// 翻译中…";

        var request = new TranslationRequest(
            text,
            "auto",
            target,
            _settings.Translation.ActivePresetId,
            _settings.Translation.Tone);

        var progress = new Progress<TranslationUpdate>(update =>
        {
            switch (update.Kind)
            {
                case TranslationUpdateKind.Delta:
                    ResultText = update.Text;
                    StatusText = "// 翻译中…";
                    break;
                case TranslationUpdateKind.Failed:
                    StatusText = "⚠ " + (update.Failure?.Message ?? "翻译失败");
                    break;
            }
        });

        try
        {
            var outcome = await _session.TranslateAsync(request, progress);
            IsTranslating = false;

            if (outcome.Success)
            {
                ResultText = outcome.Text;
                var copied = _settings.Behavior.AutoCopyResult && await _clipboard.TrySetTextAsync(outcome.Text);
                StatusText = copied ? "已复制 ✓  Enter 关闭并粘贴" : "翻译完成  Enter 关闭并粘贴";
                ResultFocusRequested?.Invoke(this, EventArgs.Empty);
            }
            else if (outcome.Failure?.Code != ErrorCodes.Canceled)
            {
                StatusText = "⚠ " + (outcome.Failure?.Message ?? "翻译失败");
            }
            else
            {
                StatusText = "已取消";
            }
        }
        catch (Exception ex)
        {
            IsTranslating = false;
            _logger.Error("翻译异常", ex);
            StatusText = "⚠ 翻译异常，请重试";
        }
    }

    public async Task CopyResultAsync()
    {
        if (IsResultEmpty)
        {
            StatusText = "没有可复制的内容";
            return;
        }

        var ok = await _clipboard.TrySetTextAsync(ResultText);
        StatusText = ok ? "已复制 ✓" : "复制失败，请手动复制";
        if (ok) ResultFocusRequested?.Invoke(this, EventArgs.Empty);
    }

    public async Task SelectToneAsync(string toneCode)
    {
        var option = AllTones.FirstOrDefault(t => t.Code.Equals(toneCode, StringComparison.OrdinalIgnoreCase));
        if (option is null) return;

        _settings.Translation.Tone = option.Code;
        ToneLabel = option.Label;
        IsTonePopupOpen = false;
        SaveSettings();

        if (!IsInputEmpty)
        {
            await TranslateAsync();
        }
        else
        {
            StatusText = $"语气：{option.Label}";
        }
    }

    public async Task RequestCloseAsync(bool pasteRequested)
    {
        _session.Cancel();
        await _hideRequested(pasteRequested && PasteEnabled);
    }

    public void CancelTranslation() => _session.Cancel();

    public void ToggleTonePopup() => IsTonePopupOpen = !IsTonePopupOpen;

    public void SetContentFocused(bool focused) => IsContentFocused = focused;
    public void SetResultFocused(bool focused) => IsResultFocused = focused;

    /// <summary>呼出前捕获到选中文本：填入 Content，并默认翻译为中文。</summary>
    public void ApplyCapturedSelection(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        HasCapturedSelection = true;
        _settings.Translation.TargetLanguage = "zh-CN";
        SaveSettings();
        InputText = text.Trim();
        ResultText = string.Empty;
        LanguageCode = LanguageCodes.ToBadge("zh-CN");
        StatusText = "已捕获选中文本 · 按 Enter 翻译为中文";
    }

    public void UseHistoryEntry(HistoryEntry entry)
    {
        if (entry is null) return;
        InputText = entry.SourceText;
        ResultText = entry.TranslatedText;
        IsHistoryOpen = false;
        StatusText = "已从历史回填";
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        // JsonHistoryStore 的 Changed 可能在写文件的线程池线程上触发；
        // 集合绑定在 UI 线程，必须切回 Dispatcher，否则历史面板不会刷新。
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null)
        {
            _ = LoadHistoryAsync();
            return;
        }

        _ = dispatcher.InvokeAsync(() => _ = LoadHistoryAsync());
    }

    private async Task LoadHistoryAsync()
    {
        if (_historyStore is null) return;
        try
        {
            var entries = await _historyStore.LoadAsync().ConfigureAwait(false);
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher is null) return;

            await dispatcher.InvokeAsync(() =>
            {
                HistoryEntries.Clear();
                foreach (var entry in entries) HistoryEntries.Add(entry);
                OnPropertyChanged(nameof(HasHistory));
            });
        }
        catch (Exception ex)
        {
            _logger.Warn("加载历史记录失败", ex);
        }
    }

    private async Task ClearHistoryAsync()
    {
        if (_historyStore is null) return;
        try
        {
            await _historyStore.ClearAsync();
            HistoryEntries.Clear();
            OnPropertyChanged(nameof(HasHistory));
            IsHistoryOpen = false;
            StatusText = "历史记录已清空";
        }
        catch (Exception ex)
        {
            _logger.Warn("清空历史记录失败", ex);
        }
    }

    public void Dispose()
    {
        if (_historyStore is not null) _historyStore.Changed -= OnHistoryChanged;
    }

    private void TogglePaste()
    {
        PasteEnabled = !PasteEnabled;
        OnPropertyChanged(nameof(PasteLabel));
    }

    private string ResolveTargetCode()
    {
        var configured = _settings.Translation.TargetLanguage;
        if (!configured.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            return LanguageCatalog.Default.Find(configured)?.Code ?? configured;
        }

        var detected = LanguageDetector.Detect(InputText);
        return detected is null ? "en" : LanguageCodes.ResolveAutoTarget(detected);
    }

    private static string NormalizeLanguageInput(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var chars = value.Trim().ToUpperInvariant()
            .Where(c => char.IsLetter(c) || c == '-')
            .Take(6)
            .ToArray();
        return new string(chars);
    }

    private async void SaveSettings()
    {
        try
        {
            await _settingsStore.SaveAsync(_settingsStore.Current);
        }
        catch (Exception ex)
        {
            _logger.Warn("保存设置失败", ex);
        }
    }
}
