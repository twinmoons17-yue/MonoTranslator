using System.IO;
using System.Security;
using Microsoft.Win32;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Platform;

/// <summary>尝试把本程序的托盘图标设为 Windows 11“常驻显示”（IsPromoted=1）。</summary>
internal static class TrayIconPromoter
{
    private const string SettingsKeyPath = @"Control Panel\NotifyIconSettings";

    public static bool TryPromote(IAppLogger logger)
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath)) return false;

        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(SettingsKeyPath, writable: true);
            if (root is null) return false;

            var normalizedExe = Normalize(exePath);
            foreach (var subKeyName in root.GetSubKeyNames())
            {
                using var sub = root.OpenSubKey(subKeyName, writable: false);
                if (sub?.GetValue("ExecutablePath") is not string rawPath) continue;

                string candidate;
                try
                {
                    candidate = Normalize(Environment.ExpandEnvironmentVariables(rawPath).Trim().Trim('"'));
                }
                catch
                {
                    continue;
                }

                if (!string.Equals(candidate, normalizedExe, StringComparison.OrdinalIgnoreCase)) continue;

                if (sub.GetValue("IsPromoted") is int promoted && promoted != 0) return true;

                using var write = root.OpenSubKey(subKeyName, writable: true);
                write?.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                logger.Info($"托盘图标已设为常驻显示：{exePath}");
                return true;
            }

            // 某些 Windows 11 环境不会为第三方应用自动建立 NotifyIconSettings 条目；
            // 预创建一个稳定条目，让“其他系统托盘图标”设置能识别并常驻显示。
            var keyName = StableKeyName(normalizedExe);
            using (var created = root.CreateSubKey(keyName, writable: true))
            {
                if (created is not null)
                {
                    created.SetValue("UID", 1, RegistryValueKind.DWord);
                    created.SetValue("ExecutablePath", exePath, RegistryValueKind.String);
                    created.SetValue("InitialTooltip", "MonoTranslator", RegistryValueKind.String);
                    created.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                    logger.Info($"已预创建托盘图标设置并设为常驻：{keyName}");
                    return true;
                }
            }
        }
        catch (SecurityException)
        {
            // 受限策略/沙箱禁止写 HKCU 时静默降级，由调用方给出托盘提示。
        }
        catch (Exception ex)
        {
            logger.Warn("设置托盘图标常驻显示失败（不影响使用）", ex);
        }

        return false;
    }

    private static string Normalize(string path) => Path.GetFullPath(path).TrimEnd('\\');

    private static string StableKeyName(string normalizedExePath)
    {
        // 稳定 64 位 FNV-1a，避免每次启动生成不同注册表项。
        var hash = 14695981039346656037UL;
        foreach (var b in System.Text.Encoding.UTF8.GetBytes(normalizedExePath + "|1"))
        {
            hash ^= b;
            hash *= 1099511628211UL;
        }

        return hash.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
