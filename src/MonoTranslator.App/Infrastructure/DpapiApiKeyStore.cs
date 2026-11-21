using System.IO;
using System.Text;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Infrastructure;

/// <summary>API Key 加密后写入 settings.Translation.ApiKeyProtected（与 config.json 同文件）。</summary>
public sealed class DpapiApiKeyStore : IApiKeyStore
{
    private readonly IAppSettingsStore _settings;
    private readonly ISecretProtector _protector;
    private readonly IAppLogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public DpapiApiKeyStore(IAppSettingsStore settings, ISecretProtector protector, IAppLogger logger)
    {
        _settings = settings;
        _protector = protector;
        _logger = logger;
    }

    public bool HasKey => !string.IsNullOrWhiteSpace(_settings.Current.Translation.ApiKeyProtected);

    public Task<string?> GetAsync(CancellationToken cancellationToken = default)
    {
        var encoded = _settings.Current.Translation.ApiKeyProtected;
        if (string.IsNullOrWhiteSpace(encoded)) return Task.FromResult(ResolveDevelopmentKey());

        try
        {
            var cipher = Convert.FromBase64String(encoded);
            var plain = _protector.Unprotect(cipher);
            return Task.FromResult<string?>(Encoding.UTF8.GetString(plain));
        }
        catch (Exception ex)
        {
            _logger.Warn("API Key 解密失败", ex);
            return Task.FromResult<string?>(null);
        }
    }

    /// <summary>设置页完成前（M3）的临时密钥来源：环境变量 MONOTRANSLATOR_API_KEY 或 api-key.txt。</summary>
    private static string? ResolveDevelopmentKey()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("MONOTRANSLATOR_API_KEY");
        if (!string.IsNullOrWhiteSpace(fromEnvironment)) return fromEnvironment.Trim();

        try
        {
            var file = Path.Combine(AppPaths.ConfigDirectory, "api-key.txt");
            if (!File.Exists(file)) return null;
            var text = File.ReadAllText(file).Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch
        {
            return null;
        }
    }

    public async Task SetAsync(string? apiKey, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var settings = _settings.Current;
            settings.Translation.ApiKeyProtected = string.IsNullOrWhiteSpace(apiKey)
                ? null
                : Convert.ToBase64String(_protector.Protect(Encoding.UTF8.GetBytes(apiKey.Trim())));
            await _settings.SaveAsync(settings, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }
}
