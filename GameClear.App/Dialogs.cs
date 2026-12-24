using System.Drawing.Drawing2D;
using System.Drawing.Text;
using GameClear.Core;

namespace GameClear.App;

/// <summary>Small borderless dark modal used for confirmations and rules.</summary>
internal sealed class DarkDialog : Form
{
    private readonly string _title;
    private readonly string _message;
    private readonly string _primaryText;
    private readonly string? _secondaryText;
    private float _messageHeight;
    private const float VW = 620f;
    private const float PadX = 34f;
    private const float MessageWidth = VW - PadX * 2;

    internal DarkDialog(string title, string message, string primaryText = "知道了", string? secondaryText = null, bool accentPrimary = true)
    {
        _title = title;
        _message = message;
        _primaryText = primaryText;
        _secondaryText = secondaryText;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = Theme.Hex("#152C2D");
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        KeyPreview = true;
        Font = Theme.DialogBody;
        using var measure = Graphics.FromHwnd(IntPtr.Zero);
        using var fmt = new StringFormat { Trimming = StringTrimming.None, FormatFlags = StringFormatFlags.LineLimit };
        _messageHeight = measure.MeasureString(message, Theme.DialogBody, new SizeF(MessageWidth, 2000), fmt).Height;
        float h = Math.Max(270, 98 + _messageHeight + 92);
        ClientSize = new Size((int)Math.Round(VW * Theme.Scale), (int)Math.Round(h * Theme.Scale));

        float top = 98 + _messageHeight + 28;
        float primaryW = Math.Max(124, _primaryText.Length * 17 + 44);
        float primaryX = VW - PadX - primaryW;
        var primary = new ActionButton
        {
            Caption = _primaryText,
            Primary = accentPrimary,
            Bounds = new Rectangle((int)Math.Round(primaryX * Theme.Scale), (int)Math.Round(top * Theme.Scale),
                (int)Math.Round(primaryW * Theme.Scale), (int)Math.Round(42 * Theme.Scale))
        };
        primary.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        Controls.Add(primary);
        if (_secondaryText != null)
        {
            float secondaryW = Math.Max(104, _secondaryText.Length * 17 + 40);
            var secondary = new ActionButton
            {
                Caption = _secondaryText,
                Bounds = new Rectangle((int)Math.Round((primaryX - 14 - secondaryW) * Theme.Scale), (int)Math.Round(top * Theme.Scale),
                    (int)Math.Round(secondaryW * Theme.Scale), (int)Math.Round(42 * Theme.Scale))
            };
            secondary.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(secondary);
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeUi.EnableRoundedCorners(Handle);
        NativeUi.EnableDarkTitleBar(Handle);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape && _secondaryText != null) { DialogResult = DialogResult.Cancel; Close(); }
        else if (e.KeyCode == Keys.Enter && _secondaryText == null) { DialogResult = DialogResult.OK; Close(); }
        base.OnKeyDown(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && e.Y < 56 * Theme.Scale) NativeUi.BeginWindowDrag(Handle);
        base.OnMouseDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Prepare(g);
        float h = Height / Theme.Scale;
        using (var bg = new LinearGradientBrush(Theme.R(0, 0, VW, h), Theme.Hex("#203C3D"), Theme.Hex("#132829"), 90f))
            g.FillRectangle(bg, Theme.R(0, 0, VW, h));
        using (var border = new Pen(Theme.Hex("#365756"), 1f))
        using (var path = Theme.Round(Theme.R(0.5f, 0.5f, VW - 1, h - 1), 20))
            g.DrawPath(border, path);
        // Accent mark + product name.
        Theme.FillRound(g, Theme.Accent, Theme.R(PadX, 29, 4, 18), 2);
        Theme.DrawText(g, "清场 GAMECLEAR", Theme.Tiny, Theme.Accent, Theme.R(PadX + 13, 25, 240, 26), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, _title, Theme.DialogTitle, Theme.Text, Theme.R(PadX, 53, MessageWidth, 38), StringAlignment.Near, StringAlignment.Center);
        Theme.DrawText(g, _message, Theme.DialogBody, Theme.Hex("#C9DDD7"), Theme.R(PadX, 103, MessageWidth, _messageHeight + 4), StringAlignment.Near, StringAlignment.Near, wrap: true, ellipsis: false);
    }
}
