using System.Runtime.InteropServices;
using MonoTranslator.Core.Abstractions;

namespace MonoTranslator.App.Platform;

/// <summary>WPF 剪贴板封装：STA 线程调用，失败重试。</summary>
public sealed class ClipboardService : IClipboardService
{
    private const int MaxAttempts = 5;
    private const int RetryDelayMilliseconds = 50;

    public async Task<bool> TrySetTextAsync(string text, CancellationToken cancellationToken = default)
    {
        if (text is null) return false;

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                System.Windows.Clipboard.SetDataObject(text, copy: true);
                return true;
            }
            catch (COMException)
            {
            }
            catch (ExternalException)
            {
            }

            await Task.Delay(RetryDelayMilliseconds, cancellationToken).ConfigureAwait(true);
        }

        return false;
    }

    public async Task<string?> TryGetTextAsync(CancellationToken cancellationToken = default)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return System.Windows.Clipboard.ContainsText() ? System.Windows.Clipboard.GetText() : null;
            }
            catch (COMException)
            {
            }
            catch (ExternalException)
            {
            }

            await Task.Delay(RetryDelayMilliseconds, cancellationToken).ConfigureAwait(true);
        }

        return null;
    }
}
