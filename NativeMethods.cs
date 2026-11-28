using System.Runtime.InteropServices;

namespace PingMonitor;

/// <summary>Små anrop till Windows som WinForms saknar. Alla är ofarliga om de inte stöds.</summary>
internal static class NativeMethods
{
    private const int CB_SETCUEBANNER = 0x1703;
    private const int DWMWA_CAPTION_COLOR = 35;          // Windows 11
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33; // Windows 11
    private const int DWMWCP_ROUND = 2;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>Grå platshållartext i ett tomt kombinationsfält.</summary>
    public static void SetCueBanner(ComboBox box, string text)
    {
        try { SendMessage(box.Handle, CB_SETCUEBANNER, IntPtr.Zero, text); } catch { }
    }

    /// <summary>Titelrad i samma färg som fönstret och rundade hörn (Windows 11; ignoreras annars).</summary>
    public static void StyleWindow(Form form, Color caption)
    {
        try
        {
            int colorRef = caption.R | (caption.G << 8) | (caption.B << 16); // COLORREF = 0x00BBGGRR
            DwmSetWindowAttribute(form.Handle, DWMWA_CAPTION_COLOR, ref colorRef, sizeof(int));
            int corner = DWMWCP_ROUND;
            DwmSetWindowAttribute(form.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
        }
        catch { /* äldre Windows */ }
    }
}
