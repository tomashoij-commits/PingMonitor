namespace PingMonitor;

/// <summary>
/// Färgad statusruta som ritar sin text så stor som får plats.
/// Ritar allt själv, så textstorleken påverkar aldrig fönstrets layout.
/// </summary>
public sealed class StatusBox : Control
{
    private const float MaxFontSize = 32f;
    private const float MinFontSize = 9f;
    private readonly Dictionary<float, Font> _fonts = new();
    private Font? _fitted; // senast beräknade storlek; räknas om när text eller storlek ändras

    public StatusBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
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
        using (var bg = new SolidBrush(BackColor))
            e.Graphics.FillRectangle(bg, ClientRectangle);

        var font = _fitted ??= FittingFont(e.Graphics);
        TextRenderer.DrawText(e.Graphics, Text, font, ClientRectangle, ForeColor, BackColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }

    private Font FittingFont(Graphics g)
    {
        int maxW = Math.Max(1, ClientSize.Width - 16);
        int maxH = Math.Max(1, ClientSize.Height - 8);
        Font font = GetFont(MinFontSize);
        for (float size = MaxFontSize; size >= MinFontSize; size -= 2f)
        {
            font = GetFont(size);
            var needed = TextRenderer.MeasureText(g, Text, font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            if (needed.Width <= maxW && needed.Height <= maxH) break;
        }
        return font;
    }

    private Font GetFont(float size)
    {
        if (!_fonts.TryGetValue(size, out var font))
            _fonts[size] = font = new Font("Segoe UI", size, FontStyle.Bold);
        return font;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            foreach (var f in _fonts.Values) f.Dispose();
        base.Dispose(disposing);
    }
}
