using System.IO;
using System.Windows;
using SizeToContent = System.Windows.SizeToContent;
using System.Windows.Threading;
using MonoTranslator.App.Infrastructure;
using MonoTranslator.App.ViewModels;
using MonoTranslator.App.Views;
using MonoTranslator.Core.Abstractions;
using MonoTranslator.Core.Settings;

namespace MonoTranslator.App;

public partial class App : System.Windows.Application
{
    private Bootstrapper? _bootstrapper;
    private AppController? _controller;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        var screenshotPath = GetArgument(e.Args, "--screenshot");
        var selfTestPath = GetArgument(e.Args, "--selftest");
        var smokePath = GetArgument(e.Args, "--smoke");
        var glassPath = GetArgument(e.Args, "--glass");
        var apiDemoPath = GetArgument(e.Args, "--api-demo");
        var importKeyPath = GetArgument(e.Args, "--import-key");
        var settingsShotPath = GetArgument(e.Args, "--settings-shot");
        var onboardingShotPath = GetArgument(e.Args, "--onboarding-shot");
        var historyShotPath = GetArgument(e.Args, "--history-shot");
        var showOnStart = e.Args.Any(a => a.Equals("--show", StringComparison.OrdinalIgnoreCase));
        var autostart = e.Args.Any(a => a.Equals("--autostart", StringComparison.OrdinalIgnoreCase));

