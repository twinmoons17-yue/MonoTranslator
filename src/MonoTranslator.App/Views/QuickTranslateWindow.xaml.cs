using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MonoTranslator.App.Platform;
using MonoTranslator.App.ViewModels;
using MonoTranslator.Core.Models;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Key = System.Windows.Input.Key;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Keyboard = System.Windows.Input.Keyboard;
using ModifierKeys = System.Windows.Input.ModifierKeys;

namespace MonoTranslator.App.Views;

public partial class QuickTranslateWindow : Window
{
    private readonly QuickTranslateViewModel _viewModel;
    private bool _resizing;
    private Point _resizeStartPoint;
    private Size _resizeStartSize;

    public QuickTranslateWindow(QuickTranslateViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        Topmost = viewModel.AlwaysOnTop;
        UpdatePinButton();
        viewModel.ResultFocusRequested += OnResultFocusRequested;
    }

    public void ShowAndActivate(bool focusContent = false)
    {
        Show();
        UpdateLayout();
        if (!TryRestorePosition())
        {
            WindowPlacement.CenterOnPrimaryScreen(this);
        }

        // 呼出时先临时提层，确保从其他应用切过来一定可见；
        // 随后按用户的“置顶”设置恢复（默认 true，不会被其他窗口覆盖）。
        Topmost = true;
        WindowPlacement.BringToForeground(this);
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            Topmost = _viewModel.AlwaysOnTop;
            WindowPlacement.BringToForeground(this);
            if (focusContent || _viewModel.HasCapturedSelection)
            {
                ContentBox.Focus();
                ContentBox.CaretIndex = ContentBox.Text.Length;
            }
            else
            {
                LanguageBox.Focus();
                LanguageBox.SelectAll();
            }
        }));
    }

    /// <summary>选中文本捕获结果晚于窗口显示时，把焦点移到 Content 末尾。</summary>
    public void FocusContentBox()
    {
        ContentBox.Focus();
        ContentBox.CaretIndex = ContentBox.Text.Length;
    }

    /// <summary>首次启动居中；之后恢复上次关闭/隐藏时的位置（位置无效时自动居中）。</summary>
    private bool TryRestorePosition()
    {
        if (_viewModel.SavedWindowLeft is not double left || _viewModel.SavedWindowTop is not double top) return false;
        if (double.IsNaN(left) || double.IsNaN(top) || double.IsInfinity(left) || double.IsInfinity(top)) return false;

        var width = ActualWidth > 0 ? ActualWidth : Math.Max(MinWidth, 244);
        var height = ActualHeight > 0 ? ActualHeight : Math.Max(MinHeight, 209);
        var virtualLeft = SystemParameters.VirtualScreenLeft;
        var virtualTop = SystemParameters.VirtualScreenTop;
        var virtualRight = virtualLeft + SystemParameters.VirtualScreenWidth;
        var virtualBottom = virtualTop + SystemParameters.VirtualScreenHeight;

        // 至少保留 32 DIP 在可见区域，避免显示器拔掉后窗口跑到屏幕外。
        var visible = left + width > virtualLeft + 32 &&
                      left < virtualRight - 32 &&
                      top + height > virtualTop + 32 &&
                      top < virtualBottom - 32;
        if (!visible) return false;

        Left = left;
        Top = top;
        return true;
    }

    public void CaptureToPng(string path)
    {
        UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(this);
        var width = Math.Max(1, (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX));
        var height = Math.Max(1, (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY));

        var contentBitmap = new RenderTargetBitmap(width, height, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        contentBitmap.Render(this);

        // 截图时合成不透明深色底（真实运行是毛玻璃，RenderTargetBitmap 不包含 DWM 背景）
        var composed = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1F, 0x22));
            context.DrawRectangle(background, null, new Rect(0, 0, width, height));
            context.DrawImage(contentBitmap, new Rect(0, 0, width, height));
        }

        composed.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(composed));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private void OnResultFocusRequested(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            ResultBox.Focus();
            ResultBox.SelectAll();
        }));
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        WindowPlacement.ApplyWindowChrome(this);
        WindowEffects.TryEnableAcrylic(this);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Tab) return;

        var modifiers = Keyboard.Modifiers;
        if ((modifiers & ~ModifierKeys.Shift) != 0) return;
        if (!LanguageBox.IsKeyboardFocusWithin && !ContentBox.IsKeyboardFocusWithin && !ResultBox.IsKeyboardFocusWithin)
        {
            return;
        }

        e.Handled = true;
        CycleEditableFocus((modifiers & ModifierKeys.Shift) != 0);
    }

    /// <summary>Tab / Shift+Tab 在「语言 → Content → T_Content」三个区域循环。</summary>
    private void CycleEditableFocus(bool backwards)
    {
        if (LanguageBox.IsKeyboardFocusWithin)
        {
            if (backwards)
            {
                FocusResultBox();
            }
            else if (_viewModel.CommitLanguage())
            {
                ContentBox.Focus();
            }
            return;
        }

        if (ContentBox.IsKeyboardFocusWithin)
        {
            if (backwards) FocusLanguageBox();
            else FocusResultBox();
            return;
        }

        if (ResultBox.IsKeyboardFocusWithin)
        {
            if (backwards) ContentBox.Focus();
            else FocusLanguageBox();
        }
    }

    private void FocusLanguageBox()
    {
        LanguageBox.Focus();
        LanguageBox.SelectAll();
    }

    private void FocusResultBox()
    {
        ResultBox.Focus();
        if (!string.IsNullOrEmpty(ResultBox.Text)) ResultBox.SelectAll();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        _ = _viewModel.RequestCloseAsync(false);
        e.Handled = true;
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // 拖动中释放鼠标等极端情况
        }
    }

    private void LanguageBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        => LanguageBox.SelectAll();

    private void LanguageBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        // 输入语言名称（如“俄语”）后直接点击内容区，也提交目标语言。
        _viewModel.CommitLanguage();
    }

    private void LanguageBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!LanguageBox.IsKeyboardFocusWithin)
        {
            LanguageBox.Focus();
            e.Handled = true;
        }

        LanguageBox.SelectAll();
    }

    private void LanguageBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                e.Handled = true;
                if (_viewModel.CommitLanguage())
                {
                    ContentBox.Focus();
                }
                break;
            case Key.Escape:
                e.Handled = true;
                _ = _viewModel.RequestCloseAsync(false);
                break;
        }
    }

    private void ContentBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        => _viewModel.SetContentFocused(true);

    private void ContentBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        => _viewModel.SetContentFocused(false);

    private void ResultBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        => _viewModel.SetResultFocused(true);

    private void ResultBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        => _viewModel.SetResultFocused(false);

    private void ContentBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            _ = _viewModel.RequestCloseAsync(false);
            return;
        }

        if (e.Key != Key.Enter) return;

        var modifiers = Keyboard.Modifiers;
        if ((modifiers & (ModifierKeys.Shift | ModifierKeys.Control)) != 0)
        {
            return; // Shift+Enter / Ctrl+Enter 在 Content 内换行
        }

        e.Handled = true;
        _ = _viewModel.TranslateAsync();
    }

    private void ResultBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        ResultBox.Focus();
        ResultBox.SelectAll();
        e.Handled = true;
    }

    private void ResultBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                e.Handled = true;
                _ = _viewModel.RequestCloseAsync(true);
                break;
            case Key.Escape:
                e.Handled = true;
                _ = _viewModel.RequestCloseAsync(false);
                break;
        }
    }

    private void HistoryEntry_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: HistoryEntry entry })
        {
            _viewModel.UseHistoryEntry(entry);
            ContentBox.Focus();
        }
    }

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AlwaysOnTop = !_viewModel.AlwaysOnTop;
        Topmost = _viewModel.AlwaysOnTop;
        UpdatePinButton();
    }

    private void UpdatePinButton()
    {
        if (PinButton is null) return;
        PinButton.Opacity = _viewModel.AlwaysOnTop ? 1 : 0.45;
        PinButton.ToolTip = _viewModel.AlwaysOnTop
            ? "窗口置顶：开（点击取消）"
            : "窗口置顶：关（点击开启）";
    }

    private void ToneButton_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _viewModel.ToggleTonePopup();
        e.Handled = true;
    }

    private void ToneOption_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string code })
        {
            _ = _viewModel.SelectToneAsync(code);
        }
    }

    private void ResizeGrip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _resizing = true;
        _resizeStartPoint = e.GetPosition(this);
        _resizeStartSize = new Size(ActualWidth, ActualHeight);
        ((UIElement)sender).CaptureMouse();
        e.Handled = true;
    }

    private void ResizeGrip_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_resizing || e.LeftButton != MouseButtonState.Pressed) return;

        var current = e.GetPosition(this);
        Width = Math.Clamp(_resizeStartSize.Width + (current.X - _resizeStartPoint.X), MinWidth, MaxWidth);
    }

    private void ResizeGrip_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_resizing) return;
        _resizing = false;
        ((UIElement)sender).ReleaseMouseCapture();
        e.Handled = true;
    }

    private void TrafficClose_Click(object sender, RoutedEventArgs e) => _ = _viewModel.RequestCloseAsync(false);

    private void TrafficCopy_Click(object sender, RoutedEventArgs e) => _ = _viewModel.CopyResultAsync();

    private void TrafficPaste_Click(object sender, RoutedEventArgs e) => _ = _viewModel.RequestCloseAsync(true);
}
