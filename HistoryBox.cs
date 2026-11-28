namespace PingMonitor;

/// <summary>Ett svar i listan över senaste svar.</summary>
public readonly struct HistoryItem
{
    public HistoryItem(string time, string value, bool ok) { Time = time; Value = value; Ok = ok; }
    public string Time { get; }
    public string Value { get; }
    public bool Ok { get; }
}

/// <summary>
/// Lista med de senaste svaren: tid till vänster, svar högerjusterat.
/// Fast höjd för fem rader och aldrig radbrytning – för lång text kortas med "…".
/// </summary>
public sealed class HistoryBox : Control
{
    public const int Lines = 5;
    private IReadOnlyList<HistoryItem> _items = Array.Empty<HistoryItem>();
    private int _lineHeight = -1; // mäts en gång, och igen om teckensnittet ändras

    public HistoryBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Font = Theme.Body;
        AccessibleRole = AccessibleRole.List;
        AccessibleName = "Latest replies";
    }

    public void SetItems(IReadOnlyList<HistoryItem> items)
    {
        _items = items;
        AccessibleDescription = items.Count == 0
            ? "No replies yet"
            : string.Join(", ", items.Select(i => $"{i.Time} {i.Value}"));
        Invalidate();
    }

    private int PadX => Theme.Px(this, 10);
    private int PadY => Theme.Px(this, 6);
    private int LineHeight => _lineHeight >= 0 ? _lineHeight
        : _lineHeight = TextRenderer.MeasureText("Ag", Font).Height + Theme.Px(this, 4);

    /// <summary>Höjd för fem rader + marginal + ram.</summary>
    public int NeededHeight => Lines * LineHeight + 2 * PadY + 2;

    public override Size GetPreferredSize(Size proposedSize) =>
        new(Math.Max(proposedSize.Width, 50), NeededHeight);

    protected override void OnFontChanged(EventArgs e)
    {
        _lineHeight = -1;
        base.OnFontChanged(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.CardBackground);
        Theme.FillRounded(g, ClientRectangle, Theme.Px(this, 4), Theme.InputBackground, Theme.InputStroke);

        int lh = LineHeight;
        int width = ClientSize.Width - 2 * PadX;
        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                                      TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

        if (_items.Count == 0)
        {
            TextRenderer.DrawText(g, "No replies yet", Font,
                new Rectangle(PadX, PadY + 1, width, lh), Theme.TextTertiary, flags);
            return;
        }

        for (int i = 0; i < _items.Count && i < Lines; i++)
        {
            var item = _items[i];
            var row = new Rectangle(PadX, PadY + 1 + i * lh, width, lh);
            int timeW = TextRenderer.MeasureText(g, item.Time + "  ", Font, Size.Empty, flags).Width;
            TextRenderer.DrawText(g, item.Time, Font, row, Theme.TextSecondary, flags);
            var valueRect = new Rectangle(row.X + timeW, row.Y, Math.Max(0, row.Width - timeW), lh);
            TextRenderer.DrawText(g, item.Value, Font, valueRect,
                item.Ok ? Theme.TextPrimary : Theme.CriticalText,
                flags | TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
        }
    }
}
