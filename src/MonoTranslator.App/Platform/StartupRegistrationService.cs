using System.IO;
using Microsoft.Win32;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Platform;

/// <summary>开机自启：写 HKCU\Software\Microsoft\Windows\CurrentVersion\Run。</summary>
public sealed class StartupRegistrationService : IStartupRegistrationService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MonoTranslator";

    private readonly IAppLogger _logger;

    public StartupRegistrationService(IAppLogger logger)
    {
        _logger = logger;
    }

    public bool IsEnabled
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
                var value = key?.GetValue(ValueName) as string;
                return !string.IsNullOrWhiteSpace(value);
            }
            catch (Exception ex)
            {
                _logger.Warn("读取开机自启状态失败", ex);
                return false;
            }
        }
    }

    public bool TrySetEnabled(bool enabled, out string? errorMessage)
    {
        errorMessage = null;
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (key is null)
            {
                errorMessage = "无法打开 Run 注册表项";
                return false;
            }

            if (enabled)
            {
                var exePath = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "MonoTranslator.exe");
                key.SetValue(ValueName, $"\"{exePath}\" --autostart");
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.Warn("写入开机自启失败", ex);
            errorMessage = ex.Message;
            return false;
        }
    }
}
