using System.IO;
using System.Windows;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Infrastructure;

/// <summary>加载用户主题覆盖文件：&lt;数据目录&gt;\themes\custom.xaml（回退目录同样查找）。</summary>
public static class ThemeLoader
{
    public static void LoadUserTheme(IAppLogger logger)
    {
        var candidates = new[]
        {
            AppPaths.UserThemePath,
            Path.Combine(AppPaths.FallbackConfigDirectory, "themes", "custom.xaml")
        };

        var path = candidates.FirstOrDefault(File.Exists);
        if (path is null) return;

        try
        {
            var dictionary = new ResourceDictionary { Source = new Uri(path) };
            System.Windows.Application.Current.Resources.MergedDictionaries.Add(dictionary);
            logger.Info($"已加载用户主题：{path}");
        }
        catch (Exception ex)
        {
            logger.Warn($"用户主题加载失败（已回退默认）：{path}", ex);
        }
    }
}
