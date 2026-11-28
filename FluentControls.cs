namespace PingMonitor;

// Kontroller i Windows 11-stil. De bygger på WinForms egna kontroller (Panel, Button,
// CheckBox, RadioButton) och ritar bara om utseendet, så tangentbord, fokus, klick
// och skärmläsarstöd fungerar som vanligt.

/// <summary>Kort: ljus yta med rundade hörn och tunn kant (motsvarar Fluent "card").</summary>
public class CardPanel : Panel
{
    public CardPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = Theme.CardBackground;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Hörnen utanför rundningen får förälderns färg
        e.Graphics.Clear(Parent?.BackColor ?? Theme.PageBackground);
        Theme.FillRounded(e.Graphics, ClientRectangle, Theme.Px(this, 8), Theme.CardBackground, Theme.CardStroke);
    }
}

/// <summary>Knapp i Fluent-stil: accent (huvudåtgärd) eller standard, med valfri ikon.</summary>
public sealed class FluentButton : Button
{
    private bool _hover, _pressed;
    private bool _accent;
    private string _glyph = "";
    private Font? _iconFont;

    public FluentButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Font = Theme.Body;
        Cursor = Cursors.Hand;
    }

    /// <summary>Accentfärgad knapp för huvudåtgärden.</summary>
    public bool Accent { get => _accent; set { _accent = value; Invalidate(); } }

    /// <summary>Ikon (tecken ur Segoe Fluent Icons) före texten.</summary>
    public string Glyph { get => _glyph; set { _glyph = value; Invalidate(); } }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var t = TextRenderer.MeasureText(Text, Font);
        int glyph = 0;
        if (_glyph.Length > 0)
        {
            _iconFont ??= Theme.IconFont(Font.SizeInPoints);
            glyph = TextRenderer.MeasureText(_glyph, _iconFont).Width + Theme.Px(this, 4);
        }
        return new Size(t.Width + glyph + Theme.Px(this, 24), Math.Max(t.Height + Theme.Px(this, 10), Theme.Px(this, 32)));
    }

    /// <summary>Kör en åtgärd när knappen klickas (mus, Enter eller mellanslag).</summary>
    public void LinkOrClick(Action action) => Click += (_, _) => action();

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { _hover = _pressed = false; Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.CardBackground);

        Color fill, text, stroke;
        if (!Enabled)
        {
            fill = Theme.HighContrast ? SystemColors.Window : Color.FromArgb(0xF5, 0xF5, 0xF5);
            text = Theme.TextDisabled;
            stroke = Theme.ControlStroke;
        }
        else if (_accent)
        {
            fill = _pressed ? Theme.AccentFillPressed : _hover ? Theme.AccentFillHover : Theme.AccentFill;
            text = Theme.TextOnAccent;
            stroke = fill;
        }
        else
        {
            fill = _pressed ? Theme.ControlFillPressed : _hover ? Theme.ControlFillHover : Theme.ControlFill;
            text = _pressed ? Theme.TextSecondary : Theme.TextPrimary;
            stroke = Theme.ControlStroke;
            if (Theme.HighContrast && (_hover || _pressed)) text = SystemColors.HighlightText;
        }

        float radius = Theme.Px(this, 4);
        var rect = ClientRectangle;
        rect.Inflate(-1, -1);
        Theme.FillRounded(g, rect, radius, fill, stroke);
        if (!_accent && Enabled && !Theme.HighContrast)
        {
            // Fluent-knappar har en något mörkare underkant
            using var p = new Pen(Theme.ControlStrokeBottom);
            g.DrawLine(p, rect.Left + radius, rect.Bottom - 1, rect.Right - radius, rect.Bottom - 1);
        }

        // Ikon + text, centrerat tillsammans
        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                                      TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        var textSize = TextRenderer.MeasureText(g, Text, Font, Size.Empty, flags);
        int gap = 0, glyphW = 0;
        if (_glyph.Length > 0)
        {
            _iconFont ??= Theme.IconFont(Font.SizeInPoints);
            glyphW = TextRenderer.MeasureText(g, _glyph, _iconFont, Size.Empty, flags).Width;
            gap = Theme.Px(this, 8);
        }
        int x = (Width - (glyphW + gap + textSize.Width)) / 2;
        if (glyphW > 0)
            TextRenderer.DrawText(g, _glyph, _iconFont, new Rectangle(x, 0, glyphW, Height), text, flags);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(x + glyphW + gap, 0, textSize.Width + 2, Height), text, flags);

        if (Focused && ShowFocusCues) Theme.DrawFocus(g, ClientRectangle, radius + 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _iconFont?.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>Av/på-reglage (motsvarar Fluent ToggleSwitch). Bygger på CheckBox.</summary>
public sealed class ToggleSwitch : CheckBox
{
    private bool _hover;

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        AutoSize = true; // storleken räknas ut vid layout (GetPreferredSize), inte i förväg
        Font = Theme.Body;
        Cursor = Cursors.Hand;
    }

    private int TrackW => Theme.Px(this, 40);
    private int TrackH => Theme.Px(this, 20);
    private int Gap => Theme.Px(this, 12);

    public override Size GetPreferredSize(Size proposedSize)
    {
        var t = TextRenderer.MeasureText(Text, Font);
        return new Size(TrackW + Gap + t.Width + Theme.Px(this, 4), Math.Max(TrackH, t.Height) + Theme.Px(this, 8));
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.PageBackground);

        int w = TrackW, h = TrackH;
        var track = new Rectangle(1, (Height - h) / 2, w, h);
        float r = h / 2f;
        if (Checked)
            Theme.FillRounded(g, track, r, _hover ? Theme.AccentFillHover : Theme.AccentFill);
        else
            Theme.FillRounded(g, track, r, _hover ? Theme.SubtleFillHover : Theme.InputBackground, Theme.ControlStrongStroke);

        // Knoppen växer lite när musen är över (som i Windows 11)
        int knob = Theme.Px(this, _hover ? 14 : 12);
        int kx = Checked ? track.Right - Theme.Px(this, 4) - knob : track.Left + Theme.Px(this, 4);
        var knobRect = new Rectangle(kx, track.Top + (h - knob) / 2, knob, knob);
        Theme.FillRounded(g, knobRect, knob / 2f, Checked ? Theme.TextOnAccent : Theme.ControlStrongFill);

        var textRect = new Rectangle(track.Right + Gap, 0, Width - track.Right - Gap, Height);
        TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? Theme.TextPrimary : Theme.TextDisabled,
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        if (Focused && ShowFocusCues)
        {
            var f = track;
            f.Inflate(Theme.Px(this, 3), Theme.Px(this, 3));
            f.Intersect(ClientRectangle);
            Theme.DrawFocus(g, f, r + 3);
        }
    }
}