        try
        {
            _bootstrapper = new Bootstrapper();
            await _bootstrapper.InitializeAsync();
            ThemeLoader.LoadUserTheme(_bootstrapper.Logger);

            if (screenshotPath is not null)
            {
                await CaptureScreenshotAsync(_bootstrapper, screenshotPath);
                Shutdown(0);
                return;
            }

            if (glassPath is not null)
            {
                await CaptureGlassAsync(_bootstrapper, glassPath);
                Shutdown(0);
                return;
            }

            if (importKeyPath is not null)
            {
                var ok = await ImportKeyAsync(_bootstrapper, importKeyPath);
                Shutdown(ok ? 0 : 1);
                return;
            }

            if (settingsShotPath is not null)
            {
                await CaptureSettingsShotAsync(_bootstrapper, settingsShotPath);
                Shutdown(0);
                return;
            }

            if (onboardingShotPath is not null)
            {
                await CaptureOnboardingShotAsync(_bootstrapper, onboardingShotPath);
                Shutdown(0);
                return;
            }

            if (historyShotPath is not null)
            {
                await CaptureHistoryShotAsync(_bootstrapper, historyShotPath);
                Shutdown(0);
                return;
            }

            if (apiDemoPath is not null)
            {
                var ok = await RunApiDemoAsync(_bootstrapper, apiDemoPath);
                Shutdown(ok ? 0 : 1);
                return;
            }

            if (selfTestPath is not null)
            {
                var passed = await RunSelfTestAsync(_bootstrapper, selfTestPath);
                Shutdown(passed ? 0 : 1);
                return;
            }

            if (smokePath is not null)
            {
                var passed = await RunSmokeAsync(_bootstrapper, smokePath);
                Shutdown(passed ? 0 : 1);
                return;
            }

            if (!_bootstrapper.SingleInstance.TryAcquirePrimary())
            {
                await _bootstrapper.SingleInstance.TrySendCommandAsync("show");
                _bootstrapper.Logger.Info("已有实例在运行，询问是否重启当前版本");

                var restart = System.Windows.MessageBox.Show(
                    "MonoTranslator 已在运行。\n\n如果你看不到翻译窗口或系统托盘图标，可能是旧版实例未退出。\n\n是否结束已有实例并启动当前版本？\n（选“否”会保留已有实例并退出）",
                    "MonoTranslator",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) == MessageBoxResult.Yes;

                if (!restart)
                {
                    Shutdown(0);
                    return;
                }

                foreach (var process in System.Diagnostics.Process.GetProcessesByName("MonoTranslator"))
                {
                    if (process.Id == Environment.ProcessId) continue;
                    try
                    {
                        process.Kill(entireProcessTree: true);
                        process.WaitForExit(2000);
                        _bootstrapper.Logger.Info($"已结束旧实例：PID {process.Id}");
                    }
                    catch (Exception ex)
                    {
                        _bootstrapper.Logger.Warn($"结束旧实例失败：PID {process.Id}", ex);
                    }
                }

                await Task.Delay(400);
                if (!_bootstrapper.SingleInstance.TryAcquirePrimary())
                {
                    _bootstrapper.Logger.Warn("结束旧实例后仍无法获取单实例，退出");
                    Shutdown(1);
                    return;
                }
            }

            _bootstrapper.SingleInstance.CommandReceived += (_, command) =>
            {
                Dispatcher.Invoke(() =>
                {
                    if (command.Equals("settings", StringComparison.OrdinalIgnoreCase))
                    {
                        _controller?.ShowSettingsWindow();
                    }
                    else
                    {
                        // 第二次启动 exe 时始终呼出窗口，给用户明确的“已在运行”反馈。
                        _controller?.ShowQuickWindow();
                    }
                });
            };

            _controller = _bootstrapper.CreateAppController();
            _controller.Start();

            if (showOnStart)
            {
                _controller.ShowQuickWindow();
            }

            var existingKey = await _bootstrapper.ApiKeyStore.GetAsync();
            if (string.IsNullOrWhiteSpace(existingKey))
            {
                _controller.ShowOnboarding();
            }
            else if (!autostart && !showOnStart)
            {
                // 用户手动启动时直接显示翻译窗口，给出明确的“已启动”反馈；
                // 只有开机自启（--autostart）才保持静默，仅显示启动确认 Toast。
                _controller.ShowQuickWindow();
            }
        }
        catch (Exception ex)
        {
            try
            {
                var crashPath = Path.Combine(AppContext.BaseDirectory, "startup-error.log");
                File.WriteAllText(crashPath, DateTimeOffset.Now + Environment.NewLine + ex);
            }
            catch
            {
                // 崩溃日志写入失败时忽略
            }

            _bootstrapper?.Logger.Error("启动失败", ex);

            if (screenshotPath is null && selfTestPath is null && smokePath is null && glassPath is null && apiDemoPath is null && importKeyPath is null && settingsShotPath is null && onboardingShotPath is null && historyShotPath is null)
            {
                try
                {
                    System.Windows.MessageBox.Show($"MonoTranslator 启动失败：{ex.Message}", "MonoTranslator", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch
                {
                    // 无交互桌面时忽略
                }
            }

            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _controller?.Dispose();
        _bootstrapper?.Dispose();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _bootstrapper?.Logger.Error("未处理的 UI 异常", e.Exception);
        e.Handled = true;
    }

    private static string? GetArgument(string[] args, string name)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static async Task CaptureScreenshotAsync(Bootstrapper bootstrapper, string path)
    {
        var viewModel = new QuickTranslateViewModel(
            bootstrapper.Settings,
            bootstrapper.SettingsStore,
            bootstrapper.Clipboard,
            bootstrapper.Session,
            bootstrapper.Logger,
            _ => Task.CompletedTask,
            () => { });

        bootstrapper.Settings.Translation.TargetLanguage = "auto";
        viewModel.OnShown();
        viewModel.InputText = "你好，世界！这是 MonoTranslator 的一次快速翻译。";
        viewModel.ResultText = "Hello, world! This is a quick translation from MonoTranslator.";
        viewModel.StatusText = "已复制 ✓  Enter 关闭并粘贴";

        var window = new QuickTranslateWindow(viewModel);
        window.Show();
        await Task.Delay(500);
        window.CaptureToPng(Path.GetFullPath(path));
        window.Close();
        bootstrapper.Logger.Info($"窗口截图已保存：{path}");
    }

    private static async Task CaptureGlassAsync(Bootstrapper bootstrapper, string path)
    {
        var viewModel = new QuickTranslateViewModel(
            bootstrapper.Settings,
            bootstrapper.SettingsStore,
            bootstrapper.Clipboard,
            bootstrapper.Session,
            bootstrapper.Logger,
            _ => Task.CompletedTask,
            () => { });

        bootstrapper.Settings.Translation.TargetLanguage = "auto";
        viewModel.OnShown();

        var emptyMode = Environment.GetEnvironmentVariable("MONOTRANSLATOR_CAPTURE_EMPTY") == "1";
        if (!emptyMode)
        {
            viewModel.InputText = "你好，世界！这是 MonoTranslator 的一次快速翻译。";
            viewModel.ResultText = "Hello, world! This is a quick translation from MonoTranslator.";
            viewModel.StatusText = "已复制 ✓  Enter 关闭并粘贴";
        }

        var window = new QuickTranslateWindow(viewModel);

        var widthOverride = Environment.GetEnvironmentVariable("MONOTRANSLATOR_CAPTURE_WIDTH");
        if (!string.IsNullOrWhiteSpace(widthOverride) && double.TryParse(widthOverride, out var captureWidth))
        {
            window.Width = Math.Clamp(captureWidth, window.MinWidth, window.MaxWidth);
        }

        var sizeOverride = Environment.GetEnvironmentVariable("MONOTRANSLATOR_CAPTURE_SIZE");
        if (!string.IsNullOrWhiteSpace(sizeOverride))
        {
            var parts = sizeOverride.Split('x', StringSplitOptions.TrimEntries);
            if (parts.Length == 2 &&
                double.TryParse(parts[0], out var width) &&
                double.TryParse(parts[1], out var height))
            {
                window.SizeToContent = SizeToContent.Manual;
                window.Width = Math.Clamp(width, window.MinWidth, window.MaxWidth);
                window.Height = Math.Clamp(height, window.MinHeight, window.MaxHeight);
            }
        }

        window.Show();
        window.Activate();
        await Task.Delay(900);

        try
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            if (!Platform.NativeMethods.GetWindowRect(hwnd, out var rect))
            {
                throw new InvalidOperationException("GetWindowRect failed");
            }

            var width = Math.Max(1, rect.Right - rect.Left);
            var height = Math.Max(1, rect.Bottom - rect.Top);
            var fullPath = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

            using var bitmap = new System.Drawing.Bitmap(width, height);
            using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
            {
                graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, new System.Drawing.Size(width, height));
            }

            bitmap.Save(fullPath, System.Drawing.Imaging.ImageFormat.Png);
            bootstrapper.Logger.Info($"毛玻璃窗口截图已保存：{path}");
        }
        finally
        {
            window.Close();
        }
    }

