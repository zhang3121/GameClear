using System.Drawing.Drawing2D;

namespace GameClear.App;

/// <summary>Palette gallery with real gradient previews; applying restarts the UI.</summary>
internal sealed class ThemePickerDialog : Form
{
    private sealed class Swatch : Control
    {
        private readonly ThemePalette _palette;
        private bool _selected, _hover;
        public event Action<ThemePalette>? Picked;
        public ThemePalette Palette => _palette;
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Selected { get => _selected; set { _selected = value; Invalidate(); } }
        public Swatch(ThemePalette palette)
        {
            _palette = palette; Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent; TabStop = true;
        }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Focus(); Picked?.Invoke(_palette); } base.OnMouseDown(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Enter or Keys.Space) { Picked?.Invoke(_palette); e.Handled = true; } base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.Prepare(g);
            float w = Width / Theme.Scale, h = Height / Theme.Scale;
            // Paint from the outside in: solid rounded border first, then clip all
            // background/gradient content to its strict interior. This prevents
            // antialiased gradient pixels from bleeding past the border.
            var outer = new RectangleF(2, 2, w - 4, h - 4);
            float thickness = _selected ? 2.2f : _hover ? 1.5f : 1.1f;
            var inner = RectangleF.Inflate(outer, -thickness, -thickness);
            using (var outerPath = Theme.Round(outer, 14))
            {
                Color borderColor = _selected || _hover ? _palette.Accent : _palette.CardBorder;
                using var border = new SolidBrush(borderColor);
                g.FillPath(border, outerPath);
            }
            using (var clipPath = Theme.Round(inner, Math.Max(2f, 14f - thickness)))
            {
                g.SetClip(clipPath, CombineMode.Intersect);
                using var bg = new LinearGradientBrush(inner, _palette.BgTop, _palette.BgBottom, 20f) { WrapMode = WrapMode.TileFlipXY };
                g.FillRectangle(bg, inner);
                using var side = new SolidBrush(_palette.SideTop);
                g.FillRectangle(side, new RectangleF(inner.X, inner.Y, 12, inner.Height));
                // Miniature dashboard card with its own gradient and accent glow.
                var card = new RectangleF(34, 11, 132, h - 22);
                using var cardPath = Theme.Round(card, 11);
                using var cg = new LinearGradientBrush(card, _palette.CardTop, _palette.CardBottom, 36f);
                g.FillPath(cg, cardPath);
                using var wash = new LinearGradientBrush(card, Theme.A(_palette.Accent, _palette.IsLight ? 26 : 62), Theme.A(_palette.Accent, 0), 40f);
                g.FillPath(wash, cardPath);
                using var cp = new Pen(Theme.A(_palette.CardHighlight, _palette.IsLight ? 190 : 75), 0.8f);
                g.DrawPath(cp, cardPath);
                using var accent = new SolidBrush(_palette.Accent);
                g.FillEllipse(accent, card.X + 14, card.Y + 14, 10, 10);
                using var line = new Pen(_palette.Muted, 1.5f);
                g.DrawLine(line, card.X + 32, card.Y + 16, card.X + 92, card.Y + 16);
                g.DrawLine(line, card.X + 14, card.Y + 36, card.X + 106, card.Y + 36);
                using var pop = new SolidBrush(_palette.Accent2);
                g.FillEllipse(pop, card.X + 14, card.Y + 46, 10, 10);
                using var pop2 = new SolidBrush(_palette.Blue);
                g.FillEllipse(pop2, card.X + 31, card.Y + 46, 10, 10);
                using var active = new SolidBrush(_palette.Orange);
                g.FillEllipse(active, card.X + 48, card.Y + 46, 10, 10);
                Theme.DrawText(g, _palette.Name, Theme.F(15.5f, FontStyle.Bold), _palette.Ink, new RectangleF(184, 10, w - 198, 25), StringAlignment.Near, StringAlignment.Center);
                Theme.DrawText(g, _palette.Tagline, Theme.F(11.5f), _palette.Muted, new RectangleF(184, 34, w - 198, 21), StringAlignment.Near, StringAlignment.Center);
                if (_selected)
                {
                    using var dot = new SolidBrush(_palette.Accent);
                    g.FillEllipse(dot, w - 28, (h - 14) / 2f, 14, 14);
                    using var tick = new Pen(_palette.AccentInk, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    g.DrawLines(tick, new[] { new PointF(w - 24.5f, h / 2f), new PointF(w - 22f, h / 2f + 2.7f), new PointF(w - 18.5f, h / 2f - 2.5f) });
                }
            }
            g.ResetClip();
        }
    }

    private readonly List<Swatch> _swatches = [];
    public string SelectedId { get; private set; }

    internal ThemePickerDialog(string currentId)
    {
        SelectedId = ThemePalettes.Get(currentId).Id;
        Text = "界面配色"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent; AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Hex("#152C2D"); ForeColor = Theme.P.Ink;
        ClientSize = new Size(S(620), S(568));
        var heading = new Label { Text = "选择你的界面配色", AutoSize = false, Bounds = R(26, 18, 568, 34), Font = Theme.F(21, FontStyle.Bold), ForeColor = Theme.P.Ink, BackColor = Color.Transparent };
        var hint = new Label { Text = "所有主题都使用渐变模块与同一套信息层级。纯白、纯黑为独立调色板，不是简单反色。应用后界面会自动重启一次。", AutoSize = false, Bounds = R(26, 56, 568, 38), Font = Theme.F(12.5f), ForeColor = Theme.P.Muted, BackColor = Color.Transparent };
        Controls.Add(heading); Controls.Add(hint);
        int y = 104;
        foreach (var palette in ThemePalettes.All)
        {
            var sw = new Swatch(palette) { Bounds = R(30, y, 560, 70), Selected = palette.Id == SelectedId };
            sw.Picked += picked => { SelectedId = picked.Id; foreach (var s in _swatches) s.Selected = ReferenceEquals(s, sw); };
            _swatches.Add(sw); Controls.Add(sw); y += 78;
        }
        var cancel = new ActionButton { Caption = "取消", Bounds = R(360, 510, 104, 42) };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        var apply = new ActionButton { Caption = "应用配色并重启", Primary = true, Bounds = R(474, 510, 152, 42) };
        apply.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        Controls.Add(cancel); Controls.Add(apply);
        KeyPreview = true;
    }

    private int S(float n) => (int)Math.Round(n * Theme.Scale);
    private Rectangle R(float x, float y, float w, float h) => new(S(x), S(y), S(w), S(h));
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); NativeUi.EnableDarkTitleBar(Handle); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } base.OnKeyDown(e); }
}
