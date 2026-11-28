namespace PingMonitor;

/// <summary>
/// Färgad statusruta med rundade hörn, ikon och text så stor som får plats.
/// Ritar allt själv, så textstorleken påverkar aldrig fönstrets layout.
/// </summary>
public sealed class StatusBox : Control
{
    private float _maxFontSize = 32f;
    private const float MinFontSize = 9f;
    private readonly Dictionary<float, Font> _fonts = new();
    private readonly Dictionary<float, Font> _iconFonts = new();
    private string _glyph = "";
    private (Font Text, Font Icon)? _fitted; // räknas om när text, ikon eller storlek ändras

    public StatusBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        AccessibleRole = AccessibleRole.StaticText;
    }

    /// <summary>Största textstorlek (punkter). Neutral status visas mindre än OK / NO REPLY.</summary>
    public float MaxFontSize
    {
        get => _maxFontSize;
        set { _maxFontSize = value; _fitted = null; Invalidate(); }
    }

    /// <summary>Ikon (tecken ur Segoe Fluent Icons) före texten, eller tom.</summary>
    public string Glyph
    {
        get => _glyph;
        set { _glyph = value ?? ""; _fitted = null; Invalidate(); }
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        AccessibleName = "Status: " + Text;
        _fitted = null;
        Invalidate();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        _fitted = null;
        base.OnSizeChanged(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.CardBackground);
        Theme.FillRounded(g, ClientRectangle, Theme.Px(this, 8), BackColor,
            Theme.HighContrast ? ForeColor : null);

        var (font, iconFont) = _fitted ??= Fit(g);
        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                                      TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
        var textSize = TextRenderer.MeasureText(g, Text, font, Size.Empty, flags);
        int glyphW = _glyph.Length > 0 ? TextRenderer.MeasureText(g, _glyph, iconFont, Size.Empty, flags).Width : 0;
        int gap = glyphW > 0 ? (int)(font.Size * 0.5f * Theme.Dpi / 72f) : 0;
        int x = (Width - (glyphW + gap + textSize.Width)) / 2;

        if (glyphW > 0)
            TextRenderer.DrawText(g, _glyph, iconFont, new Rectangle(x, 0, glyphW, Height), ForeColor, flags);
        TextRenderer.DrawText(g, Text, font, new Rectangle(x + glyphW + gap, 0, textSize.Width + 2, Height), ForeColor, flags);
    }

    /// <summary>Största textstorlek där ikon + text får plats.</summary>
    private (Font, Font) Fit(Graphics g)
    {
        int maxW = Math.Max(1, ClientSize.Width - Theme.Px(this, 24));
        int maxH = Math.Max(1, ClientSize.Height - Theme.Px(this, 12));
        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        (Font, Font) result = (GetFont(_fonts, MinFontSize, true), GetFont(_iconFonts, MinFontSize * 0.75f, false));
        for (float size = _maxFontSize; size >= MinFontSize; size -= 2f)
        {
            var font = GetFont(_fonts, size, true);
            var icon = GetFont(_iconFonts, size * 0.75f, false);
            var t = TextRenderer.MeasureText(g, Text, font, Size.Empty, flags);
            int w = t.Width;
            if (_glyph.Length > 0)
                w += TextRenderer.MeasureText(g, _glyph, icon, Size.Empty, flags).Width + (int)(size * 0.5f * Theme.Dpi / 72f);
            result = (font, icon);
            if (w <= maxW && t.Height <= maxH) break;
        }
        return result;
    }

    private static Font GetFont(Dictionary<float, Font> cache, float size, bool text)
    {
        if (!cache.TryGetValue(size, out var font))
            cache[size] = font = text
                ? new Font(Theme.BodyStrong.FontFamily, size, Theme.BodyStrong.Style)
                : Theme.IconFont(size);
        return font;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var f in _fonts.Values) f.Dispose();
            foreach (var f in _iconFonts.Values) f.Dispose();
        }
        base.Dispose(disposing);
    }
}
