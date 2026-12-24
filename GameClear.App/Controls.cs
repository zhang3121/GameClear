using System.ComponentModel;
using System.Drawing.Drawing2D;
using GameClear.Core;

namespace GameClear.App;

internal enum PrimaryVisualMode
{
    Ready,
    Active,
    Busy
}

/// <summary>The large primary action. All coordinates are virtual 96-DPI pixels.</summary>
internal sealed class GlowButton : Control
{
    private bool _hover;
    private bool _pressed;
    private PrimaryVisualMode _mode = PrimaryVisualMode.Ready;
    private const float Pad = 20f;
    private const float BoxW = 280f;
    private const float BoxH = 110f;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal PrimaryVisualMode VisualMode
    {
        get => _mode;
        set { _mode = value; Cursor = value == PrimaryVisualMode.Busy ? Cursors.Default : Cursors.Hand; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string Title { get; set; } = "一键清场";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string Subtitle { get; set; } = "自动关闭 + 持续屏蔽";

    internal GlowButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left && _mode != PrimaryVisualMode.Busy) { _pressed = true; Focus(); Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && _mode != PrimaryVisualMode.Busy)
        {
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Card);
        Theme.Prepare(g);
        var box = Theme.R(18, 18, BoxW, BoxH);
        Color c1, c2, text;
        if (_mode == PrimaryVisualMode.Active)
        {
            c1 = _hover ? Theme.Hex("#FFC56E") : Theme.Active;
            c2 = _hover ? Theme.Hex("#FF9470") : Theme.ActiveHot;
            text = Theme.Hex("#241407");
        }
        else if (_mode == PrimaryVisualMode.Busy)
        {
            c1 = Theme.Hex("#34445E");
            c2 = Theme.Hex("#2A3950");
            text = Theme.Hex("#D5E0F2");
        }
        else
        {
            c1 = _hover ? Theme.Hex("#64F4BA") : Theme.Accent;
            c2 = _hover ? Theme.Hex("#27E1DB") : Theme.AccentTeal;
            text = Theme.Hex("#06201B");
        }
        if (_mode != PrimaryVisualMode.Busy) Theme.Glow(g, _mode == PrimaryVisualMode.Active ? Theme.ActiveHot : Theme.Accent, box, 34, 5);
        if (_pressed) box = RectangleF.Inflate(box, -2, -2);
        else if (_hover && _mode != PrimaryVisualMode.Busy) box = RectangleF.Inflate(box, 1.5f, 1.5f);
        using (var path = Theme.Round(box, 35))
        using (var brush = new LinearGradientBrush(box, c1, c2, 18f))
        {
            brush.WrapMode = WrapMode.TileFlipXY;
            g.FillPath(brush, path);
        }
        // Soft top highlight for a glassy edge.
        using (var edge = new Pen(Theme.A(Color.White, _mode == PrimaryVisualMode.Busy ? 18 : 70), 1f))
        using (var inner = Theme.Round(RectangleF.Inflate(box, -1.2f, -1.2f), 34))
            g.DrawPath(edge, inner);
        if (Focused && ShowFocusCues && _mode != PrimaryVisualMode.Busy)
        {
            using var focus = new Pen(Theme.A(Color.White, 150), 1.6f);
            using var path = Theme.Round(RectangleF.Inflate(box, -4.5f, -4.5f), 31);
            g.DrawPath(focus, path);
        }

        float titleY = string.IsNullOrWhiteSpace(Subtitle) ? box.Y : box.Y + 17;
        Theme.DrawText(g, Title, Theme.ButtonTitle, text, Theme.R(box.X, titleY, box.Width, 38),
            StringAlignment.Center, StringAlignment.Center);
        if (!string.IsNullOrWhiteSpace(Subtitle))
        {
            Theme.DrawText(g, Subtitle, Theme.ButtonSub, Theme.A(text, 185), Theme.R(box.X + 8, box.Y + 63, box.Width - 16, 24),
                StringAlignment.Center, StringAlignment.Center);
        }
    }
}

