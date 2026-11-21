using System.Net;
using System.Net.Http.Headers;
using MonoTranslator.Core.Diagnostics;
using MonoTranslator.Core.Models;
using MonoTranslator.Core.Providers;

namespace MonoTranslator.Tests.Cases;

internal static class ProviderTests
{
    public static void Run()
    {
        StreamingSuccess();
        AuthErrorMapping();
        NonStreamFallback();
    }

    private static void StreamingSuccess()
    {
        string? requestBody = null;
        var handler = new FakeHttpMessageHandler(request =>
        {
            requestBody = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            Assert.True(request.RequestUri!.AbsoluteUri.EndsWith("/chat/completions"));
            Assert.Equal("Bearer test-key", request.Headers.Authorization?.ToString());

            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "data: {\"choices\":[{\"delta\":{\"content\":\"你\"}}]}\n\n" +
                    "data: {\"choices\":[{\"delta\":{\"content\":\"好\"}}]}\n\n" +
                    "data: [DONE]\n\n")
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("text/event-stream");
            return response;
        });

        using var provider = new OpenAiCompatibleTranslationProvider(
            new OpenAiCompatibleOptions("https://example.test/v1", "test-model", "test-key"),
            handler);

        var request = new TranslationRequest("hello", "en", "zh-CN", Tone: "formal");
        var deltas = Collect(provider.TranslateAsync(request, CancellationToken.None));
        Assert.Equal("你好", string.Concat(deltas.Select(d => d.Text)));

        Assert.NotNull(requestBody);
        Assert.Contains("\"model\":\"test-model\"", requestBody);
        Assert.Contains("\"stream\":true", requestBody);
        Assert.Contains("\"role\":\"system\"", requestBody);
        Assert.Contains("简体中文", requestBody); // 目标语言名称出现在提示词中
    }

    private static void AuthErrorMapping()
    {
        var handler = new FakeHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent("{\"error\":{\"message\":\"invalid api key\"}}")
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return response;
        });

        using var provider = new OpenAiCompatibleTranslationProvider(
            new OpenAiCompatibleOptions("https://example.test/v1", "m", "bad-key"),
            handler);

        try
        {
            Collect(provider.TranslateAsync(
                new TranslationRequest("hello", "en", "zh-CN"), CancellationToken.None));
            throw new Exception("expected TranslationProviderException");
        }
        catch (TranslationProviderException ex)
        {
            Assert.Equal(ErrorCodes.AuthFailed, ex.ErrorCode);
            Assert.Equal(401, ex.HttpStatusCode);
            Assert.Contains("invalid api key", ex.ProviderMessage);
        }
    }

    private static void NonStreamFallback()
    {
        var handler = new FakeHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"choices\":[{\"message\":{\"content\":\"整段译文\"}}]}")
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return response;
        });

        using var provider = new OpenAiCompatibleTranslationProvider(
            new OpenAiCompatibleOptions("https://example.test/v1", "m", "k"),
            handler);

        var deltas = Collect(provider.TranslateAsync(
            new TranslationRequest("hello", "en", "zh-CN"), CancellationToken.None));
        Assert.Equal("整段译文", string.Concat(deltas.Select(d => d.Text)));
    }

    private static List<T> Collect<T>(IAsyncEnumerable<T> source)
        => Task.Run(async () =>
        {
            var items = new List<T>();
            await foreach (var item in source.ConfigureAwait(false)) items.Add(item);
            return items;
        }).GetAwaiter().GetResult();

    private sealed class FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
