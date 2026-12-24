using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using GameClear.Core;

namespace GameClear.App;

internal sealed class MainForm : Form
{
    private const float VW = 1040f, VH = 760f;
    private static readonly RectangleF HeroRect = Theme.R(32, 76, 976, 246);
    private static readonly RectangleF ListRect = Theme.R(32, 458, 976, 246);
    private static readonly RectangleF CloseRect = Theme.R(984, 0, 56, 64);
    private static readonly RectangleF MinRect = Theme.R(926, 0, 58, 64);
    private static readonly RectangleF PrimaryBox = Theme.R(722, 142, 280, 110);
    private static readonly RectangleF PrimaryHitRect = Theme.R(708, 128, 308, 138);

    private readonly AppSettings _settings;
    private readonly SessionEngine _engine;
    private readonly SingleInstance _single;
    private readonly string[] _args;
    private ScanSnapshot _scan = new();
    private List<ResourceRow> _rows = [];
    private MemorySnapshot _memory;
    private GpuSnapshot _gpu = GpuSnapshot.Unavailable;
    private StartResult? _lastStart;
    private RestoreResult? _lastRestore;
    private readonly HashSet<string> _restoredIds = new(StringComparer.OrdinalIgnoreCase);
    private double _gpuBefore;
    private bool _busy;
    private string _busyLabel = "";
    private string _notice = "";
    private bool _noticeIsError;
    private bool _justRestored;
    private bool _hoverClose, _hoverMin;
    private bool _hoverPrimary;
    private PrimaryVisualMode _primaryMode = PrimaryVisualMode.Ready;
    private string _primaryTitle = "一键清场";
    private string _primarySubtitle = "自动关闭 + 持续屏蔽";
    private bool _exitingForElevation;
    private bool _reallyExit;
    private bool _hotkeyOk;
    private bool _recoveryPromptScheduled;
    private bool _startQueued;
    private DateTime _lastStartRequested = DateTime.MinValue;

    private readonly ScrollList _list;
    private readonly SwitchToggle _guardToggle;
    private readonly ActionButton _btnLogs, _btnRules, _btnRefresh;
    private readonly ToolTip _toolTip;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _menuToggle;
    private readonly Icon _appIcon;
    private const int HotkeyId = 0x4743;

