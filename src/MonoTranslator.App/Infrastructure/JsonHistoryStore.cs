using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Models;

namespace MonoTranslator.App.Infrastructure;

/// <summary>history.json 本地历史记录（明文，可关闭/清空）。</summary>
public sealed class JsonHistoryStore : IHistoryStore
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
    private readonly List<HistoryEntry> _entries = new();

    public JsonHistoryStore(string path, IAppLogger logger)
    {
        _path = path;
        _logger = logger;
    }

    public event EventHandler? Changed;

    public async Task<IReadOnlyList<HistoryEntry>> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(_path))
            {
                _entries.Clear();
                return Array.Empty<HistoryEntry>();
            }

            try
            {
                var json = await File.ReadAllTextAsync(_path, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
                var file = JsonSerializer.Deserialize<HistoryFile>(json, Options);
                _entries.Clear();
                if (file?.Entries is not null) _entries.AddRange(file.Entries.Where(e => e is not null));
                return _entries.ToArray();
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                _logger.Warn("history.json 读取失败，按空历史继续", ex);
                _entries.Clear();
                return Array.Empty<HistoryEntry>();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task AppendAsync(HistoryEntry entry, int maxEntries, CancellationToken cancellationToken = default)
    {
        if (entry is null) return;
        maxEntries = Math.Clamp(maxEntries, 1, 500);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _entries.Insert(0, entry);
            if (_entries.Count > maxEntries)
            {
                _entries.RemoveRange(maxEntries, _entries.Count - maxEntries);
            }

            await SaveCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Warn("历史记录写入失败", ex);
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _entries.Clear();
            await SaveCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async Task SaveCoreAsync(CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        var json = JsonSerializer.Serialize(new HistoryFile(1, _entries), Options);
        var temp = _path + ".tmp";
        await File.WriteAllTextAsync(temp, json, new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);

        try
        {
            if (File.Exists(_path)) File.Replace(temp, _path, null);
            else File.Move(temp, _path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            File.Move(temp, _path, overwrite: true);
        }
    }

    private sealed record HistoryFile(int SchemaVersion, List<HistoryEntry> Entries);
}
