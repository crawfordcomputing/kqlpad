using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace KqlPad.Infrastructure;

/// <summary>Title bar tinted to the current theme via DWM (Windows 11; harmlessly ignored on older builds).</summary>
public static class ConsoleChrome
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void Attach(Window window) => window.SourceInitialized += (_, _) => Apply(window);

    public static void Apply(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;
        Set(hwnd, 20, 1);            // DWMWA_USE_IMMERSIVE_DARK_MODE
        var t = Themes.Current;
        Set(hwnd, 34, ColorRef(t.Primary));    // DWMWA_BORDER_COLOR
        Set(hwnd, 35, ColorRef(t.Caption));    // DWMWA_CAPTION_COLOR
        Set(hwnd, 36, ColorRef(t.Secondary));  // DWMWA_TEXT_COLOR
    }

    /// <summary>COLORREF is 0x00BBGGRR.</summary>
    private static int ColorRef(System.Windows.Media.Color c) => c.R | (c.G << 8) | (c.B << 16);

    private static void Set(IntPtr hwnd, int attribute, int value)
    {
        try { DwmSetWindowAttribute(hwnd, attribute, ref value, sizeof(int)); }
        catch { /* not available */ }
    }
}
