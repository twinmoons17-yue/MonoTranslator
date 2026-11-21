using System.IO;
using System.Text.Json;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Infrastructure;

/// <summary>
/// 当当前配置目录没有 API Key（例如受限环境回退到 exe 目录）时，
/// 从其他已知配置位置读取并复用 DPAPI 密文，避免重复要求用户输入 Key。
/// </summary>
internal static class ApiKeyRecovery
{
    public static async Task<bool> TryAdoptAsync(
        IAppSettingsStore settingsStore,
        ISecretProtector protector,
        IAppLogger logger,
        CancellationToken cancellationToken = default)
    {
        var current = settingsStore.Current;
        if (!string.IsNullOrWhiteSpace(current.Translation.ApiKeyProtected)) return false;

        var currentPath = Path.GetFullPath(AppPaths.ConfigFilePath);
        foreach (var candidate in CandidatePaths())
        {
            var path = Path.GetFullPath(candidate);
            if (string.Equals(path, currentPath, StringComparison.OrdinalIgnoreCase)) continue;
            if (!File.Exists(path)) continue;

            try
            {
                if (!TryReadProtectedKey(path, out var encoded) || string.IsNullOrWhiteSpace(encoded)) continue;

                // 只采用本机当前用户 DPAPI 能解开的密文，避免旧版本/其他用户配置造成误判。
                try
                {
                    protector.Unprotect(Convert.FromBase64String(encoded));
                }
                catch
                {
                    continue;
                }

                current.Translation.ApiKeyProtected = encoded;
                await settingsStore.SaveAsync(current, cancellationToken).ConfigureAwait(true);
                logger.Info($"已复用其他配置目录中的 API Key：{path}");
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                logger.Warn($"读取备用配置失败：{path}", ex);
            }
        }

        return false;
    }

    private static IEnumerable<string> CandidatePaths()
    {
        yield return Path.Combine(AppPaths.HomeDirectory, "config.json");
        yield return Path.Combine(AppPaths.FallbackConfigDirectory, "config.json");
        yield return Path.Combine(AppPaths.AppDirectory, ".monoTranslator", "config.json");
        yield return Path.Combine(Path.GetTempPath(), "MonoTranslator", "config.json");
    }

    private static bool TryReadProtectedKey(string path, out string? encoded)
    {
        encoded = null;
        var json = File.ReadAllText(path);
        using var document = JsonDocument.Parse(json);
        if (!TryGetPropertyIgnoreCase(document.RootElement, "translation", out var translation)) return false;
        if (!TryGetPropertyIgnoreCase(translation, "apiKeyProtected", out var key)) return false;
        if (key.ValueKind != JsonValueKind.String) return false;
        encoded = key.GetString();
        return !string.IsNullOrWhiteSpace(encoded);
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }
}
