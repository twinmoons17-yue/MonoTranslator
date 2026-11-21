using MonoTranslator.Core.Models;

namespace MonoTranslator.Core.Abstractions;

public interface IAppSettingsStore
{
    AppSettings Current { get; }
    Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}

/// <summary>API Key 的读写封装：明文只在内存；落盘为 config.json 的 apiKeyProtected 字段（DPAPI 密文）。</summary>
public interface IApiKeyStore
{
    bool HasKey { get; }
    Task<string?> GetAsync(CancellationToken cancellationToken = default);
    Task SetAsync(string? apiKey, CancellationToken cancellationToken = default);
}

/// <summary>平台无关的 DPAPI 抽象；实现位于 App/Infrastructure。</summary>
public interface ISecretProtector
{
    byte[] Protect(ReadOnlySpan<byte> plaintext);
    byte[] Unprotect(ReadOnlySpan<byte> ciphertext);
}
