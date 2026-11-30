using System.Drawing.Drawing2D;

namespace PingMonitor;

/// <summary>
/// Färger och typsnitt enligt Windows 11 Fluent Design (ljust tema).
/// Med högkontrast i Windows används systemets egna färger i stället.
/// Färgerna är namngivna efter syfte, inte nyans.
/// </summary>
internal static class Theme
{
    public static readonly bool HighContrast = SystemInformation.HighContrast;

    // Ytor
    public static readonly Color PageBackground = Pick(0xF3F3F3, SystemColors.Window);       // SolidBackgroundFillColorBase
    public static readonly Color CardBackground = Pick(0xFBFBFB, SystemColors.Window);       // CardBackgroundFillColorDefault
    public static readonly Color CardStroke = Pick(0xE5E5E5, SystemColors.WindowText);       // CardStrokeColorDefault
    public static readonly Color InputBackground = Pick(0xFFFFFF, SystemColors.Window);
    public static readonly Color InputStroke = Pick(0xE5E5E5, SystemColors.WindowText);

    // Text
    public static readonly Color TextPrimary = Pick(0x1B1B1B, SystemColors.WindowText);      // TextFillColorPrimary
    public static readonly Color TextSecondary = Pick(0x616161, SystemColors.WindowText);    // TextFillColorSecondary
    public static readonly Color TextTertiary = Pick(0x8A8A8A, SystemColors.GrayText);       // TextFillColorTertiary
    public static readonly Color TextDisabled = Pick(0xA0A0A0, SystemColors.GrayText);       // TextFillColorDisabled

    // Accent (Windows 11 standardblå)
    public static readonly Color AccentFill = Pick(0x005FB8, SystemColors.Highlight);        // AccentFillColorDefault
    public static readonly Color AccentFillHover = Pick(0x196EBF, SystemColors.Highlight);   // AccentFillColorSecondary
    public static readonly Color AccentFillPressed = Pick(0x3381C8, SystemColors.Highlight); // AccentFillColorTertiary
    public static readonly Color TextOnAccent = Pick(0xFFFFFF, SystemColors.HighlightText);  // TextOnAccentFillColorPrimary

    // Vanliga knappar
    public static readonly Color ControlFill = Pick(0xFEFEFE, SystemColors.ButtonFace);      // ControlFillColorDefault
    public static readonly Color ControlFillHover = Pick(0xF6F6F6, SystemColors.Highlight);  // ControlFillColorSecondary
    public static readonly Color ControlFillPressed = Pick(0xF3F3F3, SystemColors.Highlight);// ControlFillColorTertiary
    public static readonly Color ControlStroke = Pick(0xE5E5E5, SystemColors.ControlText);    // ControlStrokeColorDefault
    public static readonly Color ControlStrokeBottom = Pick(0xCCCCCC, SystemColors.ControlText);
    public static readonly Color ControlStrongStroke = Pick(0x8A8A8A, SystemColors.WindowText); // ControlStrongStrokeColorDefault
    public static readonly Color ControlStrongFill = Pick(0x5C5C5C, SystemColors.WindowText);   // ControlStrongFillColorDefault
    public static readonly Color SubtleFillHover = Pick(0xEAEAEA, SystemColors.Highlight);      // SubtleFillColorSecondary
    public static readonly Color FocusStroke = Pick(0x1B1B1B, SystemColors.Highlight);          // FocusStrokeColorOuter

    // Status
    public static readonly Color SuccessFill = Pick(0x0F7B0F, SystemColors.Highlight);       // SystemFillColorSuccess
    public static readonly Color CriticalFill = Pick(0xC42B1C, SystemColors.WindowText);     // SystemFillColorCritical
    public static readonly Color NeutralFill = Pick(0xEBEBEB, SystemColors.ButtonFace);
    public static readonly Color TextOnSuccess = Pick(0xFFFFFF, SystemColors.HighlightText);
    public static readonly Color TextOnCritical = Pick(0xFFFFFF, SystemColors.Window);
    public static readonly Color TextOnNeutral = Pick(0x616161, SystemColors.ControlText);
    public static readonly Color CriticalText = Pick(0xC42B1C, SystemColors.WindowText);
    public static readonly Color CautionText = Pick(0x9D5D00, SystemColors.WindowText);

    // Typsnitt (Fluent typskala: Caption 12, Body 14, Subtitle 20 px)
    public static readonly Font Caption = MakeFont(9f, semibold: false);
    public static readonly Font Body = MakeFont(10.5f, semibold: false);
    public static readonly Font BodyStrong = MakeFont(10.5f, semibold: true);
    public static readonly Font Subtitle = MakeFont(15f, semibold: true);

