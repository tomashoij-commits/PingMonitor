namespace PingMonitor;

/// <summary>
/// Lista med de senaste svaren: tid till vänster, svar högerjusterat.
/// Fast höjd för fem rader och aldrig radbrytning – för lång text kortas med "…".
/// </summary>
public sealed class HistoryBox : Control
{
    public const int Lines = 5;
    private const int PadX = 6, PadY = 3;
    private IReadOnlyList<(string Time, string Value)> _items = Array.Empty<(string, string)>();

    public HistoryBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.FromArgb(248, 248, 248);
        Font = new Font("Consolas", 11f);
    }

    public void SetItems(IReadOnlyList<(string Time, string Value)> items)
    {
        _items = items;
        Invalidate();
    }

    private int _lineHeight = -1; // mäts en gång, och igen om teckensnittet ändras
    private int LineHeight => _lineHeight >= 0 ? _lineHeight : _lineHeight = TextRenderer.MeasureText("Ag", Font).Height;

    /// <summary>Höjd för fem rader + marginal + ram.</summary>
    public int NeededHeight => Lines * LineHeight + 2 * PadY + 2;

    public override Size GetPreferredSize(Size proposedSize) =>
        new(Math.Max(proposedSize.Width, 50), NeededHeight);

    protected override void OnFontChanged(EventArgs e)
    {
        _lineHeight = -1;
        base.OnFontChanged(e);
        Height = NeededHeight;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var bg = new SolidBrush(BackColor)) g.FillRectangle(bg, ClientRectangle);
        ControlPaint.DrawBorder(g, ClientRectangle, Color.Gray, ButtonBorderStyle.Solid);

        int lh = LineHeight;
        int width = ClientSize.Width - 2 * PadX;
        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                                      TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        for (int i = 0; i < _items.Count && i < Lines; i++)
        {
            var (time, value) = _items[i];
            var row = new Rectangle(PadX, PadY + 1 + i * lh, width, lh);
            int timeW = TextRenderer.MeasureText(g, time + " ", Font, Size.Empty, flags).Width;
            TextRenderer.DrawText(g, time, Font, row, ForeColor, flags);
            var valueRect = new Rectangle(row.X + timeW, row.Y, Math.Max(0, row.Width - timeW), lh);
            TextRenderer.DrawText(g, value, Font, valueRect, ForeColor,
                flags | TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
        }
    }
}
