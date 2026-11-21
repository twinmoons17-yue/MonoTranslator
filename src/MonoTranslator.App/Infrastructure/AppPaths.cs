using System.IO;

namespace MonoTranslator.App.Infrastructure;

/// <summary>应用数据目录：%USERPROFILE%\.monoTranslator（用户主目录下的点文件夹）。
/// 若该目录不可用，回退 %USERPROFILE%\.monoTranslator（极少数受限环境）。</summary>
public static class AppPaths
{
    private const string FolderName = ".monoTranslator";
    private static string? _configDirectory;

    public static string AppDirectory { get; } = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);

    public static string ConfigDirectory => _configDirectory ?? Initialize();

    public static bool IsFallbackConfigDirectory =>
        !string.Equals(
            Path.GetFullPath(ConfigDirectory).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetFullPath(HomeDirectory).TrimEnd(Path.DirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);

    public static string ConfigFilePath => Path.Combine(ConfigDirectory, "config.json");

    public static string HistoryFilePath => Path.Combine(ConfigDirectory, "history.json");

    public static string UserThemePath => Path.Combine(ConfigDirectory, "themes", "custom.xaml");

    public static string LogDirectory => Path.Combine(ConfigDirectory, "logs");

    /// <summary>C:\Users\&lt;用户名&gt;\.monoTranslator</summary>
    public static string HomeDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        FolderName);

    public static string FallbackConfigDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MonoTranslator");

    public static string Initialize()
    {
        if (_configDirectory is not null) return _configDirectory;

        var overrideDirectory = Environment.GetEnvironmentVariable("MONOTRANSLATOR_CONFIG_DIR");
        var candidates = string.IsNullOrWhiteSpace(overrideDirectory)
            ? new[]
            {
                HomeDirectory,
                FallbackConfigDirectory,
                Path.Combine(AppDirectory, ".monoTranslator"),
                Path.Combine(Path.GetTempPath(), "MonoTranslator")
            }
            : new[]
            {
                Path.GetFullPath(overrideDirectory),
                FallbackConfigDirectory,
                Path.Combine(AppDirectory, ".monoTranslator"),
                Path.Combine(Path.GetTempPath(), "MonoTranslator")
            };
        Exception? lastError = null;

        foreach (var candidate in candidates)
        {
            try
            {
                Directory.CreateDirectory(candidate);
                ProbeWritable(candidate);
                _configDirectory = candidate;
                break;
            }
            catch (Exception ex)
            {
                lastError = ex;
            }
        }

        if (_configDirectory is null)
        {
            throw new IOException("无法创建 MonoTranslator 数据目录", lastError);
        }

        Directory.CreateDirectory(LogDirectory);
        return _configDirectory;
    }

    private static void ProbeWritable(string directory)
    {
        var probe = Path.Combine(directory, $".probe-{Guid.NewGuid():N}.tmp");
        File.WriteAllText(probe, "ok");
        File.Delete(probe);
    }
}