    internal MainForm(string[] args, SingleInstance single)
    {
        _args = args;
        _single = single;
        _single.ShowRequested += OnShowExistingRequested;
        _settings = SettingsStore.Load();
        _engine = new SessionEngine(_settings, applySystemTweaks: true);
        _engine.Changed += OnEngineChanged;
        AppPaths.Ensure();

        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = P(VW, VH, VW, VH).Size;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Text = "清场 GameClear";
        DoubleBuffered = true;
        KeyPreview = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        _appIcon = BuildAppIcon();
        Icon = _appIcon;

        _list = new ScrollList { Bounds = P(44, 458 + 46, 952, 193) };
        Controls.Add(_list);

        _guardToggle = new SwitchToggle
        {
            Text = "游戏期间持续屏蔽自动重启",
            Checked = _settings.GuardRespawns,
            Bounds = P(38, 715, 310, 32)
        };
        _guardToggle.CheckedChanged += (_, _) =>
        {
            _settings.GuardRespawns = _guardToggle.Checked;
            SettingsStore.Save(_settings);
            UpdateRowStates();
            UpdateChrome();
            AppLog.Info("Guard respawns = " + _settings.GuardRespawns);
        };
        Controls.Add(_guardToggle);

        _btnLogs = new ActionButton { Caption = "打开日志", Bounds = P(704, 716, 94, 30) };
        _btnRules = new ActionButton { Caption = "清场规则", Bounds = P(808, 716, 94, 30) };
        _btnRefresh = new ActionButton { Caption = "刷新扫描", Bounds = P(912, 716, 96, 30) };
        _btnLogs.Click += (_, _) => OpenLogs();
        _btnRules.Click += (_, _) => ShowRules();
        _btnRefresh.Click += (_, _) => ManualRefresh();
        Controls.Add(_btnLogs);
        Controls.Add(_btnRules);
        Controls.Add(_btnRefresh);

        _toolTip = new ToolTip
        {
            AutoPopDelay = 15000,
            InitialDelay = 350,
            ReshowDelay = 120,
            ShowAlways = true
        };
        try { _toolTip.BackColor = Theme.Hex("#17243A"); _toolTip.ForeColor = Theme.Text; } catch { }

        _menuToggle = new ToolStripMenuItem("一键清场", null, async (_, _) => await HandlePrimaryAsync()) { Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold) };
        var menuOpen = new ToolStripMenuItem("打开清场主界面", null, (_, _) => ShowFromTray()) { Font = new Font("Microsoft YaHei UI", 9.5f) };
        var menuExit = new ToolStripMenuItem("退出", null, async (_, _) => await ExitFromTrayAsync()) { Font = new Font("Microsoft YaHei UI", 9.5f) };
        _menu = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), BackColor = Theme.Hex("#152138"), ForeColor = Theme.Text, ShowImageMargin = false, Padding = new Padding(4) };
        _menu.Items.AddRange([_menuToggle, menuOpen, new ToolStripSeparator(), menuExit]);
        _tray = new NotifyIcon { Icon = _appIcon, Text = "清场 · 待机", Visible = true, ContextMenuStrip = _menu };
        _tray.DoubleClick += (_, _) => ShowFromTray();
        _tray.BalloonTipClicked += (_, _) => ShowFromTray();

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();

        Rescan(false);
        _memory = NativeMethods.ReadMemory();
        _gpu = MetricsService.ReadGpu();
        UpdateRowStates();
        UpdateChrome();
    }

    private static Rectangle P(float x, float y, float w, float h) =>
        new((int)Math.Round(x * Theme.Scale), (int)Math.Round(y * Theme.Scale), (int)Math.Round(w * Theme.Scale), (int)Math.Round(h * Theme.Scale));

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= 0x20000; // CS_DROPSHADOW
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeUi.EnableRoundedCorners(Handle);
        NativeUi.EnableDarkTitleBar(Handle);
        NativeUi.AllowShowMessages(Handle);
        _hotkeyOk = NativeUi.RegisterHotKey(Handle, HotkeyId, NativeUi.ModControl | NativeUi.ModAlt, NativeUi.VkG);
        AppLog.Info(_hotkeyOk ? "Hotkey registered: Ctrl+Alt+G" : "Hotkey Ctrl+Alt+G could not be registered");
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (_hotkeyOk) NativeUi.UnregisterHotKey(Handle, HotkeyId);
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeUi.WmHotkey && m.WParam.ToInt64() == HotkeyId)
        {
            _ = HandlePrimaryAsync();
            return;
        }
        if (NativeUi.ShowExistingMessage != 0 && (uint)m.Msg == NativeUi.ShowExistingMessage)
        {
            ShowFromTray();
            return;
        }
        base.WndProc(ref m);
    }

    private void OnShowExistingRequested()
    {
        try
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(new Action(ShowFromTray));
        }
        catch { }
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _ = RefreshMetricsAsync();
        if (!_startQueued && (_args.Contains("--elevated-start") || _args.Contains("--elevated-restore")))
        {
            _startQueued = true;
            BeginInvoke(async () =>
            {
                if (_args.Contains("--elevated-restore"))
                {
                    if (_engine.PendingRecovery != null) await RestoreCoreAsync(true);
                }
                else
                {
                    await StartSessionCoreAsync();
                }
            });
        }
        else if (_engine.PendingRecovery != null && !_recoveryPromptScheduled)
        {
            _recoveryPromptScheduled = true;
            BeginInvoke(() => PromptRecovery());
        }
    }

    private async Task RefreshMetricsAsync()
    {
        try
        {
            var mem = await Task.Run(NativeMethods.ReadMemory);
            var gpu = await Task.Run(MetricsService.ReadGpu);
            _memory = mem;
            _gpu = gpu;
            Invalidate();
        }
        catch { }
    }

    private void OnTick()
    {
        try
        {
            _memory = NativeMethods.ReadMemory();
            _gpu = MetricsService.ReadGpu();
            UpdateRowStates();
            UpdateTray();
            Invalidate();
        }
        catch (Exception ex)
        {
            AppLog.Error("刷新指标失败", ex);
        }
    }

    // ---------------------------------------------------------------------
    // Scan and selection
    // ---------------------------------------------------------------------
    private void Rescan(bool clearRestoreState)
    {
        try
        {
            _scan = ProcessScanner.Scan(_settings);
            if (clearRestoreState) { _justRestored = false; _lastRestore = null; _restoredIds.Clear(); _notice = ""; }
            BuildRows();
            UpdateRowStates();
        }
        catch (Exception ex)
        {
            AppLog.Error("扫描程序失败", ex);
            _notice = "扫描程序失败：" + ex.Message;
            _noticeIsError = true;
        }
    }

    private void BuildRows()
    {
        var rows = new List<ResourceRow>();
        foreach (var program in _scan.Programs)
        {
            var row = new ResourceRow(program);
            row.ToggleRequested += OnRowToggleRequested;
            string footprint = $"私有提交：{Format.Bytes(program.PrivateBytes)}  ·  工作集：{Format.Bytes(program.WorkingSetBytes)}  ·  {program.ProcessCount} 个进程";
            string text = program.IsKnown
                ? $"{program.DisplayName}  ·  {program.Category}\n{program.Description}\n{footprint}\n{(program.Guard ? "开启后持续屏蔽重启" : "只尝试关闭一次，不持续屏蔽")}"
                : $"{program.DisplayName}  ·  其他后台程序\n进程：{program.ProcessName}.exe\n{footprint}\n未收录程序只关闭一次，不持续屏蔽";
            _toolTip.SetToolTip(row, text);
            rows.Add(row);
        }
        _rows = rows;
        _list.SetRows(rows);
    }

    private void OnRowToggleRequested(ResourceRow row)
    {
        if (_busy || _engine.State != SessionState.Idle || _engine.PendingRecovery != null) return;
        var p = row.Program;
        p.Selected = !p.Selected;
        row.Checked = p.Selected;
        if (p.AutoClean)
        {
            if (p.Selected) _settings.DisabledAutoIds.Remove(p.Id);
            else _settings.DisabledAutoIds.Add(p.Id);
        }
        else
        {
            if (p.Selected) _settings.EnabledOptionalIds.Add(p.Id);
            else _settings.EnabledOptionalIds.Remove(p.Id);
        }
        SettingsStore.Save(_settings);
        _justRestored = false;
        _notice = "";
        _noticeIsError = false;
        UpdateRowStates();
        UpdateChrome();
        Invalidate();
        AppLog.Info($"Selection changed: {p.Id} selected={p.Selected}");
    }

    private void ManualRefresh()
    {
        if (_busy) return;
        if (_engine.State == SessionState.Active)
        {
            _notice = "游戏模式开启期间不重新扫描；请先解除限制。";
            _noticeIsError = false;
            _justRestored = false;
            UpdateChrome();
            Invalidate();
            return;
        }
        Rescan(true);
        _ = RefreshMetricsAsync();
        UpdateChrome();
        Invalidate();
    }

    // ---------------------------------------------------------------------
    // Primary actions
    // ---------------------------------------------------------------------
    private async Task HandlePrimaryAsync()
    {
        if (_busy) return;
        if (_engine.State == SessionState.Active)
        {
            await RestoreCoreAsync(false);
            return;
        }
        if (_engine.State != SessionState.Idle) return;
        if (_engine.PendingRecovery != null)
        {
            PromptRecovery();
            return;
        }
        // Debounce accidental double hotkey/click.
        if ((DateTime.UtcNow - _lastStartRequested).TotalMilliseconds < 500) return;
        _lastStartRequested = DateTime.UtcNow;
        _justRestored = false;
        _notice = "";
        _noticeIsError = false;
        Rescan(false);
        _memory = NativeMethods.ReadMemory();
        _gpu = MetricsService.ReadGpu();
        var selected = _scan.Programs.Where(p => p.Selected).ToList();
        if (selected.Count == 0)
        {
            _notice = "当前没有可清场的程序。可刷新扫描，或在列表中手动勾选其他程序。";
            _noticeIsError = true;
            UpdateChrome();
            Invalidate();
            return;
        }
        string signature = ProcessScanner.Signature(selected);
        if (!string.Equals(signature, _settings.AcknowledgedSignature, StringComparison.Ordinal))
        {
            string lines = string.Join("\n", selected.Select(p =>
            {
                long footprint = p.PrivateBytes > 0 ? p.PrivateBytes : p.WorkingSetBytes;
                return $"  ·  {p.DisplayName}    {Format.Bytes(footprint)}{(p.Guard ? "" : "    [只关一次]")}";
            }));
            string message = $"本次将强制关闭以下 {selected.Count} 个程序（数字为私有提交内存）：\n\n{lines}\n\n未保存的标签页、文档、聊天、AI 任务或模拟器进度可能丢失。标为“只关一次”的服务/覆盖层/模拟器类程序如果自动重启，不会被反复结束。解除后会尝试重新打开普通应用，但不会恢复未保存内容。";
            using var dialog = new DarkDialog("开始前，请确认本次清场", message, "开始清场", "取消");
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            _settings.AcknowledgedSignature = signature;
            SettingsStore.Save(_settings);
        }
        if (!Elevation.IsAdministrator())
        {
            if (!Elevation.RelaunchElevated("--elevated-start"))
            {
                _notice = "需要管理员权限才能开启游戏模式。请在 Windows 提示中选择“是”。";
                _noticeIsError = true;
                UpdateChrome();
                Invalidate();
                return;
            }
            ExitForElevation();
            return;
        }
        await StartSessionCoreAsync();
    }

    private async Task StartSessionCoreAsync()
    {
        if (_busy || _engine.State != SessionState.Idle || _engine.PendingRecovery != null) return;
        var selected = _scan.Programs.Where(p => p.Selected).ToList();
        if (selected.Count == 0) { _notice = "当前没有可清场的程序。"; _noticeIsError = true; Invalidate(); return; }
        _busy = true;
        _busyLabel = "正在清场…";
        _justRestored = false;
        _lastRestore = null;
        _restoredIds.Clear();
        UpdateChrome();
        try
        {
            var result = await Task.Run(() => _engine.Start(selected));
            _lastStart = result;
            _gpuBefore = _engine.Journal?.GpuUsedBefore ?? 0;
            _notice = "";
            _noticeIsError = false;
        }
        catch (Exception ex)
        {
            AppLog.Error("开启游戏会话失败", ex);
            _notice = "清场失败：" + ex.Message;
            _noticeIsError = true;
        }
        finally
        {
            _busy = false;
            _busyLabel = "";
            if (_engine.Journal != null) _gpuBefore = _engine.Journal.GpuUsedBefore;
            UpdateRowStates();
            UpdateChrome();
            UpdateTray();
            await RefreshMetricsAsync();
            if (_engine.State == SessionState.Active && _tray.Visible)
            {
                _tray.BalloonTipTitle = "清场完成，游戏模式已开启";
                _tray.BalloonTipText = $"已关闭 {_engine.Journal?.Programs.Count(p => p.KilledCount > 0) ?? 0} 个程序。玩完后点击“解除限制”或按 Ctrl+Alt+G。";
                _tray.ShowBalloonTip(2500);
            }
        }
    }

    private async Task RestoreCoreAsync(bool recovered)
    {
        if (_busy) return;
        if (!recovered && _engine.State != SessionState.Active) return;
        if (recovered && _engine.PendingRecovery == null) return;
        _busy = true;
        _busyLabel = "正在解除限制…";
        UpdateChrome();
        var idsBefore = recovered && _engine.PendingRecovery != null
            ? _engine.PendingRecovery.Programs.Where(p => p.KilledCount > 0).Select(p => p.Id).ToList()
            : _engine.Journal?.Programs.Where(p => p.KilledCount > 0).Select(p => p.Id).ToList() ?? [];
        try
        {
            RestoreResult result = await Task.Run(() => recovered ? _engine.RestoreRecovered() : _engine.Restore());
            _lastRestore = result;
            _justRestored = true;
            _notice = "";
            _noticeIsError = false;
            _restoredIds.Clear();
            _restoredIds.UnionWith(idsBefore);
            if (_tray.Visible)
            {
                _tray.BalloonTipTitle = "清场已解除，已恢复正常";
                _tray.BalloonTipText = result.FailedToReopen.Count > 0
                    ? $"系统设置已还原；{result.FailedToReopen.Count} 个程序需要你手动打开。"
                    : $"系统设置已还原，已重新打开 {result.Reopened.Count} 个程序。";
                _tray.ShowBalloonTip(2300);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("解除限制失败", ex);
            _notice = "解除限制时出错：" + ex.Message;
            _noticeIsError = true;
            _justRestored = false;
        }
        finally
        {
            _busy = false;
            _busyLabel = "";
            UpdateRowStates();
            UpdateChrome();
            UpdateTray();
            await RefreshMetricsAsync();
        }
    }

    private void PromptRecovery()
    {
        if (_busy || _engine.PendingRecovery == null) return;
        var pending = _engine.PendingRecovery;
        string time = pending.StartedUtc.ToLocalTime().ToString("MM-dd HH:mm");
        string msg = $"上次游戏会话（{time} 开启）没有正常解除，系统可能仍在用当时的游戏设置。\n\n现在恢复原来的电源方案和游戏模式，并尝试重新打开记录在案的 {pending.Programs.Count(p => p.KilledCount > 0 && p.Relaunch)} 个程序吗？";
        using var dialog = new DarkDialog("发现未解除的游戏会话", msg, "立即恢复", "稍后");
        if (dialog.ShowDialog(this) != DialogResult.OK) { UpdateChrome(); return; }
        if (!Elevation.IsAdministrator())
        {
            if (!Elevation.RelaunchElevated("--elevated-restore"))
            {
                _notice = "恢复系统设置需要管理员权限。";
                _noticeIsError = true;
                UpdateChrome();
                Invalidate();
                return;
            }
            ExitForElevation();
            return;
        }
        _ = RestoreCoreAsync(true);
    }

    private void ExitForElevation()
    {
        _exitingForElevation = true;
        _timer.Stop();
        _tray.Visible = false;
        Close();
    }

    private void OnEngineChanged(object? sender, EventArgs e)
    {
        try
        {
            if (!IsHandleCreated || IsDisposed) return;
            BeginInvoke(() =>
            {
                if (IsDisposed) return;
                UpdateRowStates();
                UpdateChrome();
                UpdateTray();
                Invalidate();
            });
        }
        catch { }
    }

    private void UpdateChrome()
    {
        if (_busy)
        {
            _primaryMode = PrimaryVisualMode.Busy;
            _primaryTitle = _busyLabel;
            _primarySubtitle = "请稍候";
        }
        else if (_engine.State == SessionState.Active)
        {
            _primaryMode = PrimaryVisualMode.Active;
            _primaryTitle = "解除限制";
            _primarySubtitle = "恢复设置并重开程序";
        }
        else if (_engine.PendingRecovery != null)
        {
            _primaryMode = PrimaryVisualMode.Active;
            _primaryTitle = "恢复上次会话";
            _primarySubtitle = "还原设置并重开程序";
        }
        else
        {
            _primaryMode = PrimaryVisualMode.Ready;
            _primaryTitle = "一键清场";
            _primarySubtitle = "自动关闭 + 持续屏蔽";
        }
        _guardToggle.Enabled = !_busy && _engine.State == SessionState.Idle && _engine.PendingRecovery == null;
        _guardToggle.Checked = _settings.GuardRespawns;
        _btnRefresh.Enabled = !_busy;
        _btnRules.Enabled = true;
        _btnLogs.Enabled = true;
        _guardToggle.Invalidate();
        Invalidate(P(690, 110, 344, 180));
    }

    private void UpdateRowStates()
    {
        bool active = _engine.State == SessionState.Active && _engine.Journal != null;
        bool canToggle = !_busy && _engine.State == SessionState.Idle && _engine.PendingRecovery == null;
        foreach (var row in _rows)
        {
            var p = row.Program;
            row.ToggleAllowed = canToggle;
            row.Checked = p.Selected;
            if (active)
            {
                var entry = _engine.Journal!.Programs.FirstOrDefault(x => string.Equals(x.Id, p.Id, StringComparison.OrdinalIgnoreCase));
                if (entry == null)
                    row.SetRuntime(p.Selected ? "等待清场" : "保留", p.Selected ? Theme.Active : Theme.Subtle);
                else if (entry.KilledCount <= 0)
                    row.SetRuntime("当前未运行", Theme.Subtle);
                else if (entry.GuardSuppressed)
                    row.SetRuntime("自动重启 · 已放行", Theme.Active);
                else if (entry.Guard && _settings.GuardRespawns)
                    row.SetRuntime("屏蔽中", Theme.Active);
                else
                    row.SetRuntime("已关闭", Theme.Active);
            }
            else if (_engine.State == SessionState.Restoring || _busy) row.SetRuntime(p.Selected ? "处理中" : "保留", p.Selected ? Theme.Active : Theme.Subtle);
            else if (_justRestored && _restoredIds.Contains(p.Id)) row.SetRuntime("已解除", Theme.Accent);
            else if (_engine.PendingRecovery != null) row.SetRuntime(p.Selected ? "待恢复" : "保留", p.Selected ? Theme.Active : Theme.Subtle);
            else row.SetRuntime(p.Selected ? "将清场" : "保留", p.Selected ? Theme.Accent : Theme.Subtle);
        }
    }

    // ---------------------------------------------------------------------
    // Tray, hotkeys, window buttons
    // ---------------------------------------------------------------------
    private void UpdateTray()
    {
        try
        {
            if (_busy)
            {
                _tray.Text = "清场 · " + _busyLabel;
                _menuToggle.Text = _busyLabel;
            }
            else if (_engine.State == SessionState.Active && _engine.Journal != null)
            {
                TimeSpan elapsed = DateTime.UtcNow - _engine.Journal.StartedUtc;
                string text = elapsed.TotalHours >= 1 ? $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}" : $"{elapsed.Minutes:00}:{elapsed.Seconds:00}";
                _tray.Text = TruncateTray($"清场 · 已开启 {text}");
                _menuToggle.Text = "解除限制 · 恢复正常";
            }
            else if (_engine.PendingRecovery != null)
            {
                _tray.Text = "清场 · 等待恢复上次会话";
                _menuToggle.Text = "恢复上次会话";
            }
            else
            {
                _tray.Text = "清场 · 待机";
                _menuToggle.Text = "一键清场";
            }
        }
        catch { }
    }

    private static string TruncateTray(string text) => text.Length <= 63 ? text : text[..63];

    /// <summary>
    /// Keep the normal taskbar button visible so the app can always be found
    /// again. The tray icon stays as a second quick-access route.
    /// </summary>
    private void MinimizeToTaskbar(bool showBackgroundHint)
    {
        if (!Visible) Show();
        ShowInTaskbar = true;
        WindowState = FormWindowState.Minimized;
        if (showBackgroundHint && _engine.State == SessionState.Active && !_settings.MinimizeToTrayHintShown)
        {
            _settings.MinimizeToTrayHintShown = true;
            SettingsStore.Save(_settings);
            _tray.ShowBalloonTip(2800, "清场已最小化到任务栏，游戏模式仍在运行", "点击任务栏上的清场图标、再次启动清场、双击托盘图标或按 Ctrl+Alt+G 都能找回并解除限制。", ToolTipIcon.Info);
        }
    }

    private void ShowFromTray()
    {
        if (IsDisposed) return;
        ShowInTaskbar = true;
        if (!Visible) Show();
        WindowState = FormWindowState.Normal;
        Show();
        BringToFront();
        Activate();
        TopMost = true;
        TopMost = false;
        NativeUi.SetForegroundWindow(Handle);
        if (!Focused) NativeUi.FlashTaskbar(Handle);
        Invalidate();
    }

    private async Task ExitFromTrayAsync()
    {
        if (_busy) return;
        if (_engine.State == SessionState.Active)
        {
            await RestoreCoreAsync(false);
            if (_engine.State != SessionState.Idle) return;
        }
        _reallyExit = true;
        _timer.Stop();
        _tray.Visible = false;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_reallyExit || _exitingForElevation)
        {
            _timer.Stop();
            _tray.Visible = false;
            base.OnFormClosing(e);
            return;
        }
        if (_busy) { e.Cancel = true; return; }
        if (_engine.State == SessionState.Active)
        {
            e.Cancel = true;
            MinimizeToTaskbar(true);
            return;
        }
        _reallyExit = true;
        _timer.Stop();
        _tray.Visible = false;
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _single.ShowRequested -= OnShowExistingRequested;
        _timer.Dispose();
        _tray.Dispose();
        _menu.Dispose();
        _engine.Dispose();
        _toolTip.Dispose();
        _appIcon.Dispose();
        base.OnFormClosed(e);
    }

    private void OpenLogs()
    {
        try
        {
            AppPaths.Ensure();
            Process.Start(new ProcessStartInfo("explorer.exe", AppPaths.LogDirectory) { UseShellExecute = true });
        }
        catch (Exception ex) { AppLog.Error("打开日志目录失败", ex); }
    }

    private void ShowRules()
    {
        string msg =
            "默认自动清场\n" +
            "浏览器、抖音、音乐/视频、聊天软件、网盘下载器、动态壁纸等。v0.2 还会默认选中本机真正的资源大户：安卓模拟器（约 2GB 专用显存、约 7GB 提交内存）、WorkBuddy（约 2.5GB 私有提交）和 DeepSeek Harness（约 1GB 物理内存）。关闭它们会结束模拟器或中断 AI 任务，首次确认可取消或点击取消勾选。\n\n" +
            "只关闭一次，绝不反复结束\n" +
            "OBS、雷电/Docker、远程控制、NVIDIA 覆盖层等由系统服务、守护进程或其他软件自动拉起的程序，只尝试关闭一次。\n\n" +
            "自动熔断\n" +
            "即使普通程序在本次会话中异常自动重启，守卫最多再关闭两次就会放行并标记“自动重启 · 已放行”，不会无限杀进程、拖高 CPU 或让鼠标转圈。\n\n" +
            "永久保留（不会自动关闭）\n" +
            "Windows 核心与桌面、Defender、反作弊、游戏本体与启动器、显卡/音频/网络/输入驱动、OEM 控制中心与 GCU 服务、触摸键盘、WindowsApps 应用、WPS 与 Visual Studio 等工作软件。\n\n" +
            "解除限制时\n" +
            "还原电源方案与游戏模式，并重新打开记录在案的普通应用。不自动重开的程序会在结果中说明；强制关闭不会恢复未保存内容。";
        using var dialog = new DarkDialog("清场规则与安全边界", msg, "明白了");
        dialog.ShowDialog(this);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        float x = e.X / Theme.Scale, y = e.Y / Theme.Scale;
        bool hc = CloseRect.Contains(x, y), hm = MinRect.Contains(x, y);
        if (hc != _hoverClose || hm != _hoverMin) { _hoverClose = hc; _hoverMin = hm; Invalidate(P(910, 0, 130, 64)); }
        bool hp = PrimaryHitRect.Contains(x, y);
        if (hp != _hoverPrimary)
        {
            _hoverPrimary = hp;
            Invalidate(P(686, 108, 352, 180));
        }
        Cursor = (hc || hm || hp) ? Cursors.Hand : Cursors.Default;
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (_hoverClose || _hoverMin) { _hoverClose = _hoverMin = false; Invalidate(P(910, 0, 130, 64)); }
        if (_hoverPrimary) { _hoverPrimary = false; Invalidate(P(686, 108, 352, 180)); }
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            float x = e.X / Theme.Scale, y = e.Y / Theme.Scale;
            if (CloseRect.Contains(x, y)) { Close(); return; }
            if (MinRect.Contains(x, y)) { MinimizeToTaskbar(true); return; }
            if (PrimaryHitRect.Contains(x, y))
            {
                _ = HandlePrimaryAsync();
                return;
            }
            if (y < 64) NativeUi.BeginWindowDrag(Handle);
        }
        base.OnMouseDown(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && !_busy && ActiveControl is not ActionButton && ActiveControl is not SwitchToggle)
        {
            _ = HandlePrimaryAsync();
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    // ---------------------------------------------------------------------
    // Painting
    // ---------------------------------------------------------------------
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(Theme.Bg);
        Theme.Prepare(g);
        using (var bg = new LinearGradientBrush(Theme.R(0, 0, VW, VH), Theme.Hex("#0B1323"), Theme.Hex("#070C17"), 90f))
            g.FillRectangle(bg, Theme.R(0, 0, VW, VH));
        PaintTitleBar(g);
        PaintHero(g);
        PaintMetrics(g);
        PaintListChrome(g);
        PaintFooter(g);
        DrawWindowButtons(g);
    }

    private void PaintTitleBar(Graphics g)
    {
        var logo = Theme.R(32, 16, 32, 32);
        using (var grad = new LinearGradientBrush(logo, Theme.Hex("#6BFFD0"), Theme.Hex("#19C8D8"), 45f))
        using (var path = Theme.Round(logo, 10))
            g.FillPath(grad, path);
        using (var bolt = new SolidBrush(Theme.Hex("#06201B")))
        {
            g.FillPolygon(bolt, new[]
            {
                new PointF(52.5f, 19.5f), new PointF(38.8f, 34.2f), new PointF(46.7f, 34.2f),
                new PointF(43.8f, 44.5f), new PointF(57.4f, 29.3f), new PointF(49.3f, 29.3f)
            });
        }
        Theme.DrawText(g, "清场", Theme.Titlebar, Theme.Text, Theme.R(74, 10, 110, 28), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, "G A M E C L E A R", Theme.Tiny, Theme.Muted, Theme.R(75, 36, 180, 14), StringAlignment.Near, StringAlignment.Center, false, false);

        bool active = _engine.State == SessionState.Active;
        bool pending = _engine.PendingRecovery != null;
        string status;
        Color fg, dot, bg, border;
        if (_busy) { status = "正在处理"; fg = Theme.AccentBlue; dot = fg; bg = Theme.A(fg, 22); border = Theme.A(fg, 60); }
        else if (active) { status = "游戏模式已开启"; fg = Theme.Active; dot = fg; bg = Theme.A(fg, 24); border = Theme.A(fg, 72); }
        else if (pending) { status = "上次会话待恢复"; fg = Theme.Active; dot = fg; bg = Theme.A(fg, 24); border = Theme.A(fg, 72); }
        else { status = "待机 · 随时开玩"; fg = Theme.Muted; dot = Theme.Hex("#6C819E"); bg = Theme.Hex("#111C2F"); border = Theme.Hex("#253753"); }
        var pill = Theme.R(748, 17, 162, 30);
        Theme.FillRound(g, bg, pill, 15);
        Theme.StrokeRound(g, border, RectangleF.Inflate(pill, -0.5f, -0.5f), 15, 1f);
        using (var dotBrush = new SolidBrush(dot)) g.FillEllipse(dotBrush, pill.X + 14, pill.Y + 11.3f, 7.2f, 7.2f);
        Theme.DrawText(g, status, Theme.HeaderSmall, fg, Theme.R(pill.X + 28, pill.Y - 0.5f, pill.Width - 36, pill.Height), StringAlignment.Near, StringAlignment.Center, false, false);

        // Faint separator.
        using var sep = new Pen(Theme.A(Theme.Hex("#314562"), 80), 1f);
        g.DrawLine(sep, 32, 63.5f, VW - 32, 63.5f);
    }

    private void DrawWindowButtons(Graphics g)
    {
        if (_hoverMin)
        {
            using var b = new SolidBrush(Theme.Hex("#1A2A43"));
            g.FillRectangle(b, MinRect.X + 6, 10, MinRect.Width - 12, 44);
        }
        if (_hoverClose)
        {
            Theme.FillRound(g, Theme.Hex("#D94B59"), Theme.R(CloseRect.X + 6, 10, CloseRect.Width - 12, 44), 10);
        }
        Color ic = _hoverClose ? Color.White : Theme.Muted;
        using var pen = new Pen(ic, 1.55f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(pen, 951, 32, 961, 32);
        g.DrawLine(pen, 1005.5f, 25.5f, 1018.5f, 38.5f);
        g.DrawLine(pen, 1018.5f, 25.5f, 1005.5f, 38.5f);
    }

    private void PaintHero(Graphics g)
    {
        var state = _engine.State;
        bool active = state == SessionState.Active;
        bool pending = _engine.PendingRecovery != null && state == SessionState.Idle;
        Color accent = active || pending || _busy && state == SessionState.Restoring ? Theme.Active : Theme.Accent;
        Color c1 = active ? Theme.Hex("#1D2232") : Theme.Hex("#122039");
        Color c2 = active ? Theme.Hex("#141826") : Theme.Hex("#0D182A");
        Theme.FillRound(g, Theme.A(Color.Black, 70), Theme.R(HeroRect.X + 2, HeroRect.Y + 4, HeroRect.Width, HeroRect.Height), 29);
        using (var path = Theme.Round(HeroRect, 29))
        using (var brush = new LinearGradientBrush(HeroRect, c1, c2, 12f))
            g.FillPath(brush, path);
        Theme.StrokeRound(g, active ? Theme.A(Theme.Active, 68) : Theme.Hex("#223652"), RectangleF.Inflate(HeroRect, -0.5f, -0.5f), 29, 1.05f);

        // Soft decorative light behind the action button.
        using (var halo = new SolidBrush(Theme.A(accent, 11))) g.FillEllipse(halo, 724, 104, 338, 190);
        using (var halo2 = new SolidBrush(Theme.A(accent, 9))) g.FillEllipse(halo2, 790, 117, 208, 162);
        using (var ring = new Pen(Theme.A(accent, 19), 1.1f))
        {
            g.DrawEllipse(ring, 737, 112, 278, 174);
            g.DrawEllipse(ring, 687, 86, 364, 226);
        }
        // Tiny decorative dots on the far right.
        using (var dotBrush = new SolidBrush(Theme.A(accent, 80)))
        {
            g.FillEllipse(dotBrush, 963, 97, 4, 4);
            g.FillEllipse(dotBrush, 978, 111, 2.5f, 2.5f);
            g.FillEllipse(dotBrush, 954, 116, 2.2f, 2.2f);
        }

        Theme.DrawText(g, "GAME SESSION   /   游戏独占会话", Theme.HeroEyebrow, accent, Theme.R(64, 100, 580, 20), StringAlignment.Near, StringAlignment.Center, false, false);
        string title, desc, small;
        Color smallColor = Theme.Muted;
        if (_busy)
        {
            bool restoring = state == SessionState.Restoring || _busyLabel.Contains("解除");
            title = restoring ? "正在解除限制…" : "正在清场…";
            desc = restoring ? "还原系统设置，并把被关闭的程序重新打开。" : "关闭已选程序，把内存和显存留给游戏。";
            small = "清场期间请稍候，不要重复点击。";
            smallColor = accent;
        }
        else if (active && _engine.Journal != null)
        {
            int closed = _engine.Journal.Programs.Count(p => p.KilledCount > 0);
            title = "游戏模式已开启";
            desc = $"已关闭 {closed} 个程序，后台资源已让给游戏。";
            var elapsed = DateTime.UtcNow - _engine.Journal.StartedUtc;
            string time = elapsed.TotalHours >= 1 ? $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}" : $"{elapsed.Minutes:00}:{elapsed.Seconds:00}";
            var guardedPrograms = _engine.Journal.Programs.Where(p => p.Guard && _settings.GuardRespawns).ToList();
            int suppressed = guardedPrograms.Count(p => p.GuardSuppressed);
            if (guardedPrograms.Count == 0)
                small = $"已运行 {time}   ·   本次只关闭一次，不持续屏蔽";
            else if (suppressed > 0)
                small = $"已运行 {time}   ·   已再次关闭 {_engine.Journal.BlockedRespawns} 次   ·   {suppressed} 个自动重启项已放行";
            else
                small = $"已运行 {time}   ·   持续屏蔽中，已再次关闭 {_engine.Journal.BlockedRespawns} 次";
            smallColor = suppressed > 0 ? Theme.Active : accent;
        }
        else if (pending && _engine.PendingRecovery != null)
        {
            title = "上次会话还没解除";
            desc = "系统仍可能停留在上次的游戏设置，被关闭的程序也还没有重新打开。";
            small = "点击右侧按钮，立即还原设置并恢复程序。";
            smallColor = accent;
        }
        else if (_justRestored && _lastRestore != null)
        {
            title = "已恢复正常";
            bool hadProblems = _lastRestore.Error != null || !_lastRestore.SettingsRestored || _lastRestore.FailedToReopen.Count > 0;
            if (_lastRestore.Error != null)
            {
                desc = "系统设置已还原，但重开程序时出现异常。";
                small = _lastRestore.Error;
            }
            else if (!_lastRestore.SettingsRestored)
            {
                desc = "程序恢复流程已完成，但部分系统设置未能还原。";
                small = string.Join("；", _lastRestore.Notes.Take(2));
            }
            else if (_lastRestore.FailedToReopen.Count > 0)
            {
                desc = $"系统设置已还原，重新打开了 {_lastRestore.Reopened.Count} 个程序。";
                small = $"{_lastRestore.FailedToReopen.Count} 个程序需要手动打开：{string.Join("、", _lastRestore.FailedToReopen)}";
            }
            else
            {
                desc = _lastRestore.Reopened.Count > 0
                    ? $"系统设置已还原，重新打开了 {_lastRestore.Reopened.Count} 个程序。"
                    : "系统设置已还原，所有限制都已解除。";
                small = $"已恢复：{string.Join("、", _lastRestore.Notes.Take(3))}";
            }
            smallColor = hadProblems ? Theme.Danger : Theme.Accent;
        }
        else
        {
            int selected = _scan.Programs.Count(p => p.Selected);
            title = "把性能，全部留给游戏。";
            desc = "一键清场：无关后台自动关闭，并在本次游戏期间持续屏蔽。";
            if (!string.IsNullOrEmpty(_notice))
            {
                small = _notice;
                smallColor = _noticeIsError ? Theme.Danger : Theme.Accent;
            }
            else
            {
                small = selected > 0
                    ? $"已自动选中 {selected} 个程序   ·   私有提交 {Format.Bytes(_scan.SelectedPrivateMemory)}   ·   工作集 {Format.Bytes(_scan.SelectedMemory)}"
                    : "当前没有可清场的程序，点击右下角“刷新扫描”再试。";
                smallColor = selected > 0 ? Theme.Accent : Theme.Muted;
            }
        }
        Theme.DrawText(g, title, Theme.HeroTitle, Theme.Text, Theme.R(64, 124, 630, 55), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, desc, Theme.HeroDesc, Theme.TextSoft, Theme.R(65, 183, 620, 28), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, small, Theme.HeroSmall, smallColor, Theme.R(65, 216, 636, 24), StringAlignment.Near, StringAlignment.Center, false, true);
        Theme.DrawText(g, "只清非游戏程序 · 系统关键进程、驱动与反作弊默认保护", Theme.HeroSmall, Theme.Hex("#6E83A3"), Theme.R(65, 270, 620, 20), StringAlignment.Near, StringAlignment.Center, false, false);
        PaintPrimaryButton(g);
    }

    private void PaintPrimaryButton(Graphics g)
    {
        var box = PrimaryBox;
        Color c1, c2, text, glowColor;
        if (_primaryMode == PrimaryVisualMode.Active)
        {
            c1 = _hoverPrimary ? Theme.Hex("#FFC56E") : Theme.Active;
            c2 = _hoverPrimary ? Theme.Hex("#FF9470") : Theme.ActiveHot;
            text = Theme.Hex("#241407");
            glowColor = Theme.ActiveHot;
        }
        else if (_primaryMode == PrimaryVisualMode.Busy)
        {
            c1 = Theme.Hex("#34445E");
            c2 = Theme.Hex("#2A3950");
            text = Theme.Hex("#D5E0F2");
            glowColor = Theme.AccentBlue;
        }
        else
        {
            c1 = _hoverPrimary ? Theme.Hex("#64F4BA") : Theme.Accent;
            c2 = _hoverPrimary ? Theme.Hex("#27E1DB") : Theme.AccentTeal;
            text = Theme.Hex("#06201B");
            glowColor = Theme.Accent;
        }
        if (_primaryMode != PrimaryVisualMode.Busy) Theme.Glow(g, glowColor, box, 35, 5);
        if (_hoverPrimary && _primaryMode != PrimaryVisualMode.Busy) box = RectangleF.Inflate(box, 1.5f, 1.5f);
        using (var path = Theme.Round(box, 35))
        using (var brush = new LinearGradientBrush(box, c1, c2, 18f))
        {
            brush.WrapMode = WrapMode.TileFlipXY;
            g.FillPath(brush, path);
        }
        using (var edge = new Pen(Theme.A(Color.White, _primaryMode == PrimaryVisualMode.Busy ? 18 : 76), 1f))
        using (var inner = Theme.Round(RectangleF.Inflate(box, -1.2f, -1.2f), 34))
            g.DrawPath(edge, inner);
        Theme.DrawText(g, _primaryTitle, Theme.ButtonTitle, text, Theme.R(box.X, box.Y + 17, box.Width, 38), StringAlignment.Center, StringAlignment.Center, false, false);
        Theme.DrawText(g, _primarySubtitle, Theme.ButtonSub, Theme.A(text, 185), Theme.R(box.X + 8, box.Y + 63, box.Width - 16, 24), StringAlignment.Center, StringAlignment.Center, false, false);
    }

    private void PaintMetrics(Graphics g)
    {
        float gap = 16f;
        float w = (HeroRect.Width - gap * 2) / 3f;
        float y = 338f, h = 104f;
        double totalGb = _memory.TotalBytes / 1073741824.0;
        double availGb = _memory.AvailableBytes / 1073741824.0;
        float memFrac = totalGb > 0 ? (float)Math.Clamp((totalGb - availGb) / totalGb, 0, 1) : 0;
        Color memColor = memFrac > 0.88 ? Theme.Danger : memFrac > 0.72 ? Theme.Active : Theme.AccentBlue;
        string memSub = _memory.TotalBytes > 0 ? $"物理内存 {totalGb:0.0} GB" : "正在读取…";
        PaintMetricCard(g, 32, y, w, h, "可用内存", $"{availGb:0.0} GB", memSub, memFrac, memColor);

        string gpuValue, gpuSub;
        float gpuFrac = 0;
        Color gpuColor = Theme.Gpu;
        if (_gpu.Available)
        {
            double used = _gpu.UsedMb / 1024.0, total = _gpu.TotalMb / 1024.0;
            gpuValue = $"{used:0.0} / {total:0.0} GB";
            gpuFrac = total > 0 ? (float)Math.Clamp(used / total, 0, 1) : 0;
            gpuColor = gpuFrac > 0.86 ? Theme.Active : Theme.Gpu;
            bool active = _engine.State == SessionState.Active;
            if (active && _gpuBefore > 0)
            {
                double freed = _gpuBefore - _gpu.UsedMb;
                gpuSub = freed > 60 ? $"较清场前已少占 {freed / 1024.0:0.0} GB" : $"空闲 {_gpu.FreeMb / 1024.0:0.0} GB  ·  GPU {_gpu.Utilization:0}%";
            }
            else gpuSub = $"空闲 {_gpu.FreeMb / 1024.0:0.0} GB  ·  GPU {_gpu.Utilization:0}%";
        }
        else { gpuValue = "未检测到"; gpuSub = "需要 NVIDIA 显卡驱动"; }
        PaintMetricCard(g, 32 + w + gap, y, w, h, "专用显存占用", gpuValue, gpuSub, gpuFrac, gpuColor);

        string thirdValue, thirdSub;
        float thirdFrac;
        Color thirdColor;
        if (_engine.State == SessionState.Active && _engine.Journal != null)
        {
            int closed = _engine.Journal.Programs.Count(p => p.KilledCount > 0);
            int processes = _engine.Journal.Programs.Sum(p => p.KilledCount);
            thirdValue = $"{closed} 个程序";
            int suppressedNow = _engine.Journal.Programs.Count(p => p.GuardSuppressed);
            thirdSub = suppressedNow > 0
                ? $"再次关闭 {_engine.Journal.BlockedRespawns} 次  ·  {suppressedNow} 个自动重启已放行"
                : $"结束 {processes} 个进程  ·  再次关闭 {_engine.Journal.BlockedRespawns} 次";
            thirdFrac = _scan.Programs.Count > 0 ? Math.Clamp(closed / (float)_scan.Programs.Count, 0, 1) : 1;
            thirdColor = Theme.Active;
        }
        else if (_engine.State == SessionState.Restoring || _busy && _busyLabel.Contains("解除"))
        {
            thirdValue = "恢复中…";
            thirdSub = "正在还原设置并重开程序";
            thirdFrac = 0;
            thirdColor = Theme.Active;
        }
        else if (_justRestored && _lastRestore != null)
        {
            thirdValue = $"{_lastRestore.Reopened.Count} 个已重开";
            thirdSub = _lastRestore.FailedToReopen.Count > 0 ? $"{_lastRestore.FailedToReopen.Count} 个需要手动打开" : "系统限制已解除";
            thirdFrac = 1;
            thirdColor = Theme.Accent;
        }
        else
        {
            thirdValue = $"{_scan.SelectedCount} 个已选";
            thirdSub = _scan.SelectedMemory > 0 ? $"私有提交 {Format.Bytes(_scan.SelectedPrivateMemory)}  ·  工作集 {Format.Bytes(_scan.SelectedMemory)}" : "勾选后将在这里显示清场结果";
            thirdFrac = (float)Math.Clamp(_scan.SelectedPrivateMemory / (12.0 * 1024 * 1024 * 1024), 0, 1);
            thirdColor = Theme.Accent;
        }
        PaintMetricCard(g, 32 + (w + gap) * 2, y, w, h, _justRestored && _engine.State == SessionState.Idle ? "上次解除" : "本次清场", thirdValue, thirdSub, thirdFrac, thirdColor);
    }

    private static void PaintMetricCard(Graphics g, float x, float y, float w, float h, string label, string value, string sub, float progress, Color accent)
    {
        var rect = Theme.R(x, y, w, h);
        Theme.FillRound(g, Theme.Card, rect, 19);
        Theme.StrokeRound(g, Theme.CardBorder, RectangleF.Inflate(rect, -0.5f, -0.5f), 19, 1f);
        Theme.FillRound(g, Theme.A(accent, 240), Theme.R(x + 20, y + 17, 3, 15), 1.5f);
        Theme.DrawText(g, label, Theme.MetricLabel, Theme.Muted, Theme.R(x + 30, y + 11, w - 50, 24), StringAlignment.Near, StringAlignment.Center);
        Theme.DrawText(g, value, Theme.MetricValue, Theme.Text, Theme.R(x + 20, y + 33, w - 40, 38), StringAlignment.Near, StringAlignment.Center, false, true);
        Theme.DrawText(g, sub, Theme.MetricSub, Theme.Subtle, Theme.R(x + 20, y + 68, w - 40, 18), StringAlignment.Near, StringAlignment.Center, false, true);
        var track = Theme.R(x + 20, y + h - 14, w - 40, 4);
        Theme.FillRound(g, Theme.Track, track, 2);
        if (progress > 0.005f)
        {
            float fillW = Math.Max(6, track.Width * (float)Math.Clamp(progress, 0, 1));
            Theme.FillRound(g, accent, Theme.R(track.X, track.Y, fillW, track.Height), 2);
        }
    }

    private void PaintListChrome(Graphics g)
    {
        Theme.FillRound(g, Theme.Card, ListRect, 19);
        Theme.StrokeRound(g, Theme.CardBorder, RectangleF.Inflate(ListRect, -0.5f, -0.5f), 19, 1f);
        Theme.FillRound(g, Theme.Accent, Theme.R(ListRect.X + 24, ListRect.Y + 17, 3, 15), 1.5f);
        Theme.DrawText(g, "自动清场清单", Theme.Section, Theme.Text, Theme.R(ListRect.X + 35, ListRect.Y + 9, 160, 28), StringAlignment.Near, StringAlignment.Center, false, false);
        int selected = _scan.Programs.Count(p => p.Selected);
        string badge = _engine.State == SessionState.Active ? $"已启用 {selected}" : $"已选 {selected} / {_scan.Programs.Count}";
        var badgeRect = Theme.R(ListRect.X + 166, ListRect.Y + 13, selected >= 10 ? 105 : 94, 22);
        Theme.FillRound(g, _engine.State == SessionState.Active ? Theme.A(Theme.Active, 28) : Theme.A(Theme.Accent, 24), badgeRect, 11);
        Theme.DrawText(g, badge, Theme.RowMini, _engine.State == SessionState.Active ? Theme.Active : Theme.Accent, badgeRect, StringAlignment.Center, StringAlignment.Center, false, false);
        Theme.DrawText(g, "点击程序行可保留或加入清场", Theme.MetricSub, Theme.Subtle, Theme.R(ListRect.Right - 274, ListRect.Y + 10, 250, 26), StringAlignment.Far, StringAlignment.Center, false, false);

        Color hc = Theme.Hex("#7288A9");
        float baseY = ListRect.Y + 33, hh = 15;
        float rowX = 44;
        Theme.DrawText(g, "程序", Theme.RowMini, hc, Theme.R(rowX + 89, baseY, 280, hh), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, "私有提交", Theme.RowMini, hc, Theme.R(rowX + 386, baseY, 110, hh), StringAlignment.Far, StringAlignment.Center, false, false);
        Theme.DrawText(g, "类型", Theme.RowMini, hc, Theme.R(rowX + 522, baseY, 120, hh), StringAlignment.Near, StringAlignment.Center, false, false);
        float statusRight = rowX + (952 - 15) - 18;
        Theme.DrawText(g, "本次动作", Theme.RowMini, hc, Theme.R(statusRight - 130, baseY, 130, hh), StringAlignment.Far, StringAlignment.Center, false, false);
    }

    private void PaintFooter(Graphics g)
    {
        Theme.DrawText(g, _hotkeyOk ? "Ctrl + Alt + G   随时解除" : "全局快捷键未注册 · 可用托盘解除", Theme.Link, _hotkeyOk ? Theme.Hex("#7F96B8") : Theme.Danger, Theme.R(356, 715, 316, 32), StringAlignment.Far, StringAlignment.Center, false, false);
    }

    // ---------------------------------------------------------------------
    // Small runtime icon + tray menu colors
    // ---------------------------------------------------------------------
    private static Icon BuildAppIcon()
    {
        using var bmp = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            var rect = new RectangleF(2, 2, 60, 60);
            using var grad = new LinearGradientBrush(rect, Theme.Hex("#6BFFD0"), Theme.Hex("#16BDD6"), 45f);
            using var path = Theme.Round(rect, 18);
            g.FillPath(grad, path);
            using var bolt = new SolidBrush(Theme.Hex("#06201B"));
            g.FillPolygon(bolt, new[]
            {
                new PointF(39f, 9f), new PointF(14f, 36f), new PointF(29f, 36f),
                new PointF(24f, 55f), new PointF(51f, 26f), new PointF(35f, 26f)
            });
        }
        IntPtr h = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(h);
            return (Icon)temp.Clone();
        }
        finally { NativeUi.DestroyIcon(h); }
    }

    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        internal DarkMenuRenderer() : base(new DarkColors()) { RoundedEdges = false; }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var rect = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
            using var b = new SolidBrush(e.Item.Selected ? Theme.Hex("#213552") : Theme.Hex("#152138"));
            e.Graphics.FillRectangle(b, rect);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(Theme.Hex("#2A3D5A"), 1);
            e.Graphics.DrawLine(pen, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2);
        }
        private sealed class DarkColors : ProfessionalColorTable
        {
            public override Color MenuBorder => Theme.Hex("#2A3D5A");
            public override Color MenuItemBorder => Color.Transparent;
            public override Color ToolStripDropDownBackground => Theme.Hex("#152138");
            public override Color ImageMarginGradientBegin => Theme.Hex("#152138");
            public override Color ImageMarginGradientMiddle => Theme.Hex("#152138");
            public override Color ImageMarginGradientEnd => Theme.Hex("#152138");
        }
    }
}
