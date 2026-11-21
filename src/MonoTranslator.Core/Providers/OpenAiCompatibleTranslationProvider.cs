using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Diagnostics;
using MonoTranslator.Core.Models;
using MonoTranslator.Core.Translation;

namespace MonoTranslator.Core.Providers;

/// <summary>OpenAI 兼容 Chat Completions（SSE 流式）Provider。</summary>
public sealed class OpenAiCompatibleTranslationProvider : ITranslationProvider, IDisposable
{
    public const string ProviderId = "openai-compatible";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly OpenAiCompatibleOptions _options;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsClient;

    public OpenAiCompatibleTranslationProvider(OpenAiCompatibleOptions options, HttpMessageHandler? handler = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));

        if (handler is null)
        {
            var sockets = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                ConnectTimeout = TimeSpan.FromSeconds(10),
                UseProxy = _options.UseProxy
            };
            _httpClient = new HttpClient(sockets);
            _ownsClient = true;
        }
        else
        {
            _httpClient = new HttpClient(handler, disposeHandler: false);
            _ownsClient = false;
        }
    }

    public string Id => ProviderId;
    public string DisplayName => "OpenAI 兼容";
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.ApiKey) &&
        !string.IsNullOrWhiteSpace(_options.BaseUrl) &&
        !string.IsNullOrWhiteSpace(_options.Model);

    public async IAsyncEnumerable<TranslationDelta> TranslateAsync(
        TranslationRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            throw new TranslationProviderException(
                ErrorCodes.ProviderNotConfigured,
                "OpenAI 兼容 Provider 未配置（BaseUrl / Model / API Key）");
        }

        var preset = PresetCatalog.Default.Find(request.PresetId);
        var prompt = PromptBuilder.Build(request, preset);
        var endpoint = BuildEndpoint(_options.BaseUrl);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 5, 120)));

        var payload = new
        {
            model = _options.Model,
            messages = new object[]
            {
                new { role = "system", content = prompt.SystemPrompt },
                new { role = "user", content = prompt.UserPrompt }
            },
            temperature = Math.Clamp(_options.Temperature, 0, 2),
            stream = true,
            max_tokens = ComputeMaxTokens(prompt.UserPrompt)
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json")
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        httpRequest.Headers.UserAgent.ParseAdd("MonoTranslator/0.2");

        HttpResponseMessage response;
        try
        {
            response = await _httpClient
                .SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw new TranslationProviderException(ErrorCodes.Canceled, "翻译已取消");
        }
        catch (OperationCanceledException)
        {
            throw new TranslationProviderException(ErrorCodes.Timeout, "请求超时", isRetryable: true);
        }
        catch (HttpRequestException ex)
        {
            throw new TranslationProviderException(ErrorCodes.NetworkError, "网络连接失败", isRetryable: true, innerException: ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var body = await ReadBodySafelyAsync(response, timeoutCts.Token).ConfigureAwait(false);
                throw MapHttpError((int)response.StatusCode, body);
            }

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (mediaType is not null && mediaType.Contains("application/json", StringComparison.OrdinalIgnoreCase))
            {
                // 兼容服务忽略 stream=true 时返回整包 JSON
                var body = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
                var content = SseParser.ExtractDeltaContent(body);
                if (!string.IsNullOrEmpty(content)) yield return new TranslationDelta(content);
                yield break;
            }

            Stream stream;
            try
            {
                stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw new TranslationProviderException(ErrorCodes.Canceled, "翻译已取消");
            }
            catch (OperationCanceledException)
            {
                throw new TranslationProviderException(ErrorCodes.Timeout, "请求超时", isRetryable: true);
            }

            await using (stream.ConfigureAwait(false))
            {
                using var reader = new StreamReader(stream, Encoding.UTF8);

                while (true)
                {
                    string? line;
                    try
                    {
                        line = await reader.ReadLineAsync(timeoutCts.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw new TranslationProviderException(ErrorCodes.Canceled, "翻译已取消");
                    }
                    catch (OperationCanceledException)
                    {
                        throw new TranslationProviderException(ErrorCodes.Timeout, "请求超时", isRetryable: true);
                    }

                    if (line is null) break;
                    var parsed = SseParser.ParseLine(line);
                    if (parsed is null) continue;
                    if (parsed.Value.IsDone) break;

                    var data = parsed.Value.Data;
                    var providerError = SseParser.ExtractErrorMessage(data);
                    if (!string.IsNullOrWhiteSpace(providerError))
                    {
                        throw new TranslationProviderException(
                            ErrorCodes.InvalidResponse,
                            "翻译服务返回错误",
                            providerMessage: providerError,
                            isRetryable: true);
                    }

                    var delta = SseParser.ExtractDeltaContent(data);
                    if (!string.IsNullOrEmpty(delta))
                    {
                        yield return new TranslationDelta(delta);
                    }
                }
            }
        }
    }

    public void Dispose()
    {
        if (_ownsClient) _httpClient.Dispose();
    }

    private static string BuildEndpoint(string baseUrl)
    {
        var trimmed = baseUrl.Trim().TrimEnd('/');
        if (trimmed.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) return trimmed;
        return trimmed + "/chat/completions";
    }

    private static int ComputeMaxTokens(string text)
    {
        var chars = text?.Length ?? 0;
        return Math.Clamp(chars * 2, 512, 4096);
    }

    private static async Task<string> ReadBodySafelyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return body.Length <= 2000 ? body : body[..2000];
        }
        catch
        {
            return string.Empty;
        }
    }

    private static TranslationProviderException MapHttpError(int statusCode, string body)
    {
        var providerMessage = SseParser.ExtractErrorMessage(body);
        if (string.IsNullOrWhiteSpace(providerMessage))
        {
            providerMessage = string.IsNullOrWhiteSpace(body) ? null : body.Length > 300 ? body[..300] : body;
        }

        return statusCode switch
        {
            400 or 404 => new TranslationProviderException(ErrorCodes.InvalidRequest, "请求参数/模型名错误", statusCode, providerMessage),
            401 or 403 => new TranslationProviderException(ErrorCodes.AuthFailed, "API Key 无效或权限不足", statusCode, providerMessage),
            429 => new TranslationProviderException(ErrorCodes.RateLimited, "请求太频繁或额度不足", statusCode, providerMessage, isRetryable: true),
            >= 500 => new TranslationProviderException(ErrorCodes.ServerError, "翻译服务暂时不可用", statusCode, providerMessage, isRetryable: true),
            _ => new TranslationProviderException(ErrorCodes.InvalidResponse, "翻译服务返回异常", statusCode, providerMessage, isRetryable: true)
        };
    }
}
