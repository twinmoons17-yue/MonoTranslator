using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Models;
using MonoTranslator.Core.Settings;

namespace MonoTranslator.App.Infrastructure;

/// <summary>用户目录 config.json 的原子读写；损坏时备份并回退默认。</summary>
public sealed class JsonSettingsStore : IAppSettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly string _path;
    private readonly IAppLogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public JsonSettingsStore(string path, IAppLogger logger)
    {
        _path = path;
        _logger = logger;
        Current = SettingsDefaults.Create();
    }

    public AppSettings Current { get; private set; }

    public string FilePath => _path;

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await LoadCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var normalized = SettingsMigration.Normalize(settings);
            var json = JsonSerializer.Serialize(normalized, Options);
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            var tempPath = _path + ".tmp";
            await File.WriteAllTextAsync(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken)
                .ConfigureAwait(false);

            try
            {
                if (File.Exists(_path))
                {
                    File.Replace(tempPath, _path, _path + ".bak");
                }
                else
                {
                    File.Move(tempPath, _path);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                File.Move(tempPath, _path, overwrite: true);
            }

            Current = normalized;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<AppSettings> LoadCoreAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path))
        {
            Current = SettingsDefaults.Create();
            return Current;
        }

        try
        {
            var json = await File.ReadAllTextAsync(_path, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, Options);
            Current = SettingsMigration.Normalize(settings);
            return Current;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            BackupCorruptFile();
            _logger.Warn("config.json 读取失败，已回退默认设置", ex);
            Current = SettingsDefaults.Create();
            return Current;
        }
    }

    private void BackupCorruptFile()
    {
        try
        {
            var backup = $"{_path}.corrupt-{DateTime.Now:yyyyMMddHHmmss}";
            File.Copy(_path, backup, overwrite: true);
            _logger.Warn($"已备份损坏配置：{backup}");
        }
        catch (Exception ex)
        {
            _logger.Warn("备份损坏配置失败", ex);
        }
    }
}
