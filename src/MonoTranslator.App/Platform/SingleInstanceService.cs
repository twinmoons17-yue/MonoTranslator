using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Platform;

/// <summary>互斥体 + 命名管道单实例；沙箱等环境管道不可用时降级为仅互斥体。</summary>
public sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = "Local\\MonoTranslator.Instance.v1";
    private const string PipeName = "MonoTranslator.Instance.v1";

    private readonly IAppLogger _logger;
    private Mutex? _mutex;
    private CancellationTokenSource? _cancellation;
    private bool _disposed;

    public SingleInstanceService(IAppLogger logger)
    {
        _logger = logger;
    }

    public event EventHandler<string>? CommandReceived;

    public bool IsPrimary { get; private set; }

    public bool TryAcquirePrimary()
    {
        try
        {
            _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
            if (!createdNew)
            {
                _mutex.Dispose();
                _mutex = null;
                return false;
            }

            IsPrimary = true;
            StartPipeServer();
            return true;
        }
        catch (Exception ex)
        {
            // 无法创建互斥体时按主实例继续，避免程序无法启动
            _logger.Warn("单实例互斥体创建失败，按主实例继续", ex);
            IsPrimary = true;
            return true;
        }
    }

    public async Task<bool> TrySendCommandAsync(string command, CancellationToken cancellationToken = default)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMilliseconds(1500));
            await client.ConnectAsync(timeout.Token).ConfigureAwait(false);

            await using var writer = new StreamWriter(client, new UTF8Encoding(false));
            await writer.WriteLineAsync(JsonSerializer.Serialize(new { command })).ConfigureAwait(false);
            await writer.FlushAsync().ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Warn("向已有实例发送命令失败", ex);
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _cancellation = null;

        try
        {
            _mutex?.ReleaseMutex();
        }
        catch
        {
            // 非拥有线程释放会抛异常，忽略
        }

        _mutex?.Dispose();
        _mutex = null;
    }

    private void StartPipeServer()
    {
        _cancellation = new CancellationTokenSource();
        var token = _cancellation.Token;

        _ = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.In,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);

                    await server.WaitForConnectionAsync(token).ConfigureAwait(false);
                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var line = await reader.ReadLineAsync(token).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        CommandReceived?.Invoke(this, ParseCommand(line));
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (UnauthorizedAccessException ex)
                {
                    _logger.Warn("命名管道不可用，单实例命令降级（仍可通过热键/托盘使用）", ex);
                    break;
                }
                catch (IOException ex)
                {
                    _logger.Warn("单实例管道异常，500ms 后重试", ex);
                    try
                    {
                        await Task.Delay(500, token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
        }, token);
    }

    private static string ParseCommand(string line)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            if (document.RootElement.TryGetProperty("command", out var command) &&
                command.ValueKind == JsonValueKind.String)
            {
                return command.GetString() ?? "show";
            }
        }
        catch (JsonException)
        {
        }

        return line.Trim();
    }
}