/// <summary>
/// Ett val i en väljarrad (motsvarar Fluent SelectorBar). Bygger på RadioButton,
/// så valen i samma behållare hör ihop och piltangenterna växlar mellan dem.
/// </summary>
public sealed class SelectorItem : RadioButton
{
    private bool _hover;

    public SelectorItem(string text)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        AutoSize = true; // storleken räknas ut vid layout (GetPreferredSize)
        Text = text;
        Font = Theme.Body;
        Cursor = Cursors.Hand;
        Margin = new Padding(0);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var t = TextRenderer.MeasureText(Text, Theme.BodyStrong);
        return new Size(t.Width + Theme.Px(this, 24), Theme.Px(this, 34));
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.PageBackground);
        float radius = Theme.Px(this, 4);

        var body = ClientRectangle;
        body.Inflate(-Theme.Px(this, 2), -Theme.Px(this, 2));
        if (_hover && !Checked) Theme.FillRounded(g, body, radius, Theme.SubtleFillHover);

        TextRenderer.DrawText(g, Text, Checked ? Theme.BodyStrong : Theme.Body, body,
            Checked ? Theme.TextPrimary : Theme.TextSecondary,
            TextFormatFlags.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPrefix);

        if (Checked)
        {
            // Accentfärgat streck under valt alternativ
            int w = Theme.Px(this, 16), h = Theme.Px(this, 3);
            var pill = new Rectangle((Width - w) / 2, Height - h - Theme.Px(this, 2), w, h);
            Theme.FillRounded(g, pill, h / 2f, Theme.AccentFill);
        }

        if (Focused && ShowFocusCues) Theme.DrawFocus(g, ClientRectangle, radius + 1);
    }
}

/// <summary>
/// Låst fält som visar adressen medan pingningen pågår. Ersätter det avstängda
/// kombinationsfältet, som Windows ritar med blåmarkerad text.
/// </summary>
public sealed class LockedField : Control
{
    private Font? _iconFont;

    public LockedField()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Font = Theme.Body;
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        AccessibleName = $"Pinging {Text}";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.CardBackground);
        var rect = ClientRectangle;
        Theme.FillRounded(g, rect, Theme.Px(this, 4),
            Theme.HighContrast ? SystemColors.Window : Color.FromArgb(0xF5, 0xF5, 0xF5), Theme.ControlStroke);

        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                                      TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        _iconFont ??= Theme.IconFont(Font.SizeInPoints * 0.85f);
        int pad = Theme.Px(this, 8);
        int iconW = TextRenderer.MeasureText(g, Theme.GlyphLock, _iconFont, Size.Empty, flags).Width;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(pad - 3, 0, Width - 2 * pad - iconW, Height),
            Theme.TextSecondary, flags);
        TextRenderer.DrawText(g, Theme.GlyphLock, _iconFont, new Rectangle(Width - pad - iconW, 0, iconW, Height),
            Theme.TextTertiary, flags);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _iconFont?.Dispose();
        base.Dispose(disposing);
    }
}
