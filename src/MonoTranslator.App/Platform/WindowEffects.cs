using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MonoTranslator.App.Platform;

/// <summary>Win10/11 亚克力（毛玻璃）窗口背景；失败时保留半透明深色背景。</summary>
public static class WindowEffects
{
    private const int WcaAccentPolicy = 19;
    private const int AccentEnableAcrylicBlurBehind = 4;
    private const int AccentFlagDrawBorder = 2;

    private enum WindowCompositionAttribute
    {
        WcaAccentPolicy = 19
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public int AccentState;
        public int AccentFlags;
        public uint GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public WindowCompositionAttribute Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    public static void TryEnableAcrylic(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            // AABBGGRR：深色玻璃底色（#1E1F22，约 82% 不透明）
            var policy = new AccentPolicy
            {
                AccentState = AccentEnableAcrylicBlurBehind,
                AccentFlags = AccentFlagDrawBorder,
                GradientColor = 0xA01E1F22
            };

            var size = Marshal.SizeOf<AccentPolicy>();
            var pointer = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(policy, pointer, false);
                var data = new WindowCompositionAttributeData
                {
                    Attribute = WindowCompositionAttribute.WcaAccentPolicy,
                    Data = pointer,
                    SizeOfData = size
                };
                _ = SetWindowCompositionAttribute(hwnd, ref data);
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }
        }
        catch
        {
            // 非 Win10/11 或调用失败：忽略，使用 XAML 的半透明底色
        }
    }

    /// <summary>Win11 原生系统亚克力 Backdrop（22H2+），作为次选方案。</summary>
    public static void TryEnableSystemBackdrop(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            const int DwmwaSystemBackdropType = 38;
            const int DwmsbtTransientWindow = 3;
            var value = DwmsbtTransientWindow;
            _ = NativeMethods.DwmSetWindowAttribute(hwnd, DwmwaSystemBackdropType, ref value, sizeof(int));
        }
        catch
        {
            // ignore
        }
    }
}