    private static async Task CaptureSettingsShotAsync(Bootstrapper bootstrapper, string path)
    {
        var viewModel = new SettingsViewModel(
            bootstrapper.SettingsStore,
            bootstrapper.ApiKeyStore,
            bootstrapper.HistoryStore,
            bootstrapper.StartupRegistration,
            bootstrapper.Logger);

        var window = new SettingsWindow(viewModel, bootstrapper.Logger);
        window.Show();
        window.Activate();
        await Task.Delay(600);
        try
        {
            await CaptureWindowToPngAsync(window, path);
        }
        finally
        {
            window.Close();
        }
    }

    private static async Task CaptureHistoryShotAsync(Bootstrapper bootstrapper, string path)
    {
        try
        {
            await bootstrapper.HistoryStore.ClearAsync();
            var now = DateTimeOffset.Now;
            await bootstrapper.HistoryStore.AppendAsync(new Core.Models.HistoryEntry(
                Guid.NewGuid().ToString("N"), "你好，世界！", "Hello, world!", "auto", "en", "translate", "openai-compatible", now.AddMinutes(-6)), 50);
            await bootstrapper.HistoryStore.AppendAsync(new Core.Models.HistoryEntry(
                Guid.NewGuid().ToString("N"), "今天天气很好。", "The weather is nice today.", "auto", "en", "translate", "openai-compatible", now.AddMinutes(-3)), 50);
            await bootstrapper.HistoryStore.AppendAsync(new Core.Models.HistoryEntry(
                Guid.NewGuid().ToString("N"), "Please review this pull request.", "请审阅这个拉取请求。", "auto", "zh-CN", "translate", "openai-compatible", now.AddMinutes(-1)), 50);

            var viewModel = new QuickTranslateViewModel(
                bootstrapper.Settings,
                bootstrapper.SettingsStore,
                bootstrapper.Clipboard,
                bootstrapper.Session,
                bootstrapper.Logger,
                _ => Task.CompletedTask,
                () => { },
                bootstrapper.HistoryStore);

            var window = new QuickTranslateWindow(viewModel)
            {
                SizeToContent = SizeToContent.Manual,
                Width = 420,
                Height = 360
            };
            window.Show();
            window.Activate();
            await Task.Delay(500);
            viewModel.IsHistoryOpen = true;
            await Task.Delay(400);
            try
            {
                await CaptureWindowToPngAsync(window, path);
            }
            finally
            {
                window.Close();
            }
        }
        finally
        {
            await bootstrapper.HistoryStore.ClearAsync();
        }
    }

