namespace MonoTranslator.Core.Abstractions;

public readonly record struct FocusTarget(
    nint Handle,
    nint RootOwnerHandle,
    int ProcessId,
    string ProcessName,
    string WindowTitle,
    DateTimeOffset CapturedAt);

public interface IForegroundWindowService
{
    FocusTarget? Capture();
    bool TryActivate(FocusTarget target);
    bool IsStillValid(FocusTarget target);
}

public interface IClipboardService
{
    Task<bool> TrySetTextAsync(string text, CancellationToken cancellationToken = default);
    Task<string?> TryGetTextAsync(CancellationToken cancellationToken = default);
}

public sealed record AutoPasteResult(bool Success, string? ErrorCode = null, string? ErrorMessage = null);

public interface IAutoPasteService
{
    Task<AutoPasteResult> PasteAsync(FocusTarget target, CancellationToken cancellationToken = default);
}

public interface IStartupRegistrationService
{
    bool IsEnabled { get; }
    bool TrySetEnabled(bool enabled, out string? errorMessage);
}

public sealed record HotkeyRegistrationResult(bool Success, string? ErrorCode = null, string? ErrorMessage = null);

public interface IGlobalHotkeyService : IDisposable
{
    event EventHandler? Pressed;
    bool IsRegistered { get; }
    HotkeyRegistrationResult TryRegister(HotkeyGesture gesture);
    void Unregister();
}

public interface IAppLogger
{
    void Debug(string message, Exception? exception = null);
    void Info(string message);
    void Warn(string message, Exception? exception = null);
    void Error(string message, Exception? exception = null);
}

public interface IAppShell
{
    void ShowQuickWindow();
    void HideQuickWindow();
    void ShowSettingsWindow();
    void ShowBalloon(string title, string message);
    void Shutdown();
}
