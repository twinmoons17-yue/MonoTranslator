using System.Diagnostics;
using System.Text;
using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Diagnostics;
using MonoTranslator.Core.Models;
using MonoTranslator.Core.Providers;

namespace MonoTranslator.App;

/// <summary>一次翻译会话：调用 Provider、聚合流式结果、映射错误、写历史。</summary>
public sealed class TranslationSessionController : IDisposable
{
    private readonly IAppSettingsStore _settingsStore;
    private readonly IApiKeyStore _apiKeyStore;
    private readonly IHistoryStore _historyStore;
    private readonly IAppLogger _logger;
    private CancellationTokenSource? _cancellation;

    public TranslationSessionController(
        IAppSettingsStore settingsStore,
        IApiKeyStore apiKeyStore,
        IHistoryStore historyStore,
        IAppLogger logger)
    {
        _settingsStore = settingsStore;
        _apiKeyStore = apiKeyStore;
        _historyStore = historyStore;
        _logger = logger;
    }

    public void Cancel()
    {
        try
        {
            _cancellation?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // ignore
        }
    }

    public async Task<TranslationOutcome> TranslateAsync(
        TranslationRequest request,
        IProgress<TranslationUpdate>? progress = null,
        CancellationToken cancellationToken = default)
    {
        Cancel();
        var previous = _cancellation;
        previous?.Dispose();

        var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _cancellation = linked;
        var token = linked.Token;

        var translation = _settingsStore.Current.Translation;
        var apiKey = await _apiKeyStore.GetAsync(token).ConfigureAwait(true);

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return Failure(
                ErrorCodes.ProviderNotConfigured,
                "尚未配置 API Key（M3 设置页完成前可用环境变量 MONOTRANSLATOR_API_KEY 或 api-key.txt）");
        }

        var useProxy = Environment.GetEnvironmentVariable("MONOTRANSLATOR_DISABLE_PROXY") != "1";
        var baseUrl = Environment.GetEnvironmentVariable("MONOTRANSLATOR_BASE_URL") ?? translation.BaseUrl;
        var model = Environment.GetEnvironmentVariable("MONOTRANSLATOR_MODEL") ?? translation.Model;
        var options = new OpenAiCompatibleOptions(
            baseUrl,
            model,
            apiKey,
            translation.Temperature,
            translation.TimeoutSeconds,
            UseProxy: useProxy);

        using var provider = new OpenAiCompatibleTranslationProvider(options);
        var builder = new StringBuilder();
        var stopwatch = Stopwatch.StartNew();
        progress?.Report(new TranslationUpdate(TranslationUpdateKind.Started, ProviderId: provider.Id));

        try
        {
            await foreach (var delta in provider.TranslateAsync(request, token).ConfigureAwait(true))
            {
                builder.Append(delta.Text);
                progress?.Report(new TranslationUpdate(TranslationUpdateKind.Delta, builder.ToString(), provider.Id));
            }

            stopwatch.Stop();
            var text = builder.ToString();

            if (string.IsNullOrWhiteSpace(text))
            {
                var invalid = Failure(ErrorCodes.InvalidResponse, ErrorCodes.UserMessage(ErrorCodes.InvalidResponse));
                progress?.Report(new TranslationUpdate(TranslationUpdateKind.Failed, Failure: invalid.Failure));
                return invalid;
            }

            var outcome = new TranslationOutcome(
                true, text, request.SourceLanguage, request.TargetLanguage, provider.Id,
                stopwatch.ElapsedMilliseconds, null,
                new[] { new TranslationAttempt(provider.Id, true, stopwatch.ElapsedMilliseconds) });

            progress?.Report(new TranslationUpdate(TranslationUpdateKind.Completed, text, provider.Id));
            await AppendHistoryAsync(request, text).ConfigureAwait(true);
            return outcome;
        }
        catch (TranslationProviderException ex)
        {
            stopwatch.Stop();
            var failure = new TranslationFailure(
                ex.ErrorCode, ErrorCodes.UserMessage(ex.ErrorCode),
                ex.HttpStatusCode, ex.ProviderMessage, ex.IsRetryable);
            progress?.Report(new TranslationUpdate(TranslationUpdateKind.Failed, builder.ToString(), provider.Id, Failure: failure));
            _logger.Warn($"翻译失败：{ex.ErrorCode} {ex.ProviderMessage}");
            return new TranslationOutcome(false, builder.ToString(), request.SourceLanguage, request.TargetLanguage,
                provider.Id, stopwatch.ElapsedMilliseconds, failure,
                new[] { new TranslationAttempt(provider.Id, false, stopwatch.ElapsedMilliseconds, ex.ErrorCode) });
        }
        catch (OperationCanceledException)
        {
            var failure = new TranslationFailure(ErrorCodes.Canceled, "翻译已取消");
            progress?.Report(new TranslationUpdate(TranslationUpdateKind.Failed, builder.ToString(), provider.Id, Failure: failure));
            return new TranslationOutcome(false, builder.ToString(), request.SourceLanguage, request.TargetLanguage,
                provider.Id, stopwatch.ElapsedMilliseconds, failure,
                new[] { new TranslationAttempt(provider.Id, false, stopwatch.ElapsedMilliseconds, ErrorCodes.Canceled) });
        }
        catch (Exception ex)
        {
            _logger.Error("翻译发生未预期异常", ex);
            var failure = new TranslationFailure(ErrorCodes.InvalidResponse, "翻译服务返回异常，请重试", IsRetryable: true);
            progress?.Report(new TranslationUpdate(TranslationUpdateKind.Failed, builder.ToString(), provider.Id, Failure: failure));
            return new TranslationOutcome(false, builder.ToString(), request.SourceLanguage, request.TargetLanguage,
                provider.Id, stopwatch.ElapsedMilliseconds, failure,
                new[] { new TranslationAttempt(provider.Id, false, stopwatch.ElapsedMilliseconds, failure.Code) });
        }
    }

    public void Dispose()
    {
        Cancel();
        _cancellation?.Dispose();
        _cancellation = null;
    }

    private async Task AppendHistoryAsync(TranslationRequest request, string translatedText)
    {
        try
        {
            var settings = _settingsStore.Current;
            if (!settings.History.Enabled) return;

            var entry = new HistoryEntry(
                Guid.NewGuid().ToString("N"),
                request.Text,
                translatedText,
                request.SourceLanguage,
                request.TargetLanguage,
                request.PresetId,
                OpenAiCompatibleTranslationProvider.ProviderId,
                DateTimeOffset.Now);

            await _historyStore.AppendAsync(entry, settings.History.MaxEntries).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _logger.Warn("写入历史记录失败", ex);
        }
    }

    private static TranslationOutcome Failure(string code, string message) => new(
        false, string.Empty, "auto", "auto", null, 0,
        new TranslationFailure(code, message),
        Array.Empty<TranslationAttempt>());
}