    private static async Task CaptureOnboardingShotAsync(Bootstrapper bootstrapper, string path)
    {
        var window = new FirstRunWindow(
            bootstrapper.SettingsStore,
            bootstrapper.ApiKeyStore,
            bootstrapper.Logger,
            () => { });

        window.Show();
        window.Activate();
        await Task.Delay(600);
        try
        {
            await CaptureWindowToPngAsync(window, path);
        }
        finally
        {
            window.Close();
        }
    }

    private static async Task<bool> ImportKeyAsync(Bootstrapper bootstrapper, string path)
    {
        try
        {
            var key = (await File.ReadAllTextAsync(path)).Trim();
            if (string.IsNullOrWhiteSpace(key)) return false;

            await bootstrapper.ApiKeyStore.SetAsync(key);
            var resolved = await bootstrapper.ApiKeyStore.GetAsync();
            bootstrapper.Logger.Info("API Key 已通过 DPAPI 加密写入 config.json");
            return !string.IsNullOrWhiteSpace(resolved);
        }
        catch (Exception ex)
        {
            bootstrapper.Logger.Error("导入 API Key 失败", ex);
            return false;
        }
    }

    private static async Task<bool> RunApiDemoAsync(Bootstrapper bootstrapper, string path)
    {
        var viewModel = new QuickTranslateViewModel(
            bootstrapper.Settings,
            bootstrapper.SettingsStore,
            bootstrapper.Clipboard,
            bootstrapper.Session,
            bootstrapper.Logger,
            _ => Task.CompletedTask,
            () => { });

        bootstrapper.Settings.Translation.TargetLanguage = "auto";
        viewModel.OnShown();
        viewModel.InputText = "你好，世界！这是 MonoTranslator 的一次快速翻译。";

        var window = new QuickTranslateWindow(viewModel) { Width = 420 };
        window.Show();
        window.Activate();
        await Task.Delay(200);

        await viewModel.TranslateAsync();
        await Task.Delay(400);

        try
        {
            await CaptureWindowToPngAsync(window, path);
        }
        finally
        {
            window.Close();
        }

        var reportPath = Path.ChangeExtension(path, ".txt");
        var resolvedKey = await bootstrapper.ApiKeyStore.GetAsync();
        await File.WriteAllLinesAsync(reportPath, new[]
        {
            $"status={viewModel.StatusText}",
            $"result={viewModel.ResultText}",
            $"model={Environment.GetEnvironmentVariable("MONOTRANSLATOR_MODEL") ?? bootstrapper.Settings.Translation.Model}",
            $"baseUrl={Environment.GetEnvironmentVariable("MONOTRANSLATOR_BASE_URL") ?? bootstrapper.Settings.Translation.BaseUrl}",
            $"keyResolved={!string.IsNullOrWhiteSpace(resolvedKey)}"
        });

        bootstrapper.Logger.Info($"API demo：{viewModel.StatusText}（结果 {viewModel.ResultText.Length} 字）");
        return !string.IsNullOrWhiteSpace(viewModel.ResultText);
    }

