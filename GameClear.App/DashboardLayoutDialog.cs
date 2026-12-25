using GameClear.Core;

namespace GameClear.App;

/// <summary>Real checklist + ordering dialog for dashboard telemetry modules.</summary>
internal sealed class DashboardLayoutDialog : Form
{
    private sealed class ModuleItem
    {
        public string Id { get; init; } = "";
        public string Title { get; init; } = "";
        public override string ToString() => Title;
    }

    private readonly CheckedListBox _list;
    private readonly List<(string Id, string Title)> _defaults;
    public List<string> ModuleOrder { get; private set; } = [];
    public HashSet<string> HiddenModules { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    internal DashboardLayoutDialog(IEnumerable<(string Id, string Title)> modules, IEnumerable<string> hidden, IEnumerable<(string Id, string Title)> defaults)
    {
        var ordered = modules.ToList();
        _defaults = defaults.ToList();
        Text = "自定义仪表盘模块";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Hex("#152C2D");
        ForeColor = Theme.Hex("#F2F8F5");
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size((int)Math.Round(560 * Theme.Scale), (int)Math.Round(580 * Theme.Scale));
        Font = Theme.F(13);
        var heading = new Label { Text = "选择要显示的模块，并调整顺序", AutoSize = false, Bounds = ScaleRect(24, 18, 512, 34), Font = Theme.F(20, FontStyle.Bold), ForeColor = Theme.Hex("#F2F8F5"), BackColor = Color.Transparent };
        var hint = new Label { Text = "打勾表示显示；点选一行后用「上移 / 下移」调整位置。顺序按从左到右、从上到下排列。", AutoSize = false, Bounds = ScaleRect(24, 55, 512, 40), Font = Theme.F(12.5f), ForeColor = Theme.Hex("#9DB8B3"), BackColor = Color.Transparent };
        Controls.Add(heading); Controls.Add(hint);
        _list = new CheckedListBox
        {
            Bounds = ScaleRect(24, 102, 512, 344),
            // Click the checkbox itself to toggle; clicking the row text only selects it for reordering.
            CheckOnClick = false,
            IntegralHeight = false,
            BackColor = Theme.Hex("#182B2C"),
            ForeColor = Theme.Hex("#E5F1ED"),
            BorderStyle = BorderStyle.FixedSingle,
            Font = Theme.F(14),
            ItemHeight = (int)Math.Round(32 * Theme.Scale),
            Padding = new Padding((int)(4 * Theme.Scale))
        };
        var hiddenSet = new HashSet<string>(hidden, StringComparer.OrdinalIgnoreCase);
        foreach (var module in ordered)
        {
            int index = _list.Items.Add(new ModuleItem { Id = module.Id, Title = module.Title });
            _list.SetItemChecked(index, !hiddenSet.Contains(module.Id));
        }
        if (_list.Items.Count > 0) _list.SelectedIndex = 0;
        Controls.Add(_list);
        AddButton("上移", 24, 466, 96, (_, _) => MoveSelected(-1));
        AddButton("下移", 130, 466, 96, (_, _) => MoveSelected(1));
        AddButton("全部显示", 286, 466, 112, (_, _) => { for (int i = 0; i < _list.Items.Count; i++) _list.SetItemChecked(i, true); });
        AddButton("恢复默认", 408, 466, 128, (_, _) => ResetDefaults());
        AddButton("取消", 312, 524, 104, (_, _) => { DialogResult = DialogResult.Cancel; Close(); });
        AddButton("保存", 426, 524, 114, (_, _) => SaveAndClose(), primary: true);
        AcceptButton = null;
        KeyPreview = true;
    }

    private Rectangle ScaleRect(float x, float y, float w, float h) => new((int)Math.Round(x * Theme.Scale), (int)Math.Round(y * Theme.Scale), (int)Math.Round(w * Theme.Scale), (int)Math.Round(h * Theme.Scale));

    private void AddButton(string caption, float x, float y, float w, EventHandler click, bool primary = false)
    {
        var button = new ActionButton { Caption = caption, Primary = primary, Bounds = ScaleRect(x, y, w, 42) };
        button.Click += click;
        Controls.Add(button);
    }

    private void MoveSelected(int delta)
    {
        int i = _list.SelectedIndex, j = i + delta;
        if (i < 0 || j < 0 || j >= _list.Items.Count) return;
        object item = _list.Items[i];
        bool isChecked = _list.GetItemChecked(i);
        _list.Items.RemoveAt(i);
        _list.Items.Insert(j, item);
        _list.SetItemChecked(j, isChecked);
        _list.SelectedIndex = j;
        _list.Invalidate();
    }

    private void ResetDefaults()
    {
        _list.Items.Clear();
        foreach (var module in _defaults)
        {
            int index = _list.Items.Add(new ModuleItem { Id = module.Id, Title = module.Title });
            _list.SetItemChecked(index, true);
        }
        if (_list.Items.Count > 0) _list.SelectedIndex = 0;
    }

    private void SaveAndClose()
    {
        ModuleOrder = _list.Items.Cast<ModuleItem>().Select(m => m.Id).ToList();
        HiddenModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _list.Items.Count; i++)
            if (!_list.GetItemChecked(i)) HiddenModules.Add(((ModuleItem)_list.Items[i]).Id);
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeUi.EnableDarkTitleBar(Handle);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
        else if (e.KeyCode == Keys.Enter && !_list.Focused) { SaveAndClose(); }
        base.OnKeyDown(e);
    }
}
