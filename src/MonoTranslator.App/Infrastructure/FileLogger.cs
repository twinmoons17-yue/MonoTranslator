using System.IO;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Infrastructure;

/// <summary>轻量滚动日志（按天分文件，容量超限时截断）；不记录原文/译文/Key。</summary>
public sealed class FileLogger : IAppLogger
{
    private const long MaxFileBytes = 2 * 1024 * 1024;
    private readonly object _gate = new();
    private readonly string _directory;
    private readonly string _filePath;

    public FileLogger(string? logDirectory = null)
    {
        _directory = logDirectory ?? AppPaths.LogDirectory;
        Directory.CreateDirectory(_directory);
        _filePath = Path.Combine(_directory, $"MonoTranslator-{DateTime.Now:yyyyMMdd}.log");
    }

    public string LogFilePath => _filePath;

    public void Debug(string message, Exception? exception = null) => Write("DEBUG", message, exception);
    public void Info(string message) => Write("INFO", message, null);
    public void Warn(string message, Exception? exception = null) => Write("WARN", message, exception);
    public void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private void Write(string level, string message, Exception? exception)
    {
        var line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
        if (exception is not null) line += $" | {exception.GetType().Name}: {exception.Message}";

        lock (_gate)
        {
            try
            {
                if (File.Exists(_filePath) && new FileInfo(_filePath).Length > MaxFileBytes)
                {
                    var archive = Path.Combine(_directory, $"MonoTranslator-{DateTime.Now:yyyyMMdd-HHmmss}.log");
                    File.Move(_filePath, archive, overwrite: true);
                }

                File.AppendAllText(_filePath, line + Environment.NewLine);
            }
            catch
            {
                // 日志失败不干扰主流程
            }
        }
    }
}