    private static async Task CaptureWindowToPngAsync(Window window, string path)
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        if (!Platform.NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            throw new InvalidOperationException("GetWindowRect failed");
        }

        var width = Math.Max(1, rect.Right - rect.Left);
        var height = Math.Max(1, rect.Bottom - rect.Top);
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        using var bitmap = new System.Drawing.Bitmap(width, height);
        using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, new System.Drawing.Size(width, height));
        }

        bitmap.Save(fullPath, System.Drawing.Imaging.ImageFormat.Png);
    }

    private async Task<bool> RunSmokeAsync(Bootstrapper bootstrapper, string path)
    {
        var lines = new List<string>();
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        if (!bootstrapper.SingleInstance.TryAcquirePrimary())
        {
            lines.Add("SECOND_INSTANCE");
            await bootstrapper.SingleInstance.TrySendCommandAsync("show");
            await File.WriteAllLinesAsync(fullPath, lines);
            return true;
        }

        lines.Add("PRIMARY_INSTANCE");

        try
        {
            _controller = bootstrapper.CreateAppController();
            _controller.Start();
            await Task.Delay(1500);
            var hotkeyRegistered = bootstrapper.Hotkey.IsRegistered;
            lines.Add("tray_started=True");
            lines.Add($"hotkey_registered={hotkeyRegistered}");
            lines.Add($"config_file={AppPaths.ConfigFilePath}");
            lines.Add($"config_exists={File.Exists(AppPaths.ConfigFilePath)}");
            lines.Add($"log_file={((FileLogger)bootstrapper.Logger).LogFilePath}");

            _controller.Dispose();
            _controller = null;
            await File.WriteAllLinesAsync(fullPath, lines);
            return hotkeyRegistered;
        }
        catch (Exception ex)
        {
            lines.Add("ERROR=" + ex.Message);
            await File.WriteAllLinesAsync(fullPath, lines);
            return false;
        }
    }

    private static async Task<bool> RunSelfTestAsync(Bootstrapper bootstrapper, string path)
    {
        var lines = new List<string>();
        var passed = true;

        void Check(string name, bool ok, string? detail = null)
        {
            passed &= ok;
            lines.Add($"{(ok ? "PASS" : "FAIL")}  {name}{(string.IsNullOrEmpty(detail) ? string.Empty : "  |  " + detail)}");
        }

        Check("AppPaths", Directory.Exists(AppPaths.ConfigDirectory), AppPaths.ConfigDirectory);
        Check("Settings loaded", bootstrapper.Settings.SchemaVersion == 2, $"schemaVersion={bootstrapper.Settings.SchemaVersion}");
        Check("ApiKeyStore accessible", bootstrapper.ApiKeyStore is not null);

        // SendInput 的 cbSize 必须等于 Win32 INPUT 的真实大小（x64=40 / x86=28），否则会以 ERROR_INVALID_PARAMETER 失败。
        var inputSize = System.Runtime.InteropServices.Marshal.SizeOf<Platform.NativeMethods.INPUT>();
        var expectedInputSize = IntPtr.Size == 8 ? 40 : 28;
        Check("SendInput INPUT size", inputSize == expectedInputSize, $"size={inputSize}, expected={expectedInputSize}");

        var clipboard = bootstrapper.Clipboard;
        var marker = $"MonoTranslator-selftest-{Guid.NewGuid():N}";
        var clipboardOk = await clipboard.TrySetTextAsync(marker);
        var clipboardText = await clipboard.TryGetTextAsync();
        Check("Clipboard roundtrip", clipboardOk && clipboardText == marker);

        var hotkey = bootstrapper.Hotkey;
        var gesture = SettingsDefaults.DefaultHotkeyGesture();
        var registration = hotkey.TryRegister(gesture);
        Check("Hotkey register", registration.Success, registration.ErrorMessage ?? gesture.ToString());
        hotkey.Unregister();

        try
        {
            var viewModel = new QuickTranslateViewModel(
                bootstrapper.Settings,
                bootstrapper.SettingsStore,
                bootstrapper.Clipboard,
                bootstrapper.Session,
                bootstrapper.Logger,
                _ => Task.CompletedTask,
                () => { });
            var window = new QuickTranslateWindow(viewModel);
            window.ShowAndActivate();
            await Task.Delay(250);
            var visible = window.IsVisible;

            var workArea = SystemParameters.WorkArea;
            var expectedLeft = workArea.Left + Math.Max(0, (workArea.Width - window.ActualWidth) / 2);
            var expectedTop = workArea.Top + Math.Max(0, (workArea.Height - window.ActualHeight) / 2);
            var centered = Math.Abs(window.Left - expectedLeft) < 2 && Math.Abs(window.Top - expectedTop) < 2;
            Check("Quick window create/show/hide", visible);
            Check("Quick window centered on screen", centered, $"left={window.Left:F1},top={window.Top:F1},size={window.ActualWidth:F0}x{window.ActualHeight:F0}");
            Check("Quick window topmost by default", window.Topmost, $"topmost={window.Topmost}");

            window.Hide();
            window.Close();
        }
        catch (Exception ex)
        {
            Check("Quick window create/show/hide", false, ex.Message);
        }

        try
        {
            bootstrapper.Settings.Ui.WindowLeft = 123;
            bootstrapper.Settings.Ui.WindowTop = 91;
            await bootstrapper.SettingsStore.SaveAsync(bootstrapper.Settings);

            var restoreViewModel = new QuickTranslateViewModel(
                bootstrapper.Settings,
                bootstrapper.SettingsStore,
                bootstrapper.Clipboard,
                bootstrapper.Session,
                bootstrapper.Logger,
                _ => Task.CompletedTask,
                () => { },
                bootstrapper.HistoryStore);

            var restoreWindow = new QuickTranslateWindow(restoreViewModel);
            restoreWindow.ShowAndActivate();
            await Task.Delay(180);
            Check("Quick window restores saved position",
                Math.Abs(restoreWindow.Left - 123) < 2 && Math.Abs(restoreWindow.Top - 91) < 2,
                $"left={restoreWindow.Left:F1},top={restoreWindow.Top:F1}");
            restoreWindow.Close();
            restoreViewModel.Dispose();
            bootstrapper.Settings.Ui.WindowLeft = null;
            bootstrapper.Settings.Ui.WindowTop = null;
            await bootstrapper.SettingsStore.SaveAsync(bootstrapper.Settings);
        }
        catch (Exception ex)
        {
            Check("Quick window restores saved position", false, ex.Message);
        }

        try
        {
            var toast = new StartupToastWindow();
            toast.Show();
            await Task.Delay(80);
            Check("Startup toast create/show", toast.IsVisible);
            toast.Close();
        }
        catch (Exception ex)
        {
            Check("Startup toast create/show", false, ex.Message);
        }

        try
        {
            await bootstrapper.HistoryStore.ClearAsync();
            var historyViewModel = new QuickTranslateViewModel(
                bootstrapper.Settings,
                bootstrapper.SettingsStore,
                bootstrapper.Clipboard,
                bootstrapper.Session,
                bootstrapper.Logger,
                _ => Task.CompletedTask,
                () => { },
                bootstrapper.HistoryStore);

            await Task.Run(async () => await bootstrapper.HistoryStore.AppendAsync(
                new Core.Models.HistoryEntry(
                    Guid.NewGuid().ToString("N"), "你好", "Hello", "auto", "en", "translate", "openai-compatible", DateTimeOffset.Now),
                10));

            await Task.Delay(400);
            Check("History refresh from background write", historyViewModel.HistoryEntries.Count == 1,
                $"count={historyViewModel.HistoryEntries.Count}");
            historyViewModel.Dispose();
            await bootstrapper.HistoryStore.ClearAsync();
        }
        catch (Exception ex)
        {
            Check("History refresh from background write", false, ex.Message);
        }

        lines.Add($"configDir={AppPaths.ConfigDirectory}");
        lines.Add($"logFile={((FileLogger)bootstrapper.Logger).LogFilePath}");

        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await File.WriteAllLinesAsync(fullPath, lines);

        return passed;
    }
}
