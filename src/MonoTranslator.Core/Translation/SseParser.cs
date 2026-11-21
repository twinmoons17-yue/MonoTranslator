using System.Text.Json;

namespace MonoTranslator.Core.Translation;

public readonly record struct SseEvent(string? Data, bool IsDone);

/// <summary>OpenAI 兼容接口的 SSE 行解析（纯逻辑，便于离线单测）。</summary>
public static class SseParser
{
    public const string DoneToken = "[DONE]";

    /// <summary>解析单行 SSE；非 data 行 / 空行返回 null。</summary>
    public static SseEvent? ParseLine(string? line)
    {
        if (string.IsNullOrEmpty(line)) return null;
        if (line[0] == ':') return null; // 注释/心跳

        var colon = line.IndexOf(':');
        if (colon <= 0) return null;

        var field = line[..colon];
        if (!field.Equals("data", StringComparison.OrdinalIgnoreCase)) return null;

        var payload = line[(colon + 1)..].TrimStart();
        if (payload.Length == 0) return null;

        return payload == DoneToken
            ? new SseEvent(null, true)
            : new SseEvent(payload, false);
    }

    public static IEnumerable<SseEvent> Parse(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        foreach (var line in lines)
        {
            var parsed = ParseLine(line);
            if (parsed is null) continue;
            yield return parsed.Value;
            if (parsed.Value.IsDone) yield break;
        }
    }

    /// <summary>从流式 chunk 中提取增量文本（choices[0].delta.content / message.content）。</summary>
    public static string? ExtractDeltaContent(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array) return null;
            if (choices.GetArrayLength() == 0) return null;

            var choice = choices[0];
            if (choice.TryGetProperty("delta", out var delta) &&
                delta.TryGetProperty("content", out var content) &&
                content.ValueKind == JsonValueKind.String)
            {
                return content.GetString();
            }

            if (choice.TryGetProperty("message", out var message) &&
                message.TryGetProperty("content", out var messageContent) &&
                messageContent.ValueKind == JsonValueKind.String)
            {
                return messageContent.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    /// <summary>从错误帧提取 "code: message"（无则 null）。</summary>
    public static string? ExtractErrorMessage(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("error", out var error) ||
                error.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var code = error.TryGetProperty("code", out var codeElement) && codeElement.ValueKind == JsonValueKind.String
                ? codeElement.GetString()
                : null;
            var message = error.TryGetProperty("message", out var messageElement) && messageElement.ValueKind == JsonValueKind.String
                ? messageElement.GetString()
                : null;

            if (string.IsNullOrWhiteSpace(message)) return code;
            return string.IsNullOrWhiteSpace(code) ? message : $"{code}: {message}";
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