internal sealed class ActionButton : Control
{
    private bool _hover;
    private bool _pressed;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string Caption { get; set; } = "";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Accent { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Primary { get; set; }

    internal ActionButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Focus(); Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; } base.OnKeyDown(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Card);
        Theme.Prepare(g);
        float w = Width / Theme.Scale, h = Height / Theme.Scale;
        var rect = Theme.R(0, 0, w, h);
        if (_pressed) rect = Theme.R(1, 1, w - 2, h - 2);
        Color bg, border, fg;
        if (Primary)
        {
            bg = _hover ? Theme.Hex("#49F0B4") : Theme.Accent;
            border = Theme.A(Color.White, 70);
            fg = Theme.Hex("#06201B");
        }
        else if (Accent)
        {
            bg = _hover ? Theme.Hex("#243A32") : Theme.Hex("#182E29");
            border = _hover ? Theme.Hex("#3ECF9A") : Theme.Hex("#276452");
            fg = Theme.Hex("#8DF1C7");
        }
        else
        {
            bg = _hover ? Theme.Hex("#2E5150") : Theme.Hex("#223D3E");
            border = _hover ? Theme.Hex("#5A918A") : Theme.Hex("#3A6060");
            fg = _hover ? Theme.Hex("#F2F8F5") : Theme.Hex("#D7E8E2");
        }
        Theme.FillRound(g, bg, rect, Math.Min(14, h / 2));
        if (Enabled) Theme.StrokeRound(g, border, RectangleF.Inflate(rect, -0.5f, -0.5f), Math.Min(14, h / 2), 1f);
        var font = Primary ? Theme.DialogButton : Theme.Link;
        Theme.DrawText(g, Caption, font, Enabled ? fg : Theme.Subtle, Theme.R(0, -0.5f, w, h), StringAlignment.Center, StringAlignment.Center);
        if (Focused && ShowFocusCues && Enabled)
        {
            using var p = new Pen(Theme.A(Color.White, 160), 1.2f);
            using var path = Theme.Round(RectangleF.Inflate(rect, -2.5f, -2.5f), Math.Min(10, h / 2));
            g.DrawPath(p, path);
        }
    }
}

internal sealed class SwitchToggle : Control
{
    private bool _checked;
    private bool _hover;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Checked
    {
        get => _checked;
        set { _checked = value; Invalidate(); }
    }

    internal event EventHandler? CheckedChanged;

    internal SwitchToggle()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && Enabled) Toggle();
        base.OnMouseUp(e);
    }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Space or Keys.Enter && Enabled) { Toggle(); e.Handled = true; } base.OnKeyDown(e); }
    private void Toggle() { _checked = !_checked; Invalidate(); CheckedChanged?.Invoke(this, EventArgs.Empty); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Card);
        Theme.Prepare(g);
        float w = Width / Theme.Scale, h = Height / Theme.Scale;
        Color track = _checked ? (Enabled ? Theme.Accent : Theme.A(Theme.Accent, 125)) : Theme.Hex("#25354D");
        if (_hover && Enabled) track = _checked ? Theme.Hex("#64F4BA") : Theme.Hex("#304664");
        Theme.FillRound(g, track, Theme.R(0, (h - 20) / 2f, 38, 20), 10);
        float knobX = _checked ? 20 : 3;
        using (var knob = new SolidBrush(_checked ? Theme.Hex("#06201B") : Theme.Hex("#B8C7DD")))
            g.FillEllipse(knob, knobX, (h - 14) / 2f, 14, 14);
        Theme.DrawText(g, Text, Theme.Footer, Enabled ? Theme.TextSoft : Theme.Subtle, Theme.R(49, 0, w - 49, h), StringAlignment.Near, StringAlignment.Center);
        if (Focused && ShowFocusCues && Enabled)
        {
            using var p = new Pen(Theme.A(Theme.Accent, 140), 1f);
            using var path = Theme.Round(Theme.R(-3, 1, w + 6, h - 2), 11);
            g.DrawPath(p, path);
        }
    }
}