    /// <summary>Segoe Fluent Icons (Windows 11), annars Segoe MDL2 Assets (Windows 10).</summary>
    public static readonly string IconFontFamily =
        FontExists("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";

    // Ikoner (kodpunkter i Segoe Fluent Icons / MDL2)
    public const string GlyphCheck = "";
    public const string GlyphError = "";
    public const string GlyphStop = "";
    public const string GlyphPlay = "";
    public const string GlyphFolder = "";
    public const string GlyphWarning = "";
    public const string GlyphLock = "\uE72E";
    public const string GlyphChart = "\uE9D2";

    public static Font IconFont(float size) => new(IconFontFamily, size, FontStyle.Regular);

    /// <summary>Skärmens DPI (appen följer huvudskärmens skalning).</summary>
    public static readonly float Dpi = ReadDpi();

    /// <summary>
    /// Skalar marginaler, utfyllnad och minsta storlek för en kontroll och alla dess barn
    /// från 100 % till skärmens förstoring. Anropas en gång när fönstret är uppbyggt.
    /// (WinForms automatiska skalning körs bara inom SuspendLayout/ResumeLayout, som den
    /// här koden inte använder.)
    /// </summary>
    public static void ApplyScaling(Control root)
    {
        float f = Dpi / 96f;
        if (Math.Abs(f - 1f) < 0.01f) return;
        root.SuspendLayout();
        Scale(root, f);
        root.ResumeLayout(true);
    }

    private static void Scale(Control c, float f)
    {
        c.Margin = Scale(c.Margin, f);
        c.Padding = Scale(c.Padding, f);
        if (c.MinimumSize != Size.Empty)
            c.MinimumSize = new Size((int)Math.Round(c.MinimumSize.Width * f), (int)Math.Round(c.MinimumSize.Height * f));
        foreach (Control child in c.Controls) Scale(child, f);
    }

    private static Padding Scale(Padding p, float f) => new(
        (int)Math.Round(p.Left * f), (int)Math.Round(p.Top * f),
        (int)Math.Round(p.Right * f), (int)Math.Round(p.Bottom * f));

    /// <summary>Pixlar vid 100 % skalning → pixlar på den här skärmen.</summary>
    public static int Px(Control c, float px) => (int)Math.Round(px * Dpi / 96f);

    private static float ReadDpi()
    {
        try
        {
            using var g = Graphics.FromHwnd(IntPtr.Zero);
            return g.DpiX > 0 ? g.DpiX : 96f;
        }
        catch { return 96f; }
    }

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Fyller en rundad rektangel med valfri kant, med kantutjämning.</summary>
    public static void FillRounded(Graphics g, Rectangle bounds, float radius, Color fill, Color? stroke = null)
    {
        var old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(bounds.X + 0.5f, bounds.Y + 0.5f, bounds.Width - 1f, bounds.Height - 1f);
        using (var path = RoundedRect(r, radius))
        {
            using (var b = new SolidBrush(fill)) g.FillPath(b, path);
            if (stroke is { } s)
                using (var p = new Pen(s, 1f)) g.DrawPath(p, path);
        }
        g.SmoothingMode = old;
    }

    /// <summary>Fluent-fokusram: 2 px ram runt kontrollen (visas bara vid tangentbordsnavigering).</summary>
    public static void DrawFocus(Graphics g, Rectangle bounds, float radius)
    {
        var old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(bounds.X + 1f, bounds.Y + 1f, bounds.Width - 2f, bounds.Height - 2f);
        using (var path = RoundedRect(r, radius))
        using (var p = new Pen(FocusStroke, 2f))
            g.DrawPath(p, path);
        g.SmoothingMode = old;
    }

    private static Color Pick(int rgb, Color highContrast) =>
        HighContrast ? highContrast : Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    private static Font MakeFont(float size, bool semibold)
    {
        // "Segoe UI Semibold" är en egen familj i GDI; finns den inte används fet stil
        if (semibold)
            return FontExists("Segoe UI Semibold")
                ? new Font("Segoe UI Semibold", size, FontStyle.Regular)
                : new Font("Segoe UI", size, FontStyle.Bold);
        return new Font("Segoe UI", size, FontStyle.Regular);
    }

    private static bool FontExists(string name)
    {
        try
        {
            using var f = new FontFamily(name);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
