using System.IO;
using MonoTranslator.App.Infrastructure;
using MonoTranslator.App.Platform;
using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Models;

namespace MonoTranslator.App;

/// <summary>手工组合根（无第三方 DI）。</summary>
public sealed class Bootstrapper : IDisposable
{
    public Bootstrapper()
    {
        AppPaths.Initialize();
        Logger = new FileLogger();
        SingleInstance = new SingleInstanceService(Logger);
        SettingsStore = new JsonSettingsStore(AppPaths.ConfigFilePath, Logger);
        SecretProtector = new DpapiSecretProtector();
        ApiKeyStore = new DpapiApiKeyStore(SettingsStore, SecretProtector, Logger);
        HistoryStore = new JsonHistoryStore(AppPaths.HistoryFilePath, Logger);
        Clipboard = new ClipboardService();
        ForegroundWindows = new ForegroundWindowService();
        AutoPaste = new AutoPasteService(ForegroundWindows, Logger);
        Hotkey = new GlobalHotkeyService(Logger);
        StartupRegistration = new StartupRegistrationService(Logger);
        Session = new TranslationSessionController(SettingsStore, ApiKeyStore, HistoryStore, Logger);
    }

    public IAppLogger Logger { get; }
    public SingleInstanceService SingleInstance { get; }
    public IAppSettingsStore SettingsStore { get; }
    public ISecretProtector SecretProtector { get; }
    public IApiKeyStore ApiKeyStore { get; }
    public IHistoryStore HistoryStore { get; }
    public IClipboardService Clipboard { get; }
    public IForegroundWindowService ForegroundWindows { get; }
    public IAutoPasteService AutoPaste { get; }
    public IGlobalHotkeyService Hotkey { get; }
    public IStartupRegistrationService StartupRegistration { get; }
    public TranslationSessionController Session { get; }
    public AppSettings Settings => SettingsStore.Current;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await SettingsStore.LoadAsync(cancellationToken).ConfigureAwait(true);
        await ApiKeyRecovery.TryAdoptAsync(SettingsStore, SecretProtector, Logger, cancellationToken).ConfigureAwait(true);

        if (!File.Exists(AppPaths.ConfigFilePath))
        {
            await SettingsStore.SaveAsync(SettingsStore.Current, cancellationToken).ConfigureAwait(true);
        }

        Logger.Info($"配置文件：{AppPaths.ConfigFilePath}；API Key：{(ApiKeyStore.HasKey ? "已保存" : "未保存")}");
        if (AppPaths.IsFallbackConfigDirectory)
        {
            Logger.Warn("当前为受限环境（用户目录不可写，使用回退配置目录）；系统托盘图标可能无法显示，建议从资源管理器启动。");
        }

        try
        {
            await HistoryStore.LoadAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            Logger.Warn("加载历史记录失败（不影响启动）", ex);
        }

        Logger.Info($"MonoTranslator 启动；配置目录：{AppPaths.ConfigDirectory}");
    }

    public AppController CreateAppController() => new(
        Logger,
        SettingsStore,
        ApiKeyStore,
        Clipboard,
        ForegroundWindows,
        AutoPaste,
        Hotkey,
        SingleInstance,
        Session,
        HistoryStore,
        StartupRegistration);

    public void Dispose()
    {
        Session.Dispose();
        Hotkey.Dispose();
        SingleInstance.Dispose();
    }
}