internal sealed class ResourceRow : Control
{
    private bool _hover;
    private string _runtimeText = "保留";
    private Color _runtimeColor = Theme.Subtle;

    internal ProgramInfo Program { get; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Checked { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool ToggleAllowed { get; set; } = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal ScrollList? Owner { get; set; }
    internal event Action<ResourceRow>? ToggleRequested;

    internal ResourceRow(ProgramInfo program)
    {
        Program = program;
        Checked = program.Selected;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Theme.Card;
        TabStop = false;
    }

    internal void SetRuntime(string text, Color color) { _runtimeText = text; _runtimeColor = color; Invalidate(); }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseWheel(MouseEventArgs e) { Owner?.ForwardWheel(e.Delta); base.OnMouseWheel(e); }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) ToggleRequested?.Invoke(this);
        base.OnMouseUp(e);
    }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Card);
        Theme.Prepare(g);
        float w = Width / Theme.Scale, h = 48f;
        Color bg = _hover && ToggleAllowed && Enabled ? Theme.RowHover : Theme.Row;
        Theme.FillRound(g, bg, Theme.R(0, 0, w, h), 13);
        if (_hover && ToggleAllowed && Enabled)
        {
            using var accent = new SolidBrush(Theme.A(Program.Accent == "" ? Theme.Accent : Theme.Hex(Program.Accent), 210));
            g.FillEllipse(accent, 0.5f, 19.5f, 3f, 9f);
        }

        // Checkbox
        var cb = Theme.R(15, 15, 18, 18);
        if (Checked)
        {
            Theme.FillRound(g, Theme.Accent, cb, 5);
            using var tick = new Pen(Theme.Hex("#06201B"), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLines(tick, new[] { new PointF(19.2f, 24.1f), new PointF(22.9f, 27.6f), new PointF(28.6f, 20.8f) });
        }
        else
        {
            Theme.StrokeRound(g, Enabled ? Theme.Hex("#465C7C") : Theme.Hex("#2D3D54"), cb, 5, 1.25f);
            if (_hover && Enabled && ToggleAllowed) Theme.StrokeRound(g, Theme.Hex("#7895BA"), cb, 5, 1.25f);
        }

        Color accentColor;
        try { accentColor = Theme.Hex(string.IsNullOrWhiteSpace(Program.Accent) ? "#3CE8A5" : Program.Accent); }
        catch { accentColor = Theme.Accent; }
        Theme.FillRound(g, Theme.A(accentColor, 29), Theme.R(47, 9, 30, 30), 10);
        Theme.DrawText(g, Program.Glyph, Theme.RowGlyph, accentColor, Theme.R(47, 8.5f, 30, 30), StringAlignment.Center, StringAlignment.Center, false, false);

        Theme.DrawText(g, Program.DisplayName, Theme.RowTitle, Enabled ? Theme.Text : Theme.Muted, Theme.R(89, 5.5f, 286, 20), StringAlignment.Near, StringAlignment.Center);
        Theme.DrawText(g, Program.Detail, Theme.RowDetail, Theme.Subtle, Theme.R(89, 24, 286, 17), StringAlignment.Near, StringAlignment.Center);

        long shown = Program.PrivateBytes > 0 ? Program.PrivateBytes : Program.WorkingSetBytes;
        Theme.DrawText(g, Format.Bytes(shown), Theme.RowMeta, Theme.TextSoft, Theme.R(386, 0, 110, h), StringAlignment.Far, StringAlignment.Center);

        float pillX = 522, pillY = 13.5f, pillH = 21;
        var catSize = g.MeasureString(Program.Category, Theme.RowMini, 200, StringFormat.GenericTypographic);
        float pillW = Math.Min(126, Math.Max(49, catSize.Width + 18));
        Theme.FillRound(g, Theme.Pill, Theme.R(pillX, pillY, pillW, pillH), 8);
        Theme.DrawText(g, Program.Category, Theme.RowMini, Theme.Hex("#A8BCD8"), Theme.R(pillX, pillY - 0.4f, pillW, pillH), StringAlignment.Center, StringAlignment.Center);

        Theme.DrawText(g, _runtimeText, Theme.RowMini, _runtimeColor, Theme.R(w - 182, 0, 164, h), StringAlignment.Far, StringAlignment.Center);
    }
}

