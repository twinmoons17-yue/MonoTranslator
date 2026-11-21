using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using MonoTranslator.App.Infrastructure;
using MonoTranslator.App.Platform;
using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Models;
using MonoTranslator.Core.Providers;
using MonoTranslator.Core.Settings;
using MonoTranslator.Core.Translation;

namespace MonoTranslator.App.Views;

public partial class FirstRunWindow : Window
{
    private readonly IAppSettingsStore _settingsStore;
    private readonly IApiKeyStore _apiKeyStore;
    private readonly IAppLogger _logger;
    private readonly Action _onCompleted;

    public FirstRunWindow(
        IAppSettingsStore settingsStore,
        IApiKeyStore apiKeyStore,
        IAppLogger logger,
        Action onCompleted)
    {
        _settingsStore = settingsStore;
        _apiKeyStore = apiKeyStore;
        _logger = logger;
        _onCompleted = onCompleted;

        InitializeComponent();
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        WindowEffects.TryEnableAcrylic(this);
    }

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        try { DragMove(); } catch (InvalidOperationException) { }
    }

    private void KeyBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        KeyPlaceholder.Visibility = KeyBox.SecurePassword.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void KeyBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        _ = SaveAsync();
    }

    private async void TestButton_Click(object sender, RoutedEventArgs e) => await TestAsync();

    private async void SaveButton_Click(object sender, RoutedEventArgs e) => await SaveAsync();

    private void SkipButton_Click(object sender, RoutedEventArgs e) => Close();

    private async Task TestAsync()
    {
        var key = KeyBox.Password.Trim();
        if (string.IsNullOrWhiteSpace(key))
        {
            StatusText.Text = "⚠ 请先粘贴 API Key";
            return;
        }

        StatusText.Text = "测试连接中…";
        try
        {
            var settings = _settingsStore.Current.Translation;
            var useProxy = Environment.GetEnvironmentVariable("MONOTRANSLATOR_DISABLE_PROXY") != "1";
            var options = new OpenAiCompatibleOptions(settings.BaseUrl, settings.Model, key, 0.2, 15, UseProxy: useProxy);
            using var provider = new OpenAiCompatibleTranslationProvider(options);
            var stopwatch = Stopwatch.StartNew();
            var builder = new System.Text.StringBuilder();
            await foreach (var delta in provider.TranslateAsync(
                new TranslationRequest("hello", "auto", "zh-CN", "translate", "standard"),
                CancellationToken.None))
            {
                builder.Append(delta.Text);
                if (builder.Length > 30) break;
            }

            stopwatch.Stop();
            var preview = builder.ToString().Replace("\n", " ").Trim();
            if (preview.Length > 30) preview = preview[..30] + "…";
            StatusText.Text = builder.Length == 0
                ? "⚠ 连接成功但返回为空"
                : $"连接成功 ✓ {stopwatch.ElapsedMilliseconds}ms · {preview}";
        }
        catch (TranslationProviderException ex)
        {
            StatusText.Text = $"⚠ 连接失败 [{ex.ErrorCode}] {ex.ProviderMessage ?? ex.Message}";
        }
        catch (Exception ex)
        {
            _logger.Warn("首次引导测试连接失败", ex);
            StatusText.Text = "⚠ 连接失败：" + ex.Message;
        }
    }

    private async Task SaveAsync()
    {
        var key = KeyBox.Password.Trim();
        if (string.IsNullOrWhiteSpace(key))
        {
            StatusText.Text = "⚠ 请先粘贴 API Key";
            return;
        }

        try
        {
            await _apiKeyStore.SetAsync(key);
            var resolved = await _apiKeyStore.GetAsync();
            if (string.IsNullOrWhiteSpace(resolved))
            {
                StatusText.Text = "⚠ 保存后无法读取 API Key，请检查系统权限/DPAPI 是否可用";
                return;
            }

            _logger.Info($"首次引导：API Key 已加密保存到 {AppPaths.ConfigFilePath}");
            StatusText.Text = "已加密保存 ✓";
            _onCompleted();
            await Task.Delay(250);
            Close();
        }
        catch (Exception ex)
        {
            _logger.Error("首次引导保存 Key 失败", ex);
            StatusText.Text = "⚠ 保存失败：" + ex.Message;
        }
    }
}