/// <summary>Lightweight scroll container with a slim custom scrollbar and no native scroll chrome.</summary>
internal sealed class ScrollList : Panel
{
    private readonly List<ResourceRow> _rows = [];
    private int _offset;
    private const int RowVirtualHeight = 48;
    private const int GapVirtual = 5;
    private const int TopVirtual = 3;
    private const int ScrollReserveVirtual = 15;

    internal ScrollList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        AutoScroll = false;
        TabStop = true;
    }

    internal void SetRows(IEnumerable<ResourceRow> rows)
    {
        SuspendLayout();
        foreach (Control c in Controls.Cast<Control>().ToList()) c.Dispose();
        Controls.Clear();
        _rows.Clear();
        _rows.AddRange(rows);
        foreach (var row in _rows)
        {
            row.Owner = this;
            Controls.Add(row);
        }
        _offset = 0;
        ResumeLayout(false);
        UpdateLayout();
    }

    internal void UpdateLayout()
    {
        if (_rows.Count == 0) { Invalidate(); return; }
        int rowH = (int)Math.Round(RowVirtualHeight * Theme.Scale);
        int gap = (int)Math.Round(GapVirtual * Theme.Scale);
        int top = (int)Math.Round(TopVirtual * Theme.Scale);
        int width = Math.Max(80, ClientSize.Width - (int)Math.Round(ScrollReserveVirtual * Theme.Scale));
        int content = top + _rows.Count * (rowH + gap);
        int max = Math.Max(0, content - ClientSize.Height);
        _offset = Math.Clamp(_offset, 0, max);
        for (int i = 0; i < _rows.Count; i++)
        {
            _rows[i].SetBounds(0, top + i * (rowH + gap) - _offset, width, rowH);
        }
        Invalidate();
    }

    internal void ForwardWheel(int delta)
    {
        if (_rows.Count == 0) return;
        int rowH = (int)Math.Round((RowVirtualHeight + GapVirtual) * Theme.Scale);
        int content = (int)Math.Round(TopVirtual * Theme.Scale) + _rows.Count * rowH;
        int max = Math.Max(0, content - ClientSize.Height);
        int lines = Math.Max(1, Math.Abs(delta) / 120);
        _offset = Math.Clamp(_offset - Math.Sign(delta) * lines * rowH, 0, max);
        UpdateLayout();
    }

    protected override void OnResize(EventArgs eventargs) { base.OnResize(eventargs); UpdateLayout(); }
    protected override void OnMouseWheel(MouseEventArgs e) { ForwardWheel(e.Delta); base.OnMouseWheel(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(Theme.Card);
        if (_rows.Count == 0) return;
        Theme.Prepare(g);
        float vh = Height / Theme.Scale;
        int rowPitch = (int)Math.Round((RowVirtualHeight + GapVirtual) * Theme.Scale);
        int content = (int)Math.Round(TopVirtual * Theme.Scale) + _rows.Count * rowPitch;
        int visible = ClientSize.Height;
        if (content <= visible + 1) return;
        float trackX = (Width - 6) / Theme.Scale;
        float pad = 5f;
        var track = Theme.R(trackX, pad, 3.5f, vh - pad * 2);
        Theme.FillRound(g, Theme.Hex("#1D2B42"), track, 2);
        float frac = visible / (float)content;
        float thumbH = Math.Max(30, track.Height * frac);
        float travel = track.Height - thumbH;
        float pos = travel * (_offset / (float)Math.Max(1, content - visible));
        Theme.FillRound(g, Theme.Hex("#4D678E"), Theme.R(trackX, pad + pos, 3.5f, thumbH), 2);
    }
}
