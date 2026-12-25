using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json;
using GameClear.Core;

namespace GameClear.App;

/// <summary>v0.4.2 dashboard shell: fixed teal sidebar + responsive live information area.</summary>
internal sealed class MainFormV4 : Form
{
    private enum Page { Dashboard = 0, Programs = 1, History = 2, Rules = 3, Settings = 4 }

    private const float ExpandedSidebarW = 236f, CollapsedSidebarW = 76f;
    private const float TopY = 94f, TopH = 190f, MidY = 302f, MidH = 152f, BottomH = 296f;
    private const float MetricCardH = 144f, MetricGapX = 16f, MetricGapY = 12f;
    private const float TopGap = 16f, MinVirtualWidth = 1060f, MinVirtualHeight = 740f, MaxVirtualWidth = 1400f;
    private float SidebarW => _settings.SidebarCollapsed ? CollapsedSidebarW : ExpandedSidebarW;
    private float VW => ClientSize.Width / Theme.Scale;
    private float VH => ClientSize.Height / Theme.Scale;
    private float MainW => Math.Clamp(VW - SidebarW - 64f, 700f, Math.Min(MaxVirtualWidth, VW - SidebarW - 32f));
    private float MainX => SidebarW + (VW - SidebarW - MainW) / 2f;
    private float MainRight => MainX + MainW;
    private float BottomY => DashboardTelemetryRows <= 0 ? MidY : MidY + DashboardTelemetryRows * (MetricCardH + MetricGapY) - MetricGapY + TopGap;
    private float PageBottom => VH - 32f;
    private float TopLeftW => Math.Clamp(MainW * 0.48f, 340f, 600f);
    private float TopRightX => MainX + TopLeftW + TopGap;
    private float TopRightW => MainW - TopLeftW - TopGap;
    private float SummaryW => Math.Clamp(MainW * 0.493f, 350f, 700f);
    private float HardwareX => MainX + SummaryW + TopGap;
    private float HardwareW => MainW - SummaryW - TopGap;
    private RectangleF CloseRect => Theme.R(VW - 60, 10, 44, 40);
    private RectangleF MaxRect => Theme.R(VW - 104, 10, 44, 40);
    private RectangleF MinRect => Theme.R(VW - 148, 10, 44, 40);
    private RectangleF SettingsNavRect => Theme.R(_settings.SidebarCollapsed ? 12 : 14, VH - 84, _settings.SidebarCollapsed ? 52 : 208, 44);
    private RectangleF SidebarToggleRect => _settings.SidebarCollapsed ? Theme.R(44, 23, 28, 28) : Theme.R(SidebarW - 40, 23, 28, 28);
    private RectangleF ActionRect => Theme.R(MainX + 24, TopY + 132, 188, 42);
    private RectangleF GuardOptionRect(bool sustained)
    {
        const float gap = 10f;
        float w = (TopRightW - 48f - gap) / 2f;
        return new RectangleF(TopRightX + 24f + (sustained ? w + gap : 0f), TopY + 48f, w, 112f);
    }
    private RectangleF ViewAllRect => Theme.R(MainX + SummaryW - 128, BottomY + 15, 104, 30);
    private RectangleF RefreshRect => Theme.R(MainRight - 122, 98, 98, 34);
    private RectangleF SelectAllRect => Theme.R(MainRight - 250, 98, 118, 34);
    private RectangleF CustomizeModulesRect => Theme.R(VW - 280, 30, 124, 36);
    private RectangleF HistoryLogsRect => Theme.R(MainRight - 334, 108, 146, 38);
    private RectangleF HistoryDataRect => Theme.R(MainRight - 176, 108, 150, 38);
    private RectangleF SettingsLogsRect => Theme.R(MainX + 36, 572, 170, 42);
    private RectangleF SettingsDataRect => Theme.R(MainX + 222, 572, 170, 42);
    private RectangleF SettingsUpdateRect => Theme.R(MainX + 408, 572, 152, 42);
    private RectangleF SettingsThemeRect => Theme.R(MainX + 576, 572, 152, 42);

    private static ThemePalette Pal => Theme.P;
    private static Color BgA => Pal.BgTop;
    private static Color BgB => Pal.BgBottom;
    private static Color SideA => Pal.SideTop;
    private static Color SideB => Pal.SideBottom;
    private static Color Card => Pal.CardTop;
    private static Color CardHover => Pal.CardHover;
    private static Color RowBg => Pal.RowBg;
    private static Color RowHover => Pal.RowHover;
    private static Color CardLine => Pal.CardBorder;
    private static Color Ink => Pal.Ink;
    private static Color Muted => Pal.Muted;
    private static Color Subtle => Pal.Subtle;
    private static Color Mint => Pal.Accent;
    private static Color MintDeep => Pal.Accent2;
    private static Color Orange => Pal.Orange;
    private static Color Red => Pal.Red;
    private static Color Blue => Pal.Blue;
    private static Color Purple => Pal.Purple;
    private static readonly Font FRegular = Theme.F(15), FSmall = Theme.F(13), FTiny = Theme.F(11.5f, FontStyle.Bold), FTinyRegular = Theme.F(11.5f);
    private static readonly Font FNav = Theme.F(16.5f), FNavBold = Theme.F(16.5f, FontStyle.Bold), FTitle = Theme.F(26, FontStyle.Bold);
    private static readonly Font FCardLabel = Theme.F(14), FBig = Theme.F(32, FontStyle.Bold), FCardValue = Theme.F(31, FontStyle.Bold), FCardUnit = Theme.F(15, FontStyle.Bold);
    private static readonly Font FSub = Theme.F(14), FCardSub = Theme.F(12.5f), FListName = Theme.F(15, FontStyle.Bold), FListSmall = Theme.F(12), FButton = Theme.F(15, FontStyle.Bold), FRowBold = Theme.F(13.5f, FontStyle.Bold);
    private static readonly Font FBrand = Theme.F(20, FontStyle.Bold), FBrandTag = Theme.F(8.5f, FontStyle.Bold), FPageTitle = Theme.F(25, FontStyle.Bold);

    private readonly string[] _args;
    private readonly AppSettings _settings;
    private readonly SessionEngine _engine;
    private readonly SingleInstance _single;
    private readonly HostProtectionContext _hostProtection;
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _menuToggle;
    private readonly Icon _appIcon;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly System.Windows.Forms.Timer _refreshAnim;
    private readonly ToolTip _tip;
    private Page _page = Page.Dashboard;
    private ScanSnapshot _scan = new();
    private MemorySnapshot _memory;
    private GpuSnapshot _gpu = GpuSnapshot.Unavailable;
    private HardwareSnapshot _hardware = HardwareSnapshot.Unavailable;
    private bool _hardwareRefreshing;
    private string _powerName = "高性能";
    private StartResult? _lastStart;
    private RestoreResult? _lastRestore;
    private readonly HashSet<string> _restoredIds = new(StringComparer.OrdinalIgnoreCase);
    private double _gpuBefore;
    private bool _busy;
    private bool _refreshing;
    private int _spinAngle;
    private DateTime _lastScanAt;
    private string _refreshFeedback = "";
    private bool _refreshFeedbackError;
    private string _busyLabel = "";
    private string _notice = "";
    private bool _noticeIsError, _justRestored, _exitingForElevation, _reallyExit, _hotkeyOk, _recoveryPromptScheduled, _startQueued;
    private DateTime _lastStartRequested = DateTime.MinValue;
    private int _programScroll, _hoverNav = -1, _hoverRow = -1, _hoverGuardOption = -1;
    private bool _dragging, _draggingProgramScroll, _hoverProgramScroll;
    private float _programScrollThumbGrab;
    private Point _dragStartCursor, _dragStartLocation;
    private bool _hoverClose, _hoverMin, _hoverAction, _hoverViewAll, _hoverSettingsNav, _hoverRefresh, _hoverSelectAll, _hoverSettingsAdvanced;
    private bool _hoverMax;
    private bool _hoverSidebarToggle, _hoverCustomizeModules, _hoverDashboardScroll;
    private bool _draggingDashboardScroll;
    private float _dashboardScroll, _dashboardScrollThumbGrab;
    private bool _hoverHistoryLogs, _hoverHistoryData, _hoverSettingsLogs, _hoverSettingsData, _hoverSettingsGuard;
    private bool _hoverSettingsUpdate, _checkingUpdate, _downloadingUpdate;
    private bool _hoverSettingsTheme, _restartForTheme;
    private DateTime _lastUpdateCheckUtc = DateTime.MinValue;
    private List<HistoryRow>? _historyRows;
    private const int HotkeyId = 0x4743;
    internal bool RestartForTheme => _restartForTheme;

    private sealed class HistoryRow { public DateTime Started; public int Programs; public int Recloses; }

    internal MainFormV4(string[] args, SingleInstance single, HostProtectionContext hostProtection)
    {
        _args = args;
        _single = single;
        _hostProtection = hostProtection;
        _single.ShowRequested += OnShowExistingRequested;
        _settings = SettingsStore.Load();
        _engine = new SessionEngine(_settings, applySystemTweaks: true, hostProtection);
        _engine.Changed += OnEngineChanged;
        AppPaths.Ensure();
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size((int)Math.Round(MinVirtualWidth * Theme.Scale), (int)Math.Round(MinVirtualHeight * Theme.Scale));
        ClientSize = new Size((int)Math.Round(1180f * Theme.Scale), (int)Math.Round(800f * Theme.Scale));
        BackColor = BgB;
        ForeColor = Ink;
        Text = "清场 GameClear";
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        _appIcon = BuildAppIcon();
        Icon = _appIcon;
        _tip = new ToolTip { AutoPopDelay = 12000, InitialDelay = 350, ReshowDelay = 100 };
        try { _tip.BackColor = Theme.Hex("#203D3D"); _tip.ForeColor = Ink; } catch { }
        _menuToggle = new ToolStripMenuItem("一键清场", null, async (_, _) => await HandlePrimaryAsync()) { Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold) };
        var open = new ToolStripMenuItem("打开清场主界面", null, (_, _) => ShowFromTray()) { Font = new Font("Microsoft YaHei UI", 9.5f) };
        var exit = new ToolStripMenuItem("退出", null, async (_, _) => await ExitFromTrayAsync()) { Font = new Font("Microsoft YaHei UI", 9.5f) };
        _menu = new ContextMenuStrip { Renderer = new TealMenuRenderer(), BackColor = Theme.Hex("#1C3536"), ForeColor = Ink, ShowImageMargin = false, Padding = new Padding(4) };
        _menu.Items.AddRange([_menuToggle, open, new ToolStripSeparator(), exit]);
        _tray = new NotifyIcon { Icon = _appIcon, Text = "清场 · 待机", Visible = true, ContextMenuStrip = _menu };
        _tray.DoubleClick += (_, _) => ShowFromTray();
        _tray.BalloonTipClicked += (_, _) => ShowFromTray();
        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += (_, _) => OnTick();
        _refreshAnim = new System.Windows.Forms.Timer { Interval = 65 };
        _refreshAnim.Tick += (_, _) =>
        {
            if (!_refreshing) return;
            _spinAngle = (_spinAngle + 34) % 360;
            var r = RefreshRect;
            Invalidate(P(r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6));
        };
        Rescan(false);
        _lastScanAt = DateTime.Now;
        _memory = NativeMethods.ReadMemory();
        _gpu = MetricsService.ReadGpu();
        try { _powerName = PowerManager.QueryActiveScheme().Name; } catch { }
        UpdateTray();
        _timer.Start();
    }

    private static Rectangle P(float x, float y, float w, float h) => new((int)Math.Round(x * Theme.Scale), (int)Math.Round(y * Theme.Scale), (int)Math.Round(w * Theme.Scale), (int)Math.Round(h * Theme.Scale));
    private static bool Hit(RectangleF r, float x, float y) => x >= r.X && x <= r.Right && y >= r.Y && y <= r.Bottom;
    private RectangleF NavRect(int i) => Theme.R(_settings.SidebarCollapsed ? 12 : 14, 112 + i * 53, _settings.SidebarCollapsed ? 52 : 208, 46);
    private static Color A(Color c, int alpha) => Color.FromArgb(Math.Clamp(alpha, 0, 255), c);

    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeUi.EnableRoundedCorners(Handle);
        NativeUi.EnableDarkTitleBar(Handle);
        NativeUi.AllowShowMessages(Handle);
        _hotkeyOk = NativeUi.RegisterHotKey(Handle, HotkeyId, NativeUi.ModControl | NativeUi.ModAlt, NativeUi.VkG);
        AppLog.Info(_hotkeyOk ? "Hotkey registered: Ctrl+Alt+G" : "Hotkey Ctrl+Alt+G could not be registered");
    }

    protected override void OnHandleDestroyed(EventArgs e) { if (_hotkeyOk) NativeUi.UnregisterHotKey(Handle, HotkeyId); base.OnHandleDestroyed(e); }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0084 && WindowState == FormWindowState.Normal) // WM_NCHITTEST: native eight-direction resize
        {
            long lp = m.LParam.ToInt64();
            int sx = unchecked((short)(lp & 0xFFFF));
            int sy = unchecked((short)((lp >> 16) & 0xFFFF));
            Point pt = PointToClient(new Point(sx, sy));
            int b = Math.Max(5, (int)Math.Round(7 * Theme.Scale));
            bool left = pt.X <= b, right = pt.X >= ClientSize.Width - b, top = pt.Y <= b, bottom = pt.Y >= ClientSize.Height - b;
            if (left || right || top || bottom)
            {
                int code = left && top ? 13 : right && top ? 14 : left && bottom ? 16 : right && bottom ? 17 : left ? 10 : right ? 11 : top ? 12 : 15;
                m.Result = (IntPtr)code;
                return;
            }
        }
        if (m.Msg == NativeUi.WmHotkey && m.WParam.ToInt64() == HotkeyId) { _ = HandlePrimaryAsync(); return; }
        if (NativeUi.ShowExistingMessage != 0 && (uint)m.Msg == NativeUi.ShowExistingMessage) { ShowFromTray(); return; }
        base.WndProc(ref m);
    }

    private void OnShowExistingRequested()
    {
        try { if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(ShowFromTray)); } catch { }
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _ = RefreshMetricsAsync();
        _ = RefreshHardwareAsync();
        if (!_startQueued && (_args.Contains("--elevated-start") || _args.Contains("--elevated-restore")))
        {
            _startQueued = true;
            BeginInvoke(async () =>
            {
                if (_args.Contains("--elevated-restore"))
                {
                    if (_engine.PendingRecovery != null) await RestoreCoreAsync(true);
                }
                else await StartSessionCoreAsync();
            });
        }
        else if (_engine.PendingRecovery != null && !_recoveryPromptScheduled)
        {
            _recoveryPromptScheduled = true;
            BeginInvoke(() => PromptRecovery());
        }
        bool handoff = _args.Contains("--elevated-start", StringComparer.OrdinalIgnoreCase) || _args.Contains("--elevated-restore", StringComparer.OrdinalIgnoreCase);
        if (!handoff && _engine.PendingRecovery == null && !_args.Contains(SelfUpdater.SkipCheckSwitch, StringComparer.OrdinalIgnoreCase))
            _ = DelayedUpdateCheckAsync();
    }

    private async Task DelayedUpdateCheckAsync()
    {
        await Task.Delay(1800);
        if (!IsDisposed) await CheckForUpdatesAsync(false);
    }

    private async Task RefreshMetricsAsync()
    {
        try
        {
            var mem = await Task.Run(NativeMethods.ReadMemory);
            var gpu = await Task.Run(MetricsService.ReadGpu);
            _memory = mem; _gpu = gpu;
            Invalidate();
        }
        catch { }
    }

    private async Task RefreshHardwareAsync()
    {
        if (_hardwareRefreshing || IsDisposed) return;
        _hardwareRefreshing = true;
        try
        {
            var sample = await Task.Run(HardwareMetricsService.Read);
            if (!IsDisposed) { _hardware = sample; Invalidate(); }
        }
        catch (Exception ex) { AppLog.Warn("Hardware refresh skipped: " + ex.Message); }
        finally { _hardwareRefreshing = false; }
    }

    private void OnTick()
    {
        try
        {
            _memory = NativeMethods.ReadMemory();
            _gpu = MetricsService.ReadGpu();
            _ = RefreshHardwareAsync();
            UpdateTray();
            Invalidate();
            if (_lastUpdateCheckUtc != DateTime.MinValue && (DateTime.UtcNow - _lastUpdateCheckUtc).TotalHours >= 6 && CanEdit && !_checkingUpdate)
                _ = CheckForUpdatesAsync(false);
        }
        catch (Exception ex) { AppLog.Error("刷新指标失败", ex); }
    }

    private void Rescan(bool clearRestoreState)
    {
        try
        {
            _scan = ProcessScanner.Scan(_settings, _hostProtection);
            _lastScanAt = DateTime.Now;
            _programScroll = Math.Clamp(_programScroll, 0, Math.Max(0, _scan.Programs.Count - VisibleProgramRows()));
            if (clearRestoreState) { _justRestored = false; _lastRestore = null; _restoredIds.Clear(); _notice = ""; }
        }
        catch (Exception ex) { AppLog.Error("扫描程序失败", ex); _notice = "扫描程序失败：" + ex.Message; _noticeIsError = true; }
    }

    private void SwitchPage(Page page) { _page = page; _hoverNav = -1; _hoverRow = -1; if (page == Page.History) _historyRows = null; Invalidate(); }
    private bool CanEdit => !_busy && !_refreshing && _engine.State == SessionState.Idle && _engine.PendingRecovery == null;

    private void ToggleProgram(ProgramInfo p)
    {
        if (!CanEdit || p.Locked) return;
        p.Selected = !p.Selected;
        var selectedIds = p.RequiresAdvanced ? _settings.AdvancedSelectedIds : _settings.EnabledOptionalIds;
        if (p.Selected) selectedIds.Add(p.Id); else selectedIds.Remove(p.Id);
        SettingsStore.Save(_settings);
        _justRestored = false; _notice = ""; _noticeIsError = false; _refreshFeedback = "";
        AppLog.Info($"Selection changed: {p.Id} selected={p.Selected}");
        Invalidate();
    }

    private void ToggleSelectAllPrograms()
    {
        if (!CanEdit) return;
        var candidates = _scan.Programs.Where(p => !p.Locked).ToList();
        if (candidates.Count == 0) return;
        bool allSelected = candidates.All(p => p.Selected);
        foreach (var p in candidates)
        {
            p.Selected = !allSelected;
            var selectedIds = p.RequiresAdvanced ? _settings.AdvancedSelectedIds : _settings.EnabledOptionalIds;
            if (p.Selected) selectedIds.Add(p.Id); else selectedIds.Remove(p.Id);
        }
        SettingsStore.Save(_settings);
        _justRestored = false; _notice = ""; _noticeIsError = false; _refreshFeedback = "";
        AppLog.Info(allSelected ? "Selection cleared for all selectable programs" : $"Selected all selectable programs: {candidates.Count}");
        Invalidate();
    }

    private void SetAdvancedMode(bool enabled)
    {
        if (!CanEdit || _settings.AdvancedMode == enabled) return;
        _settings.AdvancedMode = enabled;
        if (!enabled) _settings.AdvancedSelectedIds.Clear();
        SettingsStore.Save(_settings);
        AppLog.Info("AdvancedMode = " + enabled + (enabled ? "; default-disabled OEM/optional rows are now selectable, permanent core remains locked" : "; advanced selections cleared"));
        Rescan(false);
        UpdateTray();
        Invalidate();
    }

    private void ToggleGuard()
    {
        SetGuard(!_settings.GuardRespawns);
    }

    private void SetGuard(bool sustained)
    {
        if (!CanEdit || _settings.GuardRespawns == sustained) return;
        _settings.GuardRespawns = sustained;
        SettingsStore.Save(_settings);
        AppLog.Info("Post-clear handling selected: " + (sustained ? "keep-suppressed" : "close-once"));
        Invalidate();
    }

    private void ShowInfo(string title, string message)
    {
        using var dialog = new DarkDialog(title, message);
        dialog.ShowDialog(this);
    }

    private static string CleanUpdateNotes(string body)
    {
        string[] lines = (body ?? "").Replace("\r\n", "\n").Split('\n');
        int start = -1, end = lines.Length;
        for (int i = 0; i < lines.Length; i++)
        {
            string heading = lines[i].Trim();
            if (!heading.StartsWith('#')) continue;
            if (heading.TrimStart('#').Trim().IndexOfAny(['更', '新']) >= 0 && (heading.Contains("本次") || heading.Contains("更新内容") || heading.Contains("更新说明") || heading.Contains("更新日志") || heading.Contains("主要")))
            { start = i + 1; break; }
        }
        // A release body normally starts with the product name then an update
        // section. Never dump download hashes or publisher instructions into the prompt.
        if (start < 0) start = 0;
        for (int i = start; i < lines.Length; i++)
        {
            string trimmed = lines[i].Trim();
            if (trimmed.StartsWith("##", StringComparison.Ordinal) || trimmed.StartsWith("下载", StringComparison.Ordinal) || trimmed.StartsWith("注意", StringComparison.Ordinal))
            { end = i; break; }
        }
        var selected = new List<string>();
        for (int i = start; i < end; i++)
        {
            string line = lines[i].Trim().Replace("**", "").Replace("`", "");
            if (line.StartsWith("##", StringComparison.Ordinal)) continue;
            if (line.Length == 0 && (selected.Count == 0 || selected[^1].Length == 0)) continue;
            selected.Add(line);
        }
        string text = string.Join("\n", selected).Trim();
        const int limit = 430;
        if (text.Length > limit) text = text[..limit].TrimEnd() + "…";
        return string.IsNullOrWhiteSpace(text) ? "新版本包含稳定性与体验改进。" : text;
    }

    private async Task CheckForUpdatesAsync(bool manual)
    {
        if (_checkingUpdate || _downloadingUpdate) return;
        if (!CanEdit)
        {
            if (manual) ShowInfo("暂时无法检查更新", "请先解除正在进行的游戏模式、等待恢复上次会话或完成当前操作，再检查更新。");
            return;
        }
        _checkingUpdate = true;
        _lastUpdateCheckUtc = DateTime.UtcNow;
        Invalidate();
        try
        {
            var current = UpdateService.Normalize(typeof(Program).Assembly.GetName().Version ?? new Version(0, 6, 0));
            var result = await UpdateService.CheckForUpdateAsync(current);
            if (!result.Success)
            {
                AppLog.Warn("Update check failed: " + result.Error);
                if (manual) ShowInfo("检查更新失败", result.Error + "\n\n当前版本 " + result.CurrentText + "。请检查网络后重试，或前往 GitHub Releases 手动下载。");
                return;
            }
            if (!result.UpdateAvailable)
            {
                AppLog.Info($"Update check: no newer release (current={result.CurrentText}, latest={result.LatestText})");
                if (manual) ShowInfo("已是最新版本", $"当前版本 {result.CurrentText} 已是最新，无需更新。\n\n更新源：GitHub Releases（zhang3121/GameClear）。");
                return;
            }
            AppLog.Info($"Update available: current={result.CurrentText} latest={result.LatestText} size={result.AssetSize}");
            if (string.IsNullOrEmpty(result.DownloadUrl) || string.IsNullOrEmpty(result.ExpectedSha256))
            {
                const string missing = "新版本已经发布，但发布页缺少可自动安装的程序或 SHA-256 校验值。请前往 GitHub Releases 手动下载。";
                AppLog.Warn("Update available but automatic install is unavailable: " + result.Tag);
                if (manual) ShowInfo("发现新版本 " + result.LatestText, missing);
                return;
            }
            if (_engine.State != SessionState.Idle || _engine.PendingRecovery != null || _busy || _refreshing)
            {
                if (manual) ShowInfo("现在还不能更新", "游戏模式或当前操作仍在进行。请先解除限制并让清场回到待机，再检查更新。");
                return;
            }
            string size = result.AssetSize > 0 ? $"{result.AssetSize / 1048576.0:0.0} MB" : "大小未知";
            string msg = $"当前版本：{result.CurrentText}\n最新版本：{result.LatestText}（{size}）\n\n更新内容：\n{CleanUpdateNotes(result.ReleaseNotes)}\n\n新版会先下载到本地并校验 SHA-256，验证通过后替换当前程序并自动重启清场。是否现在更新？";
            using var dialog = new DarkDialog("发现新版本 " + result.LatestText, msg, "下载并更新", "稍后");
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await DownloadAndApplyUpdateAsync(result);
        }
        catch (Exception ex)
        {
            AppLog.Error("Update check failed unexpectedly", ex);
            if (manual) ShowInfo("检查更新失败", "检查更新时出现异常：" + ex.Message);
        }
        finally { _checkingUpdate = false; if (!IsDisposed) Invalidate(); }
    }

    private async Task DownloadAndApplyUpdateAsync(UpdateCheckResult update)
    {
        string? target = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(target))
        {
            ShowInfo("无法自动更新", "没有找到当前程序路径，请前往 GitHub Releases 手动下载新版。");
            return;
        }
        string versionFolder = $"v{update.LatestVersion?.Major ?? 0}.{update.LatestVersion?.Minor ?? 0}.{update.LatestVersion?.Build ?? 0}";
        string pending = Path.Combine(AppPaths.UpdatesDirectory, versionFolder, "GameClear.exe");
        _busy = true;
        _downloadingUpdate = true;
        _busyLabel = "正在连接更新服务器…";
        _notice = ""; _noticeIsError = false; _justRestored = false;
        UpdateTray(); Invalidate();
        try
        {
            var progress = new Progress<int>(percent =>
            {
                if (IsDisposed) return;
                _busyLabel = percent < 0 ? "正在连接更新服务器…" : $"正在下载更新 {percent}%";
                UpdateTray(); Invalidate();
            });
            await UpdateService.DownloadVerifiedAsync(update, pending, progress);
            AppLog.Info($"Update downloaded and verified: {versionFolder} sha256={update.ExpectedSha256}");
            _busyLabel = "校验通过，正在重启…";
            UpdateTray(); Invalidate();
            if (!SelfUpdater.StartInstaller(pending, target, Environment.ProcessId, update.ExpectedSha256, out string error))
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "无法启动更新程序" : error);
            AppLog.Info($"Updater launched; closing v{typeof(Program).Assembly.GetName().Version} for replacement");
            _busy = false; _downloadingUpdate = false; _busyLabel = "";
            _reallyExit = true; _timer.Stop(); _tray.Visible = false; Close();
        }
        catch (Exception ex)
        {
            AppLog.Error("Automatic update failed", ex);
            _busy = false; _downloadingUpdate = false; _busyLabel = "";
            _notice = "更新失败：" + ex.Message; _noticeIsError = true;
            UpdateTray(); Invalidate();
            ShowInfo("更新没有完成", ex.Message + "\n\n当前版本没有被改动，可以稍后重试，或前往 GitHub Releases 手动下载新版。");
        }
    }

    private async Task ManualRefreshAsync()
    {
        if (_busy || _refreshing) return;
        if (_engine.State == SessionState.Active)
        {
            _refreshFeedback = "游戏模式中不重新扫描，请先解除限制";
            _refreshFeedbackError = true;
            Invalidate();
            return;
        }
        _refreshing = true;
        _spinAngle = 0;
        _refreshFeedback = "";
        _refreshFeedbackError = false;
        _refreshAnim.Start();
        UpdateTray();
        Invalidate();
        var sw = Stopwatch.StartNew();
        var oldIds = _scan.Programs.Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        AppLog.Info("Manual rescan started");
        try
        {
            // Yield immediately so the button visibly enters its busy state.
            await Task.Yield();
            var fresh = await Task.Run(() => ProcessScanner.Scan(_settings, _hostProtection));
            _memory = await Task.Run(NativeMethods.ReadMemory);
            _gpu = await Task.Run(MetricsService.ReadGpu);
            // Keep the busy indication visible long enough to be unmistakable even on a fast machine.
            long remaining = 650 - sw.ElapsedMilliseconds;
            if (remaining > 0) await Task.Delay((int)remaining);
            var newIds = fresh.Programs.Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            int added = newIds.Count(id => !oldIds.Contains(id));
            int removed = oldIds.Count(id => !newIds.Contains(id));
            _scan = fresh;
            _programScroll = Math.Clamp(_programScroll, 0, Math.Max(0, _scan.Programs.Count - VisibleProgramRows()));
            _lastScanAt = DateTime.Now;
            _justRestored = false; _lastRestore = null; _restoredIds.Clear(); _notice = "";
            _refreshFeedbackError = false;
            _refreshFeedback = added == 0 && removed == 0
                ? $"扫描完成 · 清单无变化 · 共 {fresh.Programs.Count} 个 · {_lastScanAt:HH:mm:ss}"
                : $"扫描完成 · 新增 {added} · 消失 {removed} · 共 {fresh.Programs.Count} 个 · {_lastScanAt:HH:mm:ss}";
            AppLog.Info($"Manual rescan completed in {sw.ElapsedMilliseconds} ms: total={fresh.Programs.Count} selected={fresh.SelectedCount} added={added} removed={removed}");
        }
        catch (Exception ex)
        {
            AppLog.Error("手动刷新扫描失败", ex);
            _refreshFeedback = "扫描失败，请查看日志";
            _refreshFeedbackError = true;
            _lastScanAt = DateTime.Now;
        }
        finally
        {
            _refreshing = false;
            _refreshAnim.Stop();
            UpdateTray();
            Invalidate();
        }
    }

    private async Task HandlePrimaryAsync()
    {
        if (_busy) return;
        if (_engine.State == SessionState.Active) { await RestoreCoreAsync(false); return; }
        if (_engine.State != SessionState.Idle) return;
        if (_engine.PendingRecovery != null) { PromptRecovery(); return; }
        if ((DateTime.UtcNow - _lastStartRequested).TotalMilliseconds < 500) return;
        _lastStartRequested = DateTime.UtcNow;
        _justRestored = false; _notice = ""; _noticeIsError = false;
        Rescan(false); _memory = NativeMethods.ReadMemory(); _gpu = MetricsService.ReadGpu(); Invalidate();
        var selected = _scan.Programs.Where(p => p.Selected).ToList();
        if (selected.Count == 0)
        {
            _notice = "当前没有可清场的程序。请到“清场清单”勾选其他程序。"; _noticeIsError = true; Invalidate(); return;
        }
        string signature = ProcessScanner.Signature(selected);
        if (!string.Equals(signature, _settings.AcknowledgedSignature, StringComparison.Ordinal))
        {
            string lines = string.Join("\n", selected.Select(p =>
            {
                long footprint = p.PrivateBytes > 0 ? p.PrivateBytes : p.WorkingSetBytes;
                return $"  ·  {p.DisplayName}    {Format.Bytes(footprint)}{(p.RequiresAdvanced ? "    [高级模式]" : "")}{(p.Guard ? "" : "    [只关一次]")}";
            }));
            string advancedWarning = selected.Any(p => p.RequiresAdvanced)
                ? "\n\n高级模式提醒：清单中包含你主动解禁的 OEM/硬件辅助或可选系统组件。关闭它们可能暂时失去对应硬件控制、音频增强、打印或组件功能；解除限制后请按需手动重新打开。系统内核、桌面外壳、Defender 与清场自身仍不会成为目标。"
                : "";
            string message = $"本次将强制关闭以下 {selected.Count} 个程序（数字为私有提交内存）：\n\n{lines}\n\n未保存的标签页、文档、聊天或模拟器进度可能丢失。标为“只关一次”的服务/覆盖层类程序如果自动重启，不会被反复结束。解除限制只会停止守卫并还原系统设置，不会自动打开任何被关闭的程序；需要时请由你手动启动。{advancedWarning}";
            using var dialog = new DarkDialog("开始前，请确认本次清场", message, "开始清场", "取消");
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            _settings.AcknowledgedSignature = signature;
            SettingsStore.Save(_settings);
        }
        if (!Elevation.IsAdministrator())
        {
            if (!Elevation.RelaunchElevated("--elevated-start")) { _notice = "需要管理员权限才能开启游戏模式。请在 Windows 提示中选择“是”。"; _noticeIsError = true; Invalidate(); return; }
            ExitForElevation(); return;
        }
        await StartSessionCoreAsync();
    }

    private async Task StartSessionCoreAsync()
    {
        if (_busy || _engine.State != SessionState.Idle || _engine.PendingRecovery != null) return;
        var selected = _scan.Programs.Where(p => p.Selected).ToList();
        if (selected.Count == 0) { _notice = "当前没有可清场的程序。"; _noticeIsError = true; Invalidate(); return; }
        _busy = true; _busyLabel = "正在清场…"; _justRestored = false; _lastRestore = null; _restoredIds.Clear(); Invalidate();
        try
        {
            var result = await Task.Run(() => _engine.Start(selected));
            _lastStart = result; _gpuBefore = _engine.Journal?.GpuUsedBefore ?? 0; _notice = ""; _noticeIsError = false;
        }
        catch (Exception ex) { AppLog.Error("开启游戏会话失败", ex); _notice = "清场失败：" + ex.Message; _noticeIsError = true; }
        finally
        {
            _busy = false; _busyLabel = "";
            try { _powerName = PowerManager.QueryActiveScheme().Name; } catch { }
            Invalidate(); UpdateTray();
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
        _busy = true; _busyLabel = "正在解除限制…"; Invalidate();
        var idsBefore = recovered && _engine.PendingRecovery != null
            ? _engine.PendingRecovery.Programs.Where(p => p.KilledCount > 0).Select(p => p.Id).ToList()
            : _engine.Journal?.Programs.Where(p => p.KilledCount > 0).Select(p => p.Id).ToList() ?? [];
        try
        {
            RestoreResult result = await Task.Run(() => recovered ? _engine.RestoreRecovered() : _engine.Restore());
            _lastRestore = result; _justRestored = true; _notice = ""; _noticeIsError = false; _restoredIds.Clear(); _restoredIds.UnionWith(idsBefore); _historyRows = null;
            try { _powerName = PowerManager.QueryActiveScheme().Name; } catch { }
            if (_tray.Visible)
            {
                _tray.BalloonTipTitle = "清场已解除，系统设置已恢复";
                _tray.BalloonTipText = "守卫已停止，电源方案与游戏模式已还原。被关闭的程序不会自动打开，需要时请自行启动。";
                _tray.ShowBalloonTip(2300);
            }
        }
        catch (Exception ex) { AppLog.Error("解除限制失败", ex); _notice = "解除限制时出错：" + ex.Message; _noticeIsError = true; _justRestored = false; }
        finally { _busy = false; _busyLabel = ""; Invalidate(); UpdateTray(); await RefreshMetricsAsync(); }
    }

    private void PromptRecovery()
    {
        if (_busy || _engine.PendingRecovery == null) return;
        var pending = _engine.PendingRecovery;
        string time = pending.StartedUtc.ToLocalTime().ToString("MM-dd HH:mm");
        string msg = $"上次游戏会话（{time} 开启）没有正常解除，系统可能仍在用当时的游戏设置。\n\n现在停止守卫、恢复原来的电源方案和游戏模式吗？恢复只还原系统设置，不会自动打开之前关闭的程序。";
        using var dialog = new DarkDialog("发现未解除的游戏会话", msg, "立即恢复", "稍后");
        if (dialog.ShowDialog(this) != DialogResult.OK) { Invalidate(); return; }
        if (!Elevation.IsAdministrator())
        {
            if (!Elevation.RelaunchElevated("--elevated-restore")) { _notice = "恢复系统设置需要管理员权限。"; _noticeIsError = true; Invalidate(); return; }
            ExitForElevation(); return;
        }
        _ = RestoreCoreAsync(true);
    }

    private void ExitForElevation()
    {
        _exitingForElevation = true; _timer.Stop(); _tray.Visible = false; Close();
    }

    private void OnEngineChanged(object? sender, EventArgs e)
    {
        try
        {
            if (!IsHandleCreated || IsDisposed) return;
            BeginInvoke(() => { if (!IsDisposed) { _historyRows = null; Invalidate(); UpdateTray(); } });
        }
        catch { }
    }

    // ------------------------------------------------------------------ tray / window
    private void UpdateTray()
    {
        try
        {
            if (_busy) { _tray.Text = "清场 · " + _busyLabel; _menuToggle.Text = _busyLabel; }
            else if (_refreshing) { _tray.Text = "清场 · 正在刷新扫描…"; _menuToggle.Text = "正在刷新扫描…"; }
            else if (_engine.State == SessionState.Active && _engine.Journal != null)
            {
                var elapsed = DateTime.UtcNow - _engine.Journal.StartedUtc;
                string t = elapsed.TotalHours >= 1 ? $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}" : $"{elapsed.Minutes:00}:{elapsed.Seconds:00}";
                _tray.Text = $"清场 · 已开启 {t}";
                _menuToggle.Text = "解除限制 · 恢复正常";
            }
            else if (_engine.PendingRecovery != null) { _tray.Text = "清场 · 等待恢复上次会话"; _menuToggle.Text = "恢复上次会话"; }
            else { _tray.Text = "清场 · 待机"; _menuToggle.Text = "一键清场"; }
        }
        catch { }
    }

    private void MinimizeToTaskbar(bool hint)
    {
        if (!Visible) Show();
        ShowInTaskbar = true;
        WindowState = FormWindowState.Minimized;
        if (hint && _engine.State == SessionState.Active && !_settings.MinimizeToTrayHintShown)
        {
            _settings.MinimizeToTrayHintShown = true;
            SettingsStore.Save(_settings);
            _tray.ShowBalloonTip(2800, "清场已最小化到任务栏，游戏模式仍在运行", "点击任务栏上的清场图标、再次启动清场、双击托盘图标或按 Ctrl+Alt+G 都能找回并解除限制。", ToolTipIcon.Info);
        }
    }

    private void ToggleMaximize()
    {
        if (WindowState == FormWindowState.Maximized)
        {
            WindowState = FormWindowState.Normal;
        }
        else
        {
            MaximizedBounds = Screen.FromControl(this).WorkingArea;
            WindowState = FormWindowState.Maximized;
        }
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _hoverRow = -1;
        _programScroll = Math.Clamp(_programScroll, 0, Math.Max(0, _scan.Programs.Count - VisibleProgramRows()));
        _dashboardScroll = Math.Clamp(_dashboardScroll, 0, DashboardMaxScroll);
        Invalidate();
    }

    protected override void OnResizeEnd(EventArgs e)
    {
        base.OnResizeEnd(e);
        Invalidate();
    }

    private void ShowFromTray()
    {
        if (IsDisposed) return;
        ShowInTaskbar = true;
        if (!Visible) Show();
        WindowState = FormWindowState.Normal;
        Show(); BringToFront(); Activate(); TopMost = true; TopMost = false;
        NativeUi.SetForegroundWindow(Handle);
        if (!Focused) NativeUi.FlashTaskbar(Handle);
        Invalidate();
    }

    private async Task ExitFromTrayAsync()
    {
        if (_busy) return;
        if (_engine.State == SessionState.Active) { await RestoreCoreAsync(false); if (_engine.State != SessionState.Idle) return; }
        _reallyExit = true; _timer.Stop(); _tray.Visible = false; Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_reallyExit || _exitingForElevation) { _timer.Stop(); _tray.Visible = false; base.OnFormClosing(e); return; }
        if (_busy) { e.Cancel = true; return; }
        if (_engine.State == SessionState.Active) { e.Cancel = true; MinimizeToTaskbar(true); return; }
        _reallyExit = true; _timer.Stop(); _tray.Visible = false; base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _single.ShowRequested -= OnShowExistingRequested;
        _refreshAnim.Stop(); _refreshAnim.Dispose();
        _timer.Dispose(); _tray.Dispose(); _menu.Dispose(); _engine.Dispose(); _tip.Dispose(); _appIcon.Dispose();
        base.OnFormClosed(e);
    }

    private void OpenLogs() => OpenFolder(AppPaths.LogDirectory);
    private void OpenData() => OpenFolder(AppPaths.DataDirectory);
    private static void OpenFolder(string dir)
    {
        try { AppPaths.Ensure(); Directory.CreateDirectory(dir); Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true }); }
        catch (Exception ex) { AppLog.Error("打开目录失败", ex); }
    }

    // ------------------------------------------------------------------ hit testing
    private const float ProgramRowsTop = 184f;
    private int VisibleProgramRows() => Math.Max(1, (int)((PageBottom - ProgramRowsTop - 12f) / 52f));
    private int ProgramIndexAt(float x, float y)
    {
        if (_page != Page.Programs) return -1;
        float rowsTop = ProgramRowsTop;
        if (x < MainX + 18 || x > MainRight - 18 || y < rowsTop) return -1;
        int idx = (int)((y - rowsTop) / 52f) + _programScroll;
        if (idx < 0 || idx >= _scan.Programs.Count || idx >= _programScroll + VisibleProgramRows()) return -1;
        return idx;
    }

    // ------------------------------------------------------------------ dashboard modules
    private static readonly (string Id, string Title)[] FixedDashboardModules =
    [
        ("metric:memory", "物理内存"),
        ("metric:cpu_load", "CPU 占用率"),
        ("metric:cpu_freq", "CPU 频率"),
        ("metric:cpu_temp", "CPU 温度"),
        ("metric:gpu_util", "显卡占用率"),
        ("metric:gpu_vram", "专用显存"),
        ("metric:gpu_temp", "显卡温度")
    ];

    private List<(string Id, string Title)> AvailableDashboardModules()
    {
        var modules = FixedDashboardModules.ToList();
        foreach (var fan in _hardware.Fans)
        {
            string id = "fan:" + fan.Id;
            if (modules.Any(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase))) continue;
            modules.Add((id, fan.Name));
        }
        return modules;
    }

    private List<(string Id, string Title)> OrderedDashboardModules()
    {
        var available = AvailableDashboardModules();
        var byId = available.ToDictionary(m => m.Id, m => m.Title, StringComparer.OrdinalIgnoreCase);
        var ordered = new List<(string Id, string Title)>();
        foreach (string id in _settings.DashboardModuleOrder ?? [])
        {
            if (!byId.TryGetValue(id, out string? title) || ordered.Any(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase))) continue;
            ordered.Add((id, title));
        }
        foreach (var item in available)
            if (!ordered.Any(m => string.Equals(m.Id, item.Id, StringComparison.OrdinalIgnoreCase))) ordered.Add(item);
        return ordered;
    }

    private List<(string Id, string Title)> VisibleDashboardModules()
    {
        return OrderedDashboardModules().Where(m => !_settings.HiddenDashboardModules.Contains(m.Id)).ToList();
    }

    private int DashboardTelemetryRows
    {
        get
        {
            int visible = VisibleDashboardModules().Count;
            return visible == 0 ? 0 : (visible + 3) / 4;
        }
    }

    private float DashboardContentBottom => BottomY + BottomH;
    private float DashboardViewportHeight => PageBottom - MidY;
    private float DashboardMaxScroll => Math.Max(0, DashboardContentBottom - PageBottom);

    private (RectangleF Track, RectangleF Thumb, float Max) DashboardScrollGeometry()
    {
        float max = DashboardMaxScroll;
        if (_page != Page.Dashboard || max <= 0.5f) return (RectangleF.Empty, RectangleF.Empty, 0);
        float trackHeight = Math.Max(80, DashboardViewportHeight - 8);
        var track = Theme.R(MainRight - 4, MidY + 4, 8, trackHeight);
        float contentSpan = Math.Max(DashboardViewportHeight, DashboardContentBottom - MidY);
        float thumbHeight = Math.Max(46f, track.Height * DashboardViewportHeight / contentSpan);
        float range = Math.Max(0, track.Height - thumbHeight);
        float fraction = Math.Clamp(_dashboardScroll / max, 0f, 1f);
        return (track, new RectangleF(track.X, track.Y + range * fraction, track.Width, thumbHeight), max);
    }

    private bool IsDashboardScrollHit(float x, float y)
    {
        var geometry = DashboardScrollGeometry();
        if (geometry.Max <= 0.5f) return false;
        return x >= geometry.Track.X - 12 && x <= geometry.Track.Right + 12 && y >= geometry.Track.Y - 4 && y <= geometry.Track.Bottom + 4;
    }

    private void ScrollDashboardFromThumbTop(float thumbTop, RectangleF track, RectangleF thumb, float max)
    {
        float range = track.Height - thumb.Height;
        float fraction = range <= 0 ? 0 : Math.Clamp((thumbTop - track.Y) / range, 0f, 1f);
        float next = fraction * max;
        if (Math.Abs(next - _dashboardScroll) < 0.25f) return;
        _dashboardScroll = Math.Clamp(next, 0, max);
        Invalidate();
    }

    private void BeginDashboardScrollDrag(float y)
    {
        var geometry = DashboardScrollGeometry();
        if (geometry.Max <= 0.5f) return;
        _dashboardScrollThumbGrab = y >= geometry.Thumb.Top && y <= geometry.Thumb.Bottom
            ? y - geometry.Thumb.Y
            : geometry.Thumb.Height / 2f;
        _dashboardScrollThumbGrab = Math.Clamp(_dashboardScrollThumbGrab, 0, geometry.Thumb.Height);
        _draggingDashboardScroll = true;
        _hoverDashboardScroll = true;
        Capture = true;
        Cursor = Cursors.SizeNS;
        float top = Math.Clamp(y - _dashboardScrollThumbGrab, geometry.Track.Y, geometry.Track.Bottom - geometry.Thumb.Height);
        ScrollDashboardFromThumbTop(top, geometry.Track, geometry.Thumb, geometry.Max);
        Invalidate();
    }

    private void ToggleSidebar()
    {
        _settings.SidebarCollapsed = !_settings.SidebarCollapsed;
        SettingsStore.Save(_settings);
        _hoverNav = -1; _hoverRow = -1; _hoverSidebarToggle = false; _hoverCustomizeModules = false;
        _dashboardScroll = 0;
        AppLog.Info("Sidebar collapsed=" + _settings.SidebarCollapsed);
        Invalidate();
    }

    private void CustomizeDashboardModules()
    {
        using var dialog = new DashboardLayoutDialog(OrderedDashboardModules(), _settings.HiddenDashboardModules, AvailableDashboardModules());
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        _settings.DashboardModuleOrder = dialog.ModuleOrder;
        _settings.HiddenDashboardModules = new HashSet<string>(dialog.HiddenModules, StringComparer.OrdinalIgnoreCase);
        SettingsStore.Save(_settings);
        _dashboardScroll = 0;
        _notice = "";
        AppLog.Info("Dashboard modules updated: visible=" + string.Join(",", OrderedDashboardModules().Where(m => !_settings.HiddenDashboardModules.Contains(m.Id)).Select(m => m.Id)));
        Invalidate();
    }

    private void ChooseColorTheme()
    {
        using var dialog = new ThemePickerDialog(_settings.ThemeId);
        if (dialog.ShowDialog(this) != DialogResult.OK || string.Equals(dialog.SelectedId, _settings.ThemeId, StringComparison.OrdinalIgnoreCase)) return;
        _settings.ThemeId = dialog.SelectedId;
        SettingsStore.Save(_settings);
        AppLog.Info("Color theme selected: " + dialog.SelectedId + "; restarting UI to apply palette");
        _restartForTheme = true; _reallyExit = true; _timer.Stop(); _tray.Visible = false; Close();
    }

    private (RectangleF Track, RectangleF Thumb, int Max) ProgramScrollGeometry()
    {
        int visible = VisibleProgramRows();
        int max = Math.Max(0, _scan.Programs.Count - visible);
        if (_page != Page.Programs || visible <= 0 || max <= 0) return (RectangleF.Empty, RectangleF.Empty, 0);
        var card = Theme.R(MainX, TopY, MainW, PageBottom - TopY);
        var track = Theme.R(card.Right - 19, ProgramRowsTop + 4, 8, visible * 52 - 16);
        float thumbHeight = Math.Max(46, track.Height * visible / (float)_scan.Programs.Count);
        float range = Math.Max(0, track.Height - thumbHeight);
        float fraction = Math.Clamp(_programScroll / (float)max, 0f, 1f);
        return (track, new RectangleF(track.X, track.Y + range * fraction, track.Width, thumbHeight), max);
    }

    private bool IsProgramScrollHit(float x, float y)
    {
        var geometry = ProgramScrollGeometry();
        if (geometry.Max <= 0) return false;
        // Forgiving hit area around the visible grip; does not touch row selection.
        return x >= geometry.Track.X - 12 && x <= geometry.Track.Right + 12
            && y >= geometry.Track.Y - 6 && y <= geometry.Track.Bottom + 6;
    }

    private void ScrollProgramsFromThumbTop(float thumbTop, RectangleF track, RectangleF thumb, int max)
    {
        float range = track.Height - thumb.Height;
        float fraction = range <= 0 ? 0 : Math.Clamp((thumbTop - track.Y) / range, 0f, 1f);
        int next = (int)Math.Round(fraction * max);
        if (next == _programScroll) return;
        _programScroll = Math.Clamp(next, 0, max);
        _hoverRow = -1;
        Invalidate();
    }

    private void BeginProgramScrollDrag(float y)
    {
        var geometry = ProgramScrollGeometry();
        if (geometry.Max <= 0) return;
        _programScrollThumbGrab = y >= geometry.Thumb.Top && y <= geometry.Thumb.Bottom
            ? y - geometry.Thumb.Y
            : geometry.Thumb.Height / 2f;
        _programScrollThumbGrab = Math.Clamp(_programScrollThumbGrab, 0, geometry.Thumb.Height);
        _draggingProgramScroll = true;
        _hoverProgramScroll = true;
        _hoverRow = -1;
        Capture = true;
        Cursor = Cursors.SizeNS;
        // Clicking the empty track centers the grip there; clicking the grip keeps the grab offset.
        float top = Math.Clamp(y - _programScrollThumbGrab, geometry.Track.Y, geometry.Track.Bottom - geometry.Thumb.Height);
        ScrollProgramsFromThumbTop(top, geometry.Track, geometry.Thumb, geometry.Max);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_draggingDashboardScroll)
        {
            float pointerY = e.Y / Theme.Scale;
            var geometry = DashboardScrollGeometry();
            if (geometry.Max > 0.5f)
            {
                float top = Math.Clamp(pointerY - _dashboardScrollThumbGrab, geometry.Track.Y, geometry.Track.Bottom - geometry.Thumb.Height);
                ScrollDashboardFromThumbTop(top, geometry.Track, geometry.Thumb, geometry.Max);
            }
            Cursor = Cursors.SizeNS;
            return;
        }
        if (_draggingProgramScroll)
        {
            float pointerY = e.Y / Theme.Scale;
            var geometry = ProgramScrollGeometry();
            if (geometry.Max > 0)
            {
                float top = Math.Clamp(pointerY - _programScrollThumbGrab, geometry.Track.Y, geometry.Track.Bottom - geometry.Thumb.Height);
                ScrollProgramsFromThumbTop(top, geometry.Track, geometry.Thumb, geometry.Max);
            }
            Cursor = Cursors.SizeNS;
            return;
        }
        if (_dragging)
        {
            // Use the global cursor position as the single source of truth.
            // Window-relative mouse coordinates shift whenever the window moves,
            // so feeding them back into Location causes oscillation/jitter.
            Point cursor = Cursor.Position;
            var area = Screen.FromPoint(cursor).WorkingArea;
            int nx = _dragStartLocation.X + cursor.X - _dragStartCursor.X;
            int ny = _dragStartLocation.Y + cursor.Y - _dragStartCursor.Y;
            // Never let the title bar vanish completely outside the desktop.
            nx = Math.Clamp(nx, area.Left - Width + 220, area.Right - 220);
            ny = Math.Clamp(ny, area.Top, area.Bottom - 80);
            Location = new Point(nx, ny);
            return;
        }
        float x = e.X / Theme.Scale, y = e.Y / Theme.Scale;
        int nav = -1; for (int i = 0; i < 4; i++) if (Hit(NavRect(i), x, y)) nav = i;
        bool hc = Hit(CloseRect, x, y), hm = Hit(MinRect, x, y), hx = Hit(MaxRect, x, y);
        bool hs = Hit(SettingsNavRect, x, y);
        bool hside = Hit(SidebarToggleRect, x, y);
        bool hcustom = _page == Page.Dashboard && Hit(CustomizeModulesRect, x, y);
        bool ha = _page == Page.Dashboard && Hit(ActionRect, x, y) && !_busy;
        int hgo = -1;
        if (_page == Page.Dashboard && CanEdit)
        {
            if (Hit(GuardOptionRect(false), x, y)) hgo = 0;
            else if (Hit(GuardOptionRect(true), x, y)) hgo = 1;
        }
        bool hv = _page == Page.Dashboard && y >= MidY && y <= PageBottom && Hit(ViewAllRect, x, y + _dashboardScroll);
        bool hr = _page == Page.Programs && Hit(RefreshRect, x, y) && !_busy && !_refreshing;
        bool hslAll = _page == Page.Programs && Hit(SelectAllRect, x, y) && !_busy && !_refreshing;
        bool hhl = _page == Page.History && Hit(HistoryLogsRect, x, y), hhd = _page == Page.History && Hit(HistoryDataRect, x, y);
        bool hsl = _page == Page.Settings && Hit(SettingsLogsRect, x, y), hsd = _page == Page.Settings && Hit(SettingsDataRect, x, y), hsg = _page == Page.Settings && Hit(SettingsGuardRow(), x, y) && CanEdit;
        bool hadv = _page == Page.Settings && Hit(SettingsAdvancedRow(), x, y) && CanEdit;
        bool hup = _page == Page.Settings && Hit(SettingsUpdateRect, x, y) && !_checkingUpdate && !_busy && !_refreshing;
        bool htheme = _page == Page.Settings && Hit(SettingsThemeRect, x, y);
        int hrw = _refreshing ? -1 : ProgramIndexAt(x, y);
        if (hrw >= 0 && _scan.Programs[hrw].Locked) hrw = -1;
        bool hps = IsProgramScrollHit(x, y);
        bool hds = IsDashboardScrollHit(x, y);
        bool changed = nav != _hoverNav || hc != _hoverClose || hm != _hoverMin || hx != _hoverMax || hs != _hoverSettingsNav || hside != _hoverSidebarToggle || hcustom != _hoverCustomizeModules || hds != _hoverDashboardScroll || ha != _hoverAction || hgo != _hoverGuardOption || hv != _hoverViewAll || hr != _hoverRefresh || hslAll != _hoverSelectAll || hps != _hoverProgramScroll || hhl != _hoverHistoryLogs || hhd != _hoverHistoryData || hsl != _hoverSettingsLogs || hsd != _hoverSettingsData || hsg != _hoverSettingsGuard || hadv != _hoverSettingsAdvanced || hup != _hoverSettingsUpdate || htheme != _hoverSettingsTheme || hrw != _hoverRow;
        _hoverNav = nav; _hoverClose = hc; _hoverMin = hm; _hoverMax = hx; _hoverSettingsNav = hs; _hoverSidebarToggle = hside; _hoverCustomizeModules = hcustom; _hoverDashboardScroll = hds; _hoverAction = ha; _hoverGuardOption = hgo; _hoverViewAll = hv; _hoverRefresh = hr; _hoverSelectAll = hslAll; _hoverProgramScroll = hps; _hoverHistoryLogs = hhl; _hoverHistoryData = hhd; _hoverSettingsLogs = hsl; _hoverSettingsData = hsd; _hoverSettingsGuard = hsg; _hoverSettingsAdvanced = hadv; _hoverSettingsUpdate = hup; _hoverSettingsTheme = htheme; _hoverRow = hrw;
        Cursor = (hps || hds) ? Cursors.SizeNS : (nav >= 0 || hc || hm || hx || hs || hside || hcustom || ha || hgo >= 0 || hv || hr || hslAll || hhl || hhd || hsl || hsd || hsg || hadv || hup || htheme || hrw >= 0) ? Cursors.Hand : Cursors.Default;
        if (changed) Invalidate();
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverNav = -1; _hoverRow = -1; _hoverGuardOption = -1; _hoverClose = _hoverMin = _hoverMax = _hoverAction = _hoverViewAll = _hoverSettingsNav = _hoverRefresh = _hoverSelectAll = _hoverProgramScroll = _hoverSidebarToggle = _hoverCustomizeModules = _hoverDashboardScroll = false;
        _hoverHistoryLogs = _hoverHistoryData = _hoverSettingsLogs = _hoverSettingsData = _hoverSettingsGuard = _hoverSettingsAdvanced = _hoverSettingsUpdate = _hoverSettingsTheme = false;
        Invalidate(); base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            float x = e.X / Theme.Scale, y = e.Y / Theme.Scale;
            if (Hit(CloseRect, x, y)) { Close(); return; }
            if (Hit(MinRect, x, y)) { MinimizeToTaskbar(true); return; }
            if (Hit(MaxRect, x, y)) { ToggleMaximize(); return; }
            if (Hit(SidebarToggleRect, x, y)) { ToggleSidebar(); return; }
            for (int i = 0; i < 4; i++) if (Hit(NavRect(i), x, y)) { SwitchPage((Page)i); return; }
            if (Hit(SettingsNavRect, x, y)) { SwitchPage(Page.Settings); return; }
            if (_page == Page.Dashboard)
            {
                if (Hit(CustomizeModulesRect, x, y)) { CustomizeDashboardModules(); return; }
                if (Hit(ActionRect, x, y) && !_busy) { _ = HandlePrimaryAsync(); return; }
                if (Hit(GuardOptionRect(false), x, y)) { SetGuard(false); return; }
                if (Hit(GuardOptionRect(true), x, y)) { SetGuard(true); return; }
                if (IsDashboardScrollHit(x, y)) { BeginDashboardScrollDrag(y); return; }
                if (y >= MidY && Hit(ViewAllRect, x, y + _dashboardScroll)) { SwitchPage(Page.Programs); return; }
            }
            else if (_page == Page.Programs)
            {
                if (Hit(RefreshRect, x, y)) { _ = ManualRefreshAsync(); return; }
                if (Hit(SelectAllRect, x, y) && !_busy && !_refreshing) { ToggleSelectAllPrograms(); return; }
                if (IsProgramScrollHit(x, y)) { BeginProgramScrollDrag(y); return; }
                int row = ProgramIndexAt(x, y);
                if (row >= 0) { ToggleProgram(_scan.Programs[row]); return; }
            }
            else if (_page == Page.History)
            {
                if (Hit(HistoryLogsRect, x, y)) { OpenLogs(); return; }
                if (Hit(HistoryDataRect, x, y)) { OpenData(); return; }
            }
            else if (_page == Page.Settings)
            {
                if (Hit(SettingsGuardRow(), x, y)) { ToggleGuard(); return; }
                if (Hit(SettingsAdvancedRow(), x, y)) { SetAdvancedMode(!_settings.AdvancedMode); return; }
                if (Hit(SettingsLogsRect, x, y)) { OpenLogs(); return; }
                if (Hit(SettingsDataRect, x, y)) { OpenData(); return; }
                if (Hit(SettingsUpdateRect, x, y) && !_checkingUpdate && !_busy && !_refreshing) { _ = CheckForUpdatesAsync(true); return; }
                if (Hit(SettingsThemeRect, x, y)) { ChooseColorTheme(); return; }
            }
            if (y < 66 && e.Clicks >= 2) { ToggleMaximize(); return; }
            if (WindowState == FormWindowState.Normal && (y < 66 || x < SidebarW))
            {
                _dragging = true;
                _dragStartCursor = Cursor.Position;
                _dragStartLocation = Location;
                Capture = true;
                return;
            }
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_draggingDashboardScroll)
        {
            _draggingDashboardScroll = false;
            Capture = false;
            _hoverDashboardScroll = IsDashboardScrollHit(e.X / Theme.Scale, e.Y / Theme.Scale);
            Cursor = _hoverDashboardScroll ? Cursors.SizeNS : Cursors.Default;
            Invalidate();
            base.OnMouseUp(e);
            return;
        }
        if (_draggingProgramScroll)
        {
            _draggingProgramScroll = false;
            Capture = false;
            _hoverProgramScroll = IsProgramScrollHit(e.X / Theme.Scale, e.Y / Theme.Scale);
            Cursor = _hoverProgramScroll ? Cursors.SizeNS : Cursors.Default;
            Invalidate();
            base.OnMouseUp(e);
            return;
        }
        if (_dragging)
        {
            _dragging = false;
            Capture = false;
            Invalidate();
        }
        base.OnMouseUp(e);
    }

    private RectangleF SettingsGuardRow() => Theme.R(MainX + 22, 184, MainW - 44, 76);
    private RectangleF SettingsAdvancedRow() => Theme.R(MainX + 22, 268, MainW - 44, 66);

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (_page == Page.Dashboard && DashboardMaxScroll > 0.5f)
        {
            _dashboardScroll = Math.Clamp(_dashboardScroll - Math.Sign(e.Delta) * 72f, 0, DashboardMaxScroll);
            Invalidate();
        }
        if (_page == Page.Programs)
        {
            int max = Math.Max(0, _scan.Programs.Count - VisibleProgramRows());
            _programScroll = Math.Clamp(_programScroll - Math.Sign(e.Delta) * 3, 0, max);
            _hoverRow = -1; Invalidate();
        }
        base.OnMouseWheel(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && !_busy) { _ = HandlePrimaryAsync(); e.Handled = true; }
        base.OnKeyDown(e);
    }

    // ------------------------------------------------------------------ painting: shell
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(BgB);
        Theme.Prepare(g);
        using (var bg = new LinearGradientBrush(Theme.R(0, 0, VW, VH), BgA, BgB, 90f)) g.FillRectangle(bg, Theme.R(0, 0, VW, VH));
        PaintSidebar(g);
        string title = _page switch { Page.Dashboard => "仪表盘", Page.Programs => "清场清单", Page.History => "运行记录", Page.Rules => "清场规则", _ => "设置" };
        Theme.DrawText(g, title, FPageTitle, Ink, Theme.R(MainX, 29, Math.Min(360, Math.Max(120, MainW / 2)), 40), StringAlignment.Near, StringAlignment.Center, false, false);
        if (_page == Page.Dashboard) PaintDashboard(g);
        else if (_page == Page.Programs) PaintPrograms(g);
        else if (_page == Page.History) PaintHistory(g);
        else if (_page == Page.Rules) PaintRules(g);
        else PaintSettings(g);
        PaintWindowButtons(g);
    }

    private void PaintSidebar(Graphics g)
    {
        bool collapsed = _settings.SidebarCollapsed;
        using (var sb = new LinearGradientBrush(Theme.R(0, 0, SidebarW, VH), SideA, SideB, 90f)) g.FillRectangle(sb, Theme.R(0, 0, SidebarW, VH));
        using (var line = new Pen(A(Color.White, 16), 1f)) g.DrawLine(line, SidebarW - 0.5f, 18, SidebarW - 0.5f, VH - 18);
        // Compact brand: stays in the upper-left and occupies less than half the expanded sidebar width.
        var logo = collapsed ? Theme.R(10, 23, 26, 26) : Theme.R(22, 22, 26, 26);
        using (var grad = new LinearGradientBrush(logo, Theme.Hex("#7BFFD6"), Theme.Hex("#1AC7C5"), 45f))
        using (var path = Theme.Round(logo, 9)) g.FillPath(grad, path);
        using (var bolt = new SolidBrush(Theme.Hex("#06201B")))
        {
            g.FillPolygon(bolt, new[] { new PointF(logo.X + 17.3f, logo.Y + 2.9f), new PointF(logo.X + 6.5f, logo.Y + 14.8f), new PointF(logo.X + 12.6f, logo.Y + 14.8f), new PointF(logo.X + 10.1f, logo.Y + 23.1f), new PointF(logo.X + 20.9f, logo.Y + 10.8f), new PointF(logo.X + 15.0f, logo.Y + 10.8f) });
        }
        if (!collapsed)
        {
            Theme.DrawText(g, "清场", FBrand, Ink, Theme.R(58, 16, 110, 28), StringAlignment.Near, StringAlignment.Center, false, false);
            Theme.DrawText(g, "GAMECLEAR", FBrandTag, Theme.Hex("#7CCFC1"), Theme.R(59, 42, 110, 14), StringAlignment.Near, StringAlignment.Center, false, true);
        }
        string[] labels = ["仪表盘", "清场清单", "运行记录", "清场规则"];
        for (int i = 0; i < labels.Length; i++)
        {
            var r = NavRect(i);
            bool active = (int)_page == i;
            if (active) { Theme.FillRound(g, Theme.Hex("#3B5657"), r, 13); Theme.StrokeRound(g, A(Color.White, 26), RectangleF.Inflate(r, -0.5f, -0.5f), 13, 1f); }
            else if (_hoverNav == i) Theme.FillRound(g, Theme.Hex("#29494A"), r, 13);
            Color fg = active ? Ink : Theme.Hex("#B2CBC6");
            float iconX = collapsed ? r.X + (r.Width - 20) / 2f : r.X + 17;
            DrawNavIcon(g, i, Theme.R(iconX, r.Y + 13, 20, 20), active ? Mint : fg);
            if (!collapsed) Theme.DrawText(g, labels[i], active ? FNavBold : FNav, fg, Theme.R(r.X + 48, r.Y - 0.5f, 148, r.Height), StringAlignment.Near, StringAlignment.Center, false, false);
        }
        // Bottom utility route: only real controls are shown.
        var sr = SettingsNavRect;
        bool sActive = _page == Page.Settings;
        if (sActive) { Theme.FillRound(g, Theme.Hex("#3B5657"), sr, 13); Theme.StrokeRound(g, A(Color.White, 26), RectangleF.Inflate(sr, -0.5f, -0.5f), 13, 1f); }
        else if (_hoverSettingsNav) Theme.FillRound(g, Theme.Hex("#29494A"), sr, 13);
        float settingsIconX = collapsed ? sr.X + (sr.Width - 20) / 2f : sr.X + 17;
        DrawNavIcon(g, 4, Theme.R(settingsIconX, sr.Y + 12, 20, 20), sActive ? Mint : Theme.Hex("#B2CBC6"));
        if (!collapsed) Theme.DrawText(g, "设置", sActive ? FNavBold : FNav, sActive ? Ink : Theme.Hex("#B2CBC6"), Theme.R(sr.X + 48, sr.Y - 0.5f, 140, sr.Height), StringAlignment.Near, StringAlignment.Center, false, false);
        if (!collapsed) Theme.DrawText(g, "v0.9.1", FTinyRegular, A(Subtle, 210), Theme.R(28, VH - 30, 100, 18), StringAlignment.Near, StringAlignment.Center, false, false);
        // Real collapse / expand control in the upper-left rail.
        var toggle = SidebarToggleRect;
        if (_hoverSidebarToggle) Theme.FillRound(g, Theme.Hex("#29494A"), toggle, 9);
        using (var tp = new Pen(_hoverSidebarToggle ? Mint : Theme.Hex("#9DB8B3"), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            float tx = toggle.X + toggle.Width / 2f, ty = toggle.Y + toggle.Height / 2f;
            if (collapsed) g.DrawLines(tp, new[] { new PointF(tx - 2.5f, ty - 4.5f), new PointF(tx + 2.5f, ty), new PointF(tx - 2.5f, ty + 4.5f) });
            else g.DrawLines(tp, new[] { new PointF(tx + 2.5f, ty - 4.5f), new PointF(tx - 2.5f, ty), new PointF(tx + 2.5f, ty + 4.5f) });
        }
    }

    private static void DrawNavIcon(Graphics g, int kind, RectangleF r, Color c)
    {
        using var pen = new Pen(c, 1.65f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var brush = new SolidBrush(c);
        if (kind == 0)
        {
            float s = 7.2f, gap = 3.5f;
            Theme.FillRound(g, c, Theme.R(r.X + .5f, r.Y + .5f, s, s), 2); Theme.FillRound(g, c, Theme.R(r.X + .5f + s + gap, r.Y + .5f, s, s), 2);
            Theme.FillRound(g, c, Theme.R(r.X + .5f, r.Y + .5f + s + gap, s, s), 2); Theme.StrokeRound(g, c, Theme.R(r.X + .5f + s + gap, r.Y + .5f + s + gap, s, s), 2, 1.4f);
        }
        else if (kind == 1)
        {
            for (int i = 0; i < 3; i++)
            {
                float y = r.Y + 3.5f + i * 6.2f;
                g.DrawLines(pen, new[] { new PointF(r.X + 1, y), new PointF(r.X + 3.2f, y + 2.1f), new PointF(r.X + 7, y - 1.8f) });
                g.DrawLine(pen, r.X + 10, y, r.X + 19, y);
            }
        }
        else if (kind == 2)
        {
            g.DrawArc(pen, r.X + 1, r.Y + 1, 18, 18, -55, 310);
            g.DrawLine(pen, r.X + 10, r.Y + 5.2f, r.X + 10, r.Y + 10.5f); g.DrawLine(pen, r.X + 10, r.Y + 10.5f, r.X + 14, r.Y + 12.5f);
        }
        else if (kind == 3)
        {
            var pts = new[] { new PointF(r.X + 10, r.Y + 1), new PointF(r.X + 17.3f, r.Y + 4), new PointF(r.X + 16.2f, r.Y + 13), new PointF(r.X + 10, r.Y + 19), new PointF(r.X + 3.8f, r.Y + 13), new PointF(r.X + 2.7f, r.Y + 4f), new PointF(r.X + 10, r.Y + 1) };
            g.DrawLines(pen, pts); g.DrawLines(pen, new[] { new PointF(r.X + 6.2f, r.Y + 10f), new PointF(r.X + 9f, r.Y + 12.8f), new PointF(r.X + 13.8f, r.Y + 7.4f) });
        }
        else
        {
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4; float cx = r.X + 10, cy = r.Y + 10;
                g.DrawLine(pen, cx + (float)Math.Cos(a) * 6.2f, cy + (float)Math.Sin(a) * 6.2f, cx + (float)Math.Cos(a) * 8.8f, cy + (float)Math.Sin(a) * 8.8f);
            }
            g.DrawEllipse(pen, r.X + 4.3f, r.Y + 4.3f, 11.4f, 11.4f);
            g.FillEllipse(brush, r.X + 8.2f, r.Y + 8.2f, 3.6f, 3.6f);
        }
    }

    private void PaintWindowButtons(Graphics g)
    {
        if (_hoverMin) Theme.FillRound(g, A(Color.White, 22), Theme.R(MinRect.X + 3, MinRect.Y + 2, MinRect.Width - 6, MinRect.Height - 4), 10);
        if (_hoverMax) Theme.FillRound(g, A(Color.White, 22), Theme.R(MaxRect.X + 3, MaxRect.Y + 2, MaxRect.Width - 6, MaxRect.Height - 4), 10);
        if (_hoverClose) Theme.FillRound(g, Theme.Hex("#D95562"), Theme.R(CloseRect.X + 3, CloseRect.Y + 2, CloseRect.Width - 6, CloseRect.Height - 4), 10);
        Color ic = _hoverClose ? Color.White : Theme.Hex("#C6DAD5");
        using var pen = new Pen(ic, 1.65f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float mc = MinRect.X + MinRect.Width / 2f, my = MinRect.Y + MinRect.Height / 2f;
        g.DrawLine(pen, mc - 6, my, mc + 6, my);
        float xc = MaxRect.X + MaxRect.Width / 2f, xy = MaxRect.Y + MaxRect.Height / 2f;
        if (WindowState == FormWindowState.Maximized)
        {
            g.DrawRectangle(pen, xc - 5.5f, xy - 3.5f, 9f, 8.5f);
            g.DrawLines(pen, new[] { new PointF(xc - 3f, xy - 5.5f), new PointF(xc + 5.5f, xy - 5.5f), new PointF(xc + 5.5f, xy + 2.5f) });
        }
        else g.DrawRectangle(pen, xc - 5f, xy - 5f, 10f, 10f);
        float cc = CloseRect.X + CloseRect.Width / 2f, cy = CloseRect.Y + CloseRect.Height / 2f;
        g.DrawLine(pen, cc - 5.5f, cy - 5.5f, cc + 5.5f, cy + 5.5f); g.DrawLine(pen, cc + 5.5f, cy - 5.5f, cc - 5.5f, cy + 5.5f);
    }

    // ------------------------------------------------------------------ dashboard
    private void PaintDashboard(Graphics g)
    {
        // Subtle live indicator in the header, clear of the window buttons.
        bool liveData = _gpu.Available || _hardware.CpuAvailable;
        using (var live = new SolidBrush(liveData ? Mint : Subtle)) g.FillEllipse(live, VW - 452, 45, 6, 6);
        Theme.DrawText(g, "实时监测 · 每秒刷新", FSmall, Muted, Theme.R(VW - 438, 32, 148, 32), StringAlignment.Far, StringAlignment.Center, false, false);
        PaintSmallButton(g, CustomizeModulesRect, "自定义模块", _hoverCustomizeModules);
        PaintSessionCard(g);
        PaintStrategyCard(g);
        var state = g.Save();
        g.SetClip(Theme.R(0, MidY - 1, VW, PageBottom - MidY + 2), CombineMode.Intersect);
        g.TranslateTransform(0, -_dashboardScroll, MatrixOrder.Append);
        PaintMetricCards(g);
        PaintSummaryCard(g);
        PaintHardwareCard(g);
        g.Restore(state);
        var scrollbar = DashboardScrollGeometry();
        if (scrollbar.Max > 0.5f)
        {
            Theme.FillRound(g, Theme.Hex("#1C3637"), scrollbar.Track, 4);
            Color thumbColor = _draggingDashboardScroll ? Mint : _hoverDashboardScroll ? Theme.Hex("#99DDCC") : Theme.Hex("#70A99E");
            Theme.FillRound(g, thumbColor, scrollbar.Thumb, 4);
        }
    }

    private (string title, string desc, string action, PrimaryVisualMode mode, Color accent) SessionStateInfo()
    {
        if (_busy)
        {
            bool restoring = _busyLabel.Contains("解除");
            if (_downloadingUpdate)
                return ("正在更新…", "正在下载并校验新版安装包；当前程序不会关闭，完成后自动替换并重启。", _busyLabel, PrimaryVisualMode.Busy, Theme.Hex("#80B8FF"));
            return (restoring ? "正在解除…" : "正在清场…", restoring ? "停止守卫并还原系统设置，不会自动打开任何程序。" : "关闭你勾选的程序，把内存和显存留给游戏。", _busyLabel, PrimaryVisualMode.Busy, Theme.Hex("#80B8FF"));
        }
        if (_engine.State == SessionState.Active && _engine.Journal != null)
        {
            int closed = _engine.Journal.Programs.Count(p => p.KilledCount > 0);
            var el = DateTime.UtcNow - _engine.Journal.StartedUtc;
            string time = el.TotalHours >= 1 ? $"{(int)el.TotalHours:00}:{el.Minutes:00}:{el.Seconds:00}" : $"{el.Minutes:00}:{el.Seconds:00}";
            return ("游戏模式已开启", $"已关闭 {closed} 个程序 · 已运行 {time} · 再次关闭 {_engine.Journal.BlockedRespawns} 次", "解除限制", PrimaryVisualMode.Active, Orange);
        }
        if (_engine.PendingRecovery != null) return ("等待恢复会话", "上次游戏模式尚未解除，系统可能仍处于当时的设置。", "恢复上次会话", PrimaryVisualMode.Active, Orange);
        if (_justRestored && _lastRestore != null)
        {
            string d = _lastRestore.Error != null ? "守卫已停止，但解除过程中出现异常，请查看日志。"
                : !_lastRestore.SettingsRestored ? "守卫已停止，但部分系统设置未能还原。"
                : "守卫已停止，电源方案与游戏模式已还原。被关闭的程序不会自动打开，需要时请自行启动。";
            return ("限制已解除", d, "再次清场", PrimaryVisualMode.Ready, Mint);
        }
        string desc = !string.IsNullOrEmpty(_notice) ? _notice : "先在“清场清单”勾选要关闭的程序，再一键清场，把内存和显存留给游戏。";
        return ("就绪", desc, "一键清场", PrimaryVisualMode.Ready, Mint);
    }

    private void PaintSessionCard(Graphics g)
    {
        var card = Theme.R(MainX, TopY, TopLeftW, TopH);
        Theme.FillRound(g, Card, card, 20); Theme.StrokeRound(g, CardLine, RectangleF.Inflate(card, -0.5f, -0.5f), 20, 1f);
        var info = SessionStateInfo();
        Theme.DrawText(g, "游戏会话", FCardLabel, Muted, Theme.R(card.X + 24, card.Y + 17, 200, 22), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, info.title, FBig, info.title == "就绪" || info.title == "限制已解除" ? Ink : info.accent, Theme.R(card.X + 24, card.Y + 38, card.Width - 44, 46), StringAlignment.Near, StringAlignment.Center, false, true);
        Color descColor = _noticeIsError && info.title == "就绪" ? Red : Muted;
        Theme.DrawText(g, info.desc, FSub, descColor, Theme.R(card.X + 24, card.Y + 86, card.Width - 44, 38), StringAlignment.Near, StringAlignment.Near, wrap: true, ellipsis: true);
        PaintActionButton(g, info);
        int selected = _scan.Programs.Count(p => p.Selected);
        Theme.DrawText(g, "本次方案", FTinyRegular, Subtle, Theme.R(card.X + 236, card.Y + 137, card.Width - 248, 17), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, $"{selected} 个程序待清场", FSmall, Theme.Hex("#D1E2DD"), Theme.R(card.X + 236, card.Y + 154, card.Width - 246, 20), StringAlignment.Near, StringAlignment.Center, false, true);
    }

    private void PaintActionButton(Graphics g, (string title, string desc, string action, PrimaryVisualMode mode, Color accent) info)
    {
        var r = ActionRect;
        if (info.mode == PrimaryVisualMode.Active)
        {
            if (_hoverAction) r = RectangleF.Inflate(r, 1.5f, 1.5f);
            using var grad = new LinearGradientBrush(r, _hoverAction ? Theme.Hex("#FFD08A") : Orange, _hoverAction ? Theme.Hex("#FFAC7C") : Theme.Hex("#FF9467"), 20f);
            using var path = Theme.Round(r, r.Height / 2); g.FillPath(grad, path);
        }
        else if (info.mode == PrimaryVisualMode.Busy)
        {
            Theme.FillRound(g, Theme.Hex("#2B4545"), r, r.Height / 2);
        }
        else
        {
            if (_hoverAction) { using var glow = new SolidBrush(A(Mint, 22)); g.FillEllipse(glow, r.X - 8, r.Y - 2, r.Width + 16, r.Height + 4); r = RectangleF.Inflate(r, 1.5f, 1.5f); }
            using var grad = new LinearGradientBrush(r, _hoverAction ? Theme.Hex("#78F7D0") : Mint, _hoverAction ? Theme.Hex("#34E0D0") : MintDeep, 20f);
            using var path = Theme.Round(r, r.Height / 2); g.FillPath(grad, path);
        }
        Color fg = info.mode == PrimaryVisualMode.Active ? Theme.Hex("#2B1A08") : info.mode == PrimaryVisualMode.Busy ? Theme.Hex("#C0D5D1") : Theme.Hex("#05211B");
        Theme.DrawText(g, info.action, FButton, fg, Theme.R(r.X, r.Y - 0.5f, r.Width, r.Height), StringAlignment.Center, StringAlignment.Center, false, false);
        // Small play / release glyph inside the pill.
        using var pen = new Pen(fg, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float ix = r.X + 22, iy = r.Y + r.Height / 2f;
        if (info.mode == PrimaryVisualMode.Active) { g.DrawLine(pen, ix - 3, iy - 5, ix - 3, iy + 5); g.DrawLine(pen, ix + 3, iy - 5, ix + 3, iy + 5); }
        else if (info.mode != PrimaryVisualMode.Busy)
        {
            using var ib = new SolidBrush(fg); g.FillPolygon(ib, new[] { new PointF(ix - 3.5f, iy - 6), new PointF(ix + 5.5f, iy), new PointF(ix - 3.5f, iy + 6) });
        }
    }

    private void PaintStrategyCard(Graphics g)
    {
        var card = Theme.R(TopRightX, TopY, TopRightW, TopH);
        Theme.FillRound(g, Card, card, 20); Theme.StrokeRound(g, CardLine, RectangleF.Inflate(card, -0.5f, -0.5f), 20, 1f);
        Theme.DrawText(g, "清场后的处理方式", FCardLabel, Muted, Theme.R(card.X + 24, card.Y + 16, 230, 24), StringAlignment.Near, StringAlignment.Center, false, false);
        string lockedHint = _downloadingUpdate ? "更新进行中 · 暂不可切换" : _engine.State == SessionState.Active ? "游戏模式中 · 解除后可切换" : "当前操作中 · 请稍候";
        Theme.DrawText(g, CanEdit ? "二选一 · 点击即生效" : lockedHint, FCardSub, CanEdit ? Subtle : Muted, Theme.R(card.Right - 230, card.Y + 17, 206, 22), StringAlignment.Far, StringAlignment.Center, false, true);
        bool sustained = _settings.GuardRespawns;
        string[] titles = ["只关一次", "持续屏蔽"];
        string[] descriptions = ["清场时关闭一次\n之后可手动重新打开\n不会被再次关闭", "自动重启会再次关闭\n最多再关 2 次\n随后熔断放行"];
        for (int i = 0; i < 2; i++)
        {
            bool selected = sustained == (i == 1);
            bool hovered = CanEdit && _hoverGuardOption == i;
            var r = GuardOptionRect(i == 1);
            Theme.FillRound(g, selected ? Theme.Hex("#213C3A") : hovered ? RowHover : Theme.Hex("#182C2D"), r, 14);
            Theme.StrokeRound(g, selected ? A(Mint, CanEdit ? 180 : 120) : hovered ? Theme.Hex("#537A73") : Theme.Hex("#294544"), RectangleF.Inflate(r, -0.5f, -0.5f), 14, selected ? 1.4f : 1f);
            float ix = r.X + 15, iy = r.Y + 14;
            if (selected)
            {
                using var dotBg = new SolidBrush(CanEdit ? Mint : A(Mint, 150));
                g.FillEllipse(dotBg, ix, iy, 18, 18);
                using var dot = new SolidBrush(Theme.Hex("#06251E"));
                g.FillEllipse(dot, ix + 6, iy + 6, 6, 6);
            }
            else
            {
                using var ring = new Pen(hovered ? Theme.Hex("#8DB7AE") : Theme.Hex("#6F938E"), 1.5f);
                g.DrawEllipse(ring, ix + 1, iy + 1, 16, 16);
            }
            Theme.DrawText(g, titles[i], FListName, selected ? Ink : Theme.Hex("#D6E7E1"), Theme.R(r.X + 40, r.Y + 10, r.Width - 48, 25), StringAlignment.Near, StringAlignment.Center, false, true);
            Theme.DrawText(g, descriptions[i], FCardSub, selected ? Theme.Hex("#BCD8D0") : Muted, Theme.R(r.X + 16, r.Y + 42, r.Width - 28, r.Height - 48), StringAlignment.Near, StringAlignment.Near, false, true);
        }
        string footer = !CanEdit ? (_downloadingUpdate ? "正在下载并校验更新，不会改变你的清场策略" : "当前操作进行中，暂时不能切换处理方式")
            : sustained ? "仅对普通用户程序生效 · 服务型、远程控制、AI 助手等只关一次"
            : "仍会正常清场，只是之后不再追关；之后可随时切回持续屏蔽";
        Theme.DrawText(g, footer, FTinyRegular, Subtle, Theme.R(card.X + 24, card.Y + 165, card.Width - 48, 18), StringAlignment.Near, StringAlignment.Center, false, true);
    }

    private void PaintMetricCards(Graphics g)
    {
        var modules = VisibleDashboardModules();
        if (modules.Count == 0)
        {
            Theme.DrawText(g, "所有监测模块都已隐藏。点击右上角「自定义模块」可重新显示。", FSub, Muted, Theme.R(MainX, MidY + 24, MainW, 36), StringAlignment.Center, StringAlignment.Center, false, true);
            return;
        }
        float gap = MetricGapX, w = (MainW - gap * 3) / 4f, h = MetricCardH;
        for (int i = 0; i < modules.Count; i++)
        {
            string id = modules[i].Id;
            float x = MainX + (i % 4) * (w + gap), y = MidY + (i / 4) * (h + MetricGapY);
            switch (id)
            {
                case "metric:memory":
                {
                    double totalGb = _memory.TotalBytes / 1073741824.0, availGb = _memory.AvailableBytes / 1073741824.0;
                    double usedGb = Math.Max(0, totalGb - availGb);
                    float memPct = totalGb > 0 ? (float)(usedGb / totalGb) : 0;
                    string sub = _memory.TotalBytes > 0 ? $"已用 {usedGb:0.0} GB · 可用 {availGb:0.0} GB" : "正在读取…";
                    PaintMetric(g, x, y, w, h, "物理内存", $"{memPct * 100:0}%", sub, memPct, memPct > 0.9 ? Red : Purple);
                    break;
                }
                case "metric:cpu_load":
                {
                    bool ok = _hardware.CpuAvailable;
                    PaintMetric(g, x, y, w, h, "CPU 占用率", ok ? $"{_hardware.CpuLoadPercent:0}%" : "—", ok ? "全核实时负载" : "正在读取 CPU 指标…", ok ? (float)Math.Clamp(_hardware.CpuLoadPercent / 100.0, 0, 1) : 0, Theme.Hex("#5B9AFF"));
                    break;
                }
                case "metric:cpu_freq":
                {
                    bool ok = _hardware.CpuAvailable && _hardware.CpuFrequencyMhz > 0;
                    PaintMetric(g, x, y, w, h, "CPU 频率", ok ? $"{_hardware.CpuFrequencyMhz / 1000.0:0.00} GHz" : "—", ok ? "Windows 当前报告频率" : "频率数据不可用", ok ? (float)Math.Clamp(_hardware.CpuFrequencyMhz / 5000.0, 0, 1) : 0, Theme.Hex("#7C9CFF"));
                    break;
                }
                case "metric:cpu_temp":
                {
                    double? ct = _hardware.CpuTemperatureC;
                    Color tc = ct >= 85 ? Red : ct >= 75 ? Orange : Theme.Hex("#FFCE73");
                    string sub = ct.HasValue ? (_hardware.SensorNote.Contains("ACPI") ? "ACPI 热区读数 · 非核心传感器" : "硬件传感器温度") : "温度传感器不可用";
                    PaintMetric(g, x, y, w, h, "CPU 温度", ct.HasValue ? $"{ct.Value:0}°C" : "—", sub, ct.HasValue ? (float)Math.Clamp(ct.Value / 100.0, 0, 1) : 0, tc);
                    break;
                }
                case "metric:gpu_util":
                    PaintMetric(g, x, y, w, h, "显卡占用率", _gpu.Available ? $"{_gpu.Utilization:0}%" : "—", _gpu.Available ? "RTX 独立显卡实时占用" : "未检测到 NVIDIA 显卡", _gpu.Available ? (float)Math.Clamp(_gpu.Utilization / 100.0, 0, 1) : 0, Theme.Hex("#4FC3F7"));
                    break;
                case "metric:gpu_vram":
                {
                    float frac = _gpu.Available && _gpu.TotalMb > 0 ? (float)(_gpu.UsedMb / _gpu.TotalMb) : 0;
                    PaintMetric(g, x, y, w, h, "专用显存", _gpu.Available ? $"{_gpu.UsedMb / 1024.0:0.0} GB" : "—", _gpu.Available ? $"共 {_gpu.TotalMb / 1024.0:0.0} GB · 空闲 {_gpu.FreeMb / 1024.0:0.0} GB" : "显存数据不可用", frac, frac > 0.86f ? Orange : Mint);
                    break;
                }
                case "metric:gpu_temp":
                {
                    Color tc = _gpu.TemperatureC >= 84 ? Red : _gpu.TemperatureC >= 74 ? Orange : Theme.Hex("#FFCE73");
                    PaintMetric(g, x, y, w, h, "显卡温度", _gpu.Available ? $"{_gpu.TemperatureC:0}°C" : "—", _gpu.Available ? (_gpu.PowerW > 0 ? $"显卡功耗 {_gpu.PowerW:0.0} W" : "GPU 核心温度") : "温度数据不可用", _gpu.Available ? (float)Math.Clamp(_gpu.TemperatureC / 100.0, 0, 1) : 0, tc);
                    break;
                }
                default:
                {
                    if (!id.StartsWith("fan:", StringComparison.OrdinalIgnoreCase)) break;
                    FanSnapshot? fan = _hardware.Fans.FirstOrDefault(f => string.Equals("fan:" + f.Id, id, StringComparison.OrdinalIgnoreCase));
                    if (fan == null) break;
                    bool ok = fan.Rpm.HasValue;
                    string val = ok ? $"{fan.Rpm!.Value:0} RPM" : "转速未知";
                    string sub = ok ? $"硬件传感器 · {fan.Hardware}" : fan.Status;
                    Color tone = ok ? (fan.Rpm!.Value >= 4800 ? Orange : Theme.Hex("#56D7E8")) : Subtle;
                    PaintMetric(g, x, y, w, h, fan.Name, val, sub, ok ? (float)Math.Clamp(fan.Rpm!.Value / 6000.0, 0, 1) : 0, tone);
                    break;
                }
            }
        }
    }

    private static void PaintMetric(Graphics g, float x, float y, float w, float h, string label, string value, string sub, float fraction, Color color)
    {
        var card = Theme.R(x, y, w, h);
        Theme.FillRound(g, Card, card, 18); Theme.StrokeRound(g, CardLine, RectangleF.Inflate(card, -0.5f, -0.5f), 18, 1f);
        Theme.DrawText(g, label, FCardLabel, Muted, Theme.R(x + 20, y + 15, w - 40, 22), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, value, FCardValue, Ink, Theme.R(x + 20, y + 40, w - 40, 42), StringAlignment.Near, StringAlignment.Center, false, true);
        Theme.DrawText(g, sub, FCardSub, Subtle, Theme.R(x + 20, y + 83, w - 40, 20), StringAlignment.Near, StringAlignment.Center, false, true);
        var line = Theme.R(x + 20, y + h - 21, w - 40, 3.5f);
        Theme.FillRound(g, Theme.Hex("#294242"), line, 2);
        float fw = line.Width * Math.Clamp(fraction, 0, 1);
        if (fw > 0.1f)
        {
            using var grad = new LinearGradientBrush(Theme.R(line.X, line.Y, Math.Max(8, fw), line.Height), A(color, 205), color, 0f);
            using var path = Theme.Round(Theme.R(line.X, line.Y, Math.Max(8, fw), line.Height), 2); g.FillPath(grad, path);
        }
    }

    private void PaintSummaryCard(Graphics g)
    {
        var card = Theme.R(MainX, BottomY, SummaryW, BottomH);
        Theme.FillRound(g, Card, card, 20); Theme.StrokeRound(g, CardLine, RectangleF.Inflate(card, -0.5f, -0.5f), 20, 1f);
        Theme.DrawText(g, "清场摘要", FCardLabel, Muted, Theme.R(card.X + 24, card.Y + 17, 200, 22), StringAlignment.Near, StringAlignment.Center, false, false);
        int selected = _scan.Programs.Count(p => p.Selected);
        string headline; string sub;
        if (_engine.State == SessionState.Active && _engine.Journal != null)
        {
            headline = $"本次已关闭 {_engine.Journal.Programs.Count(p => p.KilledCount > 0)} 个程序";
            int sup = _engine.Journal.Programs.Count(p => p.GuardSuppressed);
            sub = sup > 0 ? $"守卫再次关闭 {_engine.Journal.BlockedRespawns} 次 · {sup} 个自动重启已放行" : $"守卫再次关闭 {_engine.Journal.BlockedRespawns} 次 · 熔断保护就绪";
        }
        else
        {
            headline = selected > 0 ? $"{selected} 个程序待清场" : "当前没有待清场对象";
            sub = selected > 0 ? $"私有提交 {Format.Bytes(_scan.SelectedPrivateMemory)} · 工作集 {Format.Bytes(_scan.SelectedMemory)}" : "到“清场清单”中勾选需要关闭的后台";
        }
        Theme.DrawText(g, headline, Theme.F(23, FontStyle.Bold), Ink, Theme.R(card.X + 24, card.Y + 40, card.Width - 164, 34), StringAlignment.Near, StringAlignment.Center, false, true);
        Theme.DrawText(g, sub, FCardSub, Muted, Theme.R(card.X + 24, card.Y + 74, card.Width - 48, 20), StringAlignment.Near, StringAlignment.Center, false, true);
        if (_hoverViewAll) Theme.FillRound(g, Theme.Hex("#294646"), ViewAllRect, 10);
        Theme.DrawText(g, "查看全部  ›", FCardSub, _hoverViewAll ? Mint : Theme.Hex("#A9D5CA"), ViewAllRect, StringAlignment.Center, StringAlignment.Center, false, false);
        bool compact = card.Height < 270f;
        float rowStep = compact ? 33f : 39f;
        float ry = card.Y + (compact ? 103f : 112f);
        int capacity = Math.Max(1, (int)((card.Bottom - ry - 4f) / rowStep));
        var top = _scan.Programs.Where(p => p.Selected).OrderByDescending(p => p.PrivateBytes).Take(Math.Min(capacity, 12)).ToList();
        if (top.Count == 0) { Theme.DrawText(g, "列表为空，暂无可展示的项目。", FSmall, Subtle, Theme.R(card.X + 24, ry + 10, card.Width - 48, 28), StringAlignment.Near, StringAlignment.Center, false, false); return; }
        foreach (var p in top)
        {
            Color ac; try { ac = Theme.Hex(string.IsNullOrWhiteSpace(p.Accent) ? "#52E4B8" : p.Accent); } catch { ac = Mint; }
            Theme.FillRound(g, A(ac, 30), Theme.R(card.X + 24, ry + 3, 30, 30), 9);
            Theme.DrawText(g, p.Glyph, FRowBold, ac, Theme.R(card.X + 24, ry + 2.5f, 30, 30), StringAlignment.Center, StringAlignment.Center, false, false);
            Theme.DrawText(g, Format.Bytes(p.PrivateBytes), FSmall, Theme.Hex("#BBD3CD"), Theme.R(card.Right - 116, ry + 4, 92, 28), StringAlignment.Far, StringAlignment.Center, false, false);
            Theme.DrawText(g, p.DisplayName, FListName, Ink, Theme.R(card.X + 66, ry + 4, card.Width - 190, 28), StringAlignment.Near, StringAlignment.Center, false, true);
            ry += rowStep;
        }
    }

    private void PaintHardwareCard(Graphics g)
    {
        var card = Theme.R(HardwareX, BottomY, HardwareW, BottomH);
        Theme.FillRound(g, Card, card, 20); Theme.StrokeRound(g, CardLine, RectangleF.Inflate(card, -0.5f, -0.5f), 20, 1f);
        Theme.DrawText(g, "系统与硬件", FCardLabel, Muted, Theme.R(card.X + 24, card.Y + 17, 220, 22), StringAlignment.Near, StringAlignment.Center, false, false);
        using (var dot = new SolidBrush(Mint)) g.FillEllipse(dot, card.Right - 103, card.Y + 24.5f, 6, 6);
        Theme.DrawText(g, "运行正常", FCardSub, Mint, Theme.R(card.Right - 116, card.Y + 16, 86, 22), StringAlignment.Far, StringAlignment.Center, false, false);
        string gpuName = _gpu.Available ? (card.Width < 400 ? _gpu.Name.Replace("NVIDIA GeForce ", "").Replace("NVIDIA ", "") : _gpu.Name) : "未检测到 NVIDIA 显卡";
        (string, string)[] rows =
        [
            ("显卡", gpuName),
            ("专用显存", _gpu.Available ? $"{_gpu.TotalMb / 1024.0:0.0} GB" : "—"),
            ("物理内存", _memory.TotalBytes > 0 ? $"{_memory.TotalBytes / 1073741824.0:0.0} GB" : "—"),
            ("电源方案", string.IsNullOrWhiteSpace(_powerName) ? "未知" : _powerName),
            ("清场后处理", _settings.GuardRespawns ? "持续屏蔽 · 异常熔断" : "只关一次 · 不追关")
        ];
        bool compact = card.Height < 270f;
        float rowStep = compact ? 33f : 39f;
        float ry = card.Y + (compact ? 48f : 55f);
        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0) using (var sep = new Pen(A(Color.White, 13), 1f)) g.DrawLine(sep, card.X + 24, ry - 2, card.Right - 24, ry - 2);
            Theme.DrawText(g, rows[i].Item1, FSmall, Muted, Theme.R(card.X + 24, ry + 4, 92, 31), StringAlignment.Near, StringAlignment.Center, false, false);
            Theme.DrawText(g, rows[i].Item2, FSmall, Theme.Hex("#DCEBE6"), Theme.R(card.X + 120, ry + 4, card.Width - 146, 31), StringAlignment.Far, StringAlignment.Center, false, true);
            ry += rowStep;
        }
        if (!compact)
        {
            using var dot2 = new SolidBrush(A(Mint, 210)); g.FillEllipse(dot2, card.X + 25, card.Bottom - 30, 5, 5);
            Theme.DrawText(g, $"数据每秒更新 · {DateTime.Now:HH:mm:ss}", FTinyRegular, Subtle, Theme.R(card.X + 37, card.Bottom - 39, 300, 20), StringAlignment.Near, StringAlignment.Center, false, false);
        }
    }

    // ------------------------------------------------------------------ program list page
    private (string text, Color color) ProgramStatus(ProgramInfo p)
    {
        if (p.Locked) return (string.IsNullOrEmpty(p.LockReason) ? "系统保护 · 不可选" : "已锁定 · 不可屏蔽", Theme.Hex("#7FA7A0"));
        if (_engine.State == SessionState.Active && _engine.Journal != null)
        {
            var e = _engine.Journal.Programs.FirstOrDefault(x => string.Equals(x.Id, p.Id, StringComparison.OrdinalIgnoreCase));
            if (e == null) return (p.Selected ? "等待清场" : "保留", p.Selected ? Orange : Subtle);
            if (e.KilledCount <= 0) return ("当前未运行", Subtle);
            if (e.GuardSuppressed) return ("自动重启 · 已放行", Orange);
            return (e.Guard && _settings.GuardRespawns ? "屏蔽中" : "已关闭", Orange);
        }
        if (_engine.State == SessionState.Restoring || _busy) return (p.Selected ? "处理中" : "保留", p.Selected ? Orange : Subtle);
        if (_engine.PendingRecovery != null) return (p.Selected ? "待恢复" : "保留", p.Selected ? Orange : Subtle);
        if (_justRestored && _restoredIds.Contains(p.Id)) return ("已解除", Mint);
        if (p.RequiresAdvanced && !p.Locked)
            return p.Selected ? ("将清场 · 高级", Orange) : ("已解禁 · 保留", Theme.Hex("#C49A62"));
        return (p.Selected ? "将清场" : "保留", p.Selected ? Mint : Subtle);
    }

    private void PaintPrograms(Graphics g)
    {
        var card = Theme.R(MainX, TopY, MainW, PageBottom - TopY);
        Theme.FillRound(g, Card, card, 20); Theme.StrokeRound(g, CardLine, RectangleF.Inflate(card, -0.5f, -0.5f), 20, 1f);
        int selected = _scan.Programs.Count(p => p.Selected);
        int selectableCount = _scan.Programs.Count(p => !p.Locked);
        int advancedLockedCount = _scan.Programs.Count(p => p.Locked && p.RequiresAdvanced);
        int alwaysLockedCount = _scan.Programs.Count(p => p.Locked && p.AlwaysLocked);
        if (_refreshing)
        {
            Theme.DrawText(g, "正在扫描所有运行中的程序…", Theme.F(21, FontStyle.Bold), Mint, Theme.R(card.X + 24, card.Y + 12, 360, 32), StringAlignment.Near, StringAlignment.Center, false, false);
            Theme.DrawText(g, "正在枚举全部进程，并识别驱动、系统关键与 OEM 保护项，请稍候…", FCardSub, Theme.Hex("#BBD9D0"), Theme.R(card.X + 24, card.Y + 43, card.Width - 174, 20), StringAlignment.Near, StringAlignment.Center, false, true);
        }
        else
        {
            Theme.DrawText(g, $"已选 {selected} 个程序", Theme.F(21, FontStyle.Bold), Ink, Theme.R(card.X + 24, card.Y + 12, 260, 32), StringAlignment.Near, StringAlignment.Center, false, false);
            string summary = $"运行中 {_scan.Programs.Count} 个 · 可选择 {selectableCount} 个";
            if (_settings.AdvancedMode) summary += "（高级模式已开启）";
            else if (advancedLockedCount > 0) summary += $" · 默认禁用 {advancedLockedCount} 个（可在设置中解禁）";
            summary += $" · 核心永久保护 {alwaysLockedCount} 个 · 勾选自动保存";
            Theme.DrawText(g, summary, FCardSub, _settings.AdvancedMode ? Orange : Muted, Theme.R(card.X + 24, card.Y + 43, card.Width - 174, 20), StringAlignment.Near, StringAlignment.Center, false, true);
        }
        var selectable = _scan.Programs.Where(p => !p.Locked).ToList();
        bool allSelected = selectable.Count > 0 && selectable.All(p => p.Selected);
        PaintSmallButton(g, SelectAllRect, allSelected ? "取消全选" : "全选", _hoverSelectAll, enabled: !_busy && !_refreshing && selectable.Count > 0);
        PaintSmallButton(g, RefreshRect, _refreshing ? "扫描中" : (_busy ? "处理中" : "刷新扫描"), _hoverRefresh, enabled: !_busy && !_refreshing, spinnerAngle: _refreshing ? _spinAngle : -1);
        if (!_refreshing && !string.IsNullOrEmpty(_refreshFeedback))
        {
            Color fb = _refreshFeedbackError ? Orange : Mint;
            float pillW = 360f;
            var pill = Theme.R(SelectAllRect.X - 10 - pillW, card.Y + 13, pillW, 30);
            Theme.FillRound(g, A(fb, 22), pill, 15);
            Theme.StrokeRound(g, A(fb, 72), RectangleF.Inflate(pill, -0.5f, -0.5f), 15, 1f);
            Theme.DrawText(g, _refreshFeedback, FCardSub, fb, Theme.R(pill.X + 10, pill.Y - 0.5f, pill.Width - 20, pill.Height), StringAlignment.Center, StringAlignment.Center, false, true);
        }
        float hx = card.X + 24, hy = card.Y + 66;
        float headerRw = MainW - 36, headerRx = card.X + 18;
        float hMemRight = headerRx + headerRw * 0.58f;
        Theme.DrawText(g, "程序", FCardSub, Subtle, Theme.R(hx + 88, hy, 260, 18), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, "私有提交", FCardSub, Subtle, Theme.R(hMemRight - 104, hy, 104, 18), StringAlignment.Far, StringAlignment.Center, false, false);
        Theme.DrawText(g, "类型", FCardSub, Subtle, Theme.R(headerRx + headerRw * 0.618f, hy, 120, 18), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, "本次动作", FCardSub, Subtle, Theme.R(card.Right - 198, hy, 162, 18), StringAlignment.Far, StringAlignment.Center, false, false);
        float rowsTop = ProgramRowsTop; int visible = VisibleProgramRows();
        for (int k = 0; k < visible; k++)
        {
            int idx = _programScroll + k; if (idx >= _scan.Programs.Count) break;
            var p = _scan.Programs[idx];
            float rx = MainX + 18, ry = rowsTop + k * 52, rw = MainW - 36, rh = 48;
            float memRight = rx + rw * 0.58f, memLeft = memRight - 110, catX = rx + rw * 0.618f, statusLeft = rx + rw - 180, nameW = Math.Max(110, memLeft - (rx + 88) - 8);
            bool hov = idx == _hoverRow && CanEdit && !p.Locked;
            Color rowBg = p.Locked ? Theme.Hex("#152829") : p.RequiresAdvanced ? (hov ? Theme.Hex("#3B3428") : Theme.Hex("#282D27")) : hov ? RowHover : RowBg;
            Theme.FillRound(g, rowBg, Theme.R(rx, ry, rw, rh), 13);
            Color ac; try { ac = Theme.Hex(string.IsNullOrWhiteSpace(p.Accent) ? "#52E4B8" : p.Accent); } catch { ac = Mint; }
            var cb = Theme.R(rx + 15, ry + 15, 18, 18);
            if (p.Locked)
            {
                Theme.FillRound(g, Theme.Hex("#233D3C"), cb, 5);
                using var lockPen = new Pen(Theme.Hex("#7FA7A0"), 1.45f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawArc(lockPen, cb.X + 4.5f, cb.Y + 3f, 9f, 10f, 180, 180);
                g.DrawLine(lockPen, cb.X + 4.5f, cb.Y + 7.5f, cb.X + 4.5f, cb.Y + 10f);
                g.DrawLine(lockPen, cb.X + 13.5f, cb.Y + 7.5f, cb.X + 13.5f, cb.Y + 10f);
                Theme.FillRound(g, Theme.Hex("#7FA7A0"), Theme.R(cb.X + 4f, cb.Y + 9f, 10f, 7f), 2);
            }
            else if (p.Selected)
            {
                Color selectedFill = p.RequiresAdvanced ? Orange : Mint;
                Theme.FillRound(g, CanEdit ? selectedFill : A(selectedFill, 150), cb, 5);
                using var tick = new Pen(Theme.Hex("#06251E"), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                g.DrawLines(tick, new[] { new PointF(rx + 19.2f, ry + 24.1f), new PointF(rx + 22.8f, ry + 27.6f), new PointF(rx + 28.4f, ry + 20.8f) });
            }
            else Theme.StrokeRound(g, p.RequiresAdvanced ? (hov ? Orange : Theme.Hex("#A78458")) : hov ? Theme.Hex("#7FA9A0") : Theme.Hex("#496963"), cb, 5, 1.3f);
            Theme.FillRound(g, A(ac, p.Locked ? 20 : 31), Theme.R(rx + 46, ry + 9, 30, 30), 10);
            Theme.DrawText(g, p.Glyph, FRowBold, p.Locked ? Subtle : ac, Theme.R(rx + 46, ry + 8.5f, 30, 30), StringAlignment.Center, StringAlignment.Center, false, false);
            Theme.DrawText(g, p.DisplayName, FListName, p.Locked ? Muted : Ink, Theme.R(rx + 88, ry + 5.5f, nameW, 20), StringAlignment.Near, StringAlignment.Center, false, true);
            string detail = !string.IsNullOrEmpty(p.LockReason) ? p.LockReason : p.Detail;
            Theme.DrawText(g, detail, FListSmall, p.RequiresAdvanced && !p.Locked ? Theme.Hex("#E0B679") : Subtle, Theme.R(rx + 88, ry + 24, nameW, 17), StringAlignment.Near, StringAlignment.Center, false, true);
            long shown = p.PrivateBytes > 0 ? p.PrivateBytes : p.WorkingSetBytes;
            Theme.DrawText(g, Format.Bytes(shown), FRegular, p.Locked ? Subtle : Theme.Hex("#D4E6E0"), Theme.R(memLeft, ry, 110, rh), StringAlignment.Far, StringAlignment.Center, false, false);
            var catSize = g.MeasureString(p.Category, FListSmall, 200, StringFormat.GenericTypographic);
            float catMax = Math.Max(70, statusLeft - catX - 12);
            float pillW = Math.Min(catMax, Math.Max(52, catSize.Width + 18));
            Theme.FillRound(g, p.RequiresAdvanced && !p.Locked ? Theme.Hex("#463A29") : p.Locked ? Theme.Hex("#1A3031") : Theme.Hex("#223C3D"), Theme.R(catX, ry + 13.5f, pillW, 21), 8);
            Theme.DrawText(g, p.Category, FListSmall, p.RequiresAdvanced && !p.Locked ? Theme.Hex("#FFD08A") : p.Locked ? Subtle : Theme.Hex("#A9CEC6"), Theme.R(catX, ry + 13.0f, pillW, 21), StringAlignment.Center, StringAlignment.Center, false, true);
            var st = ProgramStatus(p);
            Theme.DrawText(g, st.text, FRowBold, st.color, Theme.R(statusLeft, ry, 162, rh), StringAlignment.Far, StringAlignment.Center, false, true);
        }
        var scrollbar = ProgramScrollGeometry();
        if (scrollbar.Max > 0)
        {
            Theme.FillRound(g, Theme.Hex("#1C3637"), scrollbar.Track, 4);
            Color thumbColor = _draggingProgramScroll ? Mint : _hoverProgramScroll ? Theme.Hex("#99DDCC") : Theme.Hex("#70A99E");
            Theme.FillRound(g, thumbColor, scrollbar.Thumb, 4);
        }
    }

    private static void PaintSmallButton(Graphics g, RectangleF r, string caption, bool hover, bool enabled = true, int spinnerAngle = -1)
    {
        bool spinning = spinnerAngle >= 0;
        Color bg = spinning ? Theme.Hex("#214846") : !enabled ? Theme.Hex("#1B3031") : hover ? Theme.Hex("#2E5150") : Theme.Hex("#223E3F");
        Color border = spinning ? A(Mint, 160) : !enabled ? Theme.Hex("#294344") : hover ? A(Mint, 125) : Theme.Hex("#3A6060");
        Theme.FillRound(g, bg, r, 10); Theme.StrokeRound(g, border, RectangleF.Inflate(r, -0.5f, -0.5f), 10, 1f);
        if (spinning)
        {
            var sr = Theme.R(r.X + 12, r.Y + r.Height / 2f - 5f, 10, 10);
            using var spin = new Pen(Mint, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(spin, sr.X, sr.Y, sr.Width, sr.Height, spinnerAngle, 250);
            Theme.DrawText(g, caption, FRowBold, Mint, Theme.R(r.X + 9, r.Y - 0.5f, r.Width - 4, r.Height), StringAlignment.Center, StringAlignment.Center, false, false);
        }
        else Theme.DrawText(g, caption, FRowBold, !enabled ? Subtle : hover ? Mint : Theme.Hex("#D9EBE5"), r, StringAlignment.Center, StringAlignment.Center, false, false);
    }

    // ------------------------------------------------------------------ history page
    private List<HistoryRow> HistoryRows()
    {
        if (_historyRows != null) return _historyRows;
        var rows = new List<HistoryRow>();
        try
        {
            if (Directory.Exists(AppPaths.HistoryDirectory))
            {
                foreach (string file in Directory.GetFiles(AppPaths.HistoryDirectory, "session-*.json").OrderByDescending(File.GetLastWriteTimeUtc).Take(8))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(File.ReadAllText(file)); var root = doc.RootElement;
                        DateTime started = root.TryGetProperty("StartedUtc", out var st) && st.TryGetDateTime(out var dt) ? dt.ToLocalTime() : File.GetLastWriteTime(file);
                        int programs = 0, re = 0;
                        if (root.TryGetProperty("Programs", out var ps) && ps.ValueKind == JsonValueKind.Array)
                            foreach (var p in ps.EnumerateArray()) if (p.TryGetProperty("KilledCount", out var kc) && kc.GetInt32() > 0) programs++;
                        if (root.TryGetProperty("BlockedRespawns", out var br)) re = br.GetInt32();
                        rows.Add(new HistoryRow { Started = started, Programs = programs, Recloses = re });
                    }
                    catch { }
                }
            }
        }
        catch (Exception ex) { AppLog.Warn("读取历史记录失败: " + ex.Message); }
        _historyRows = rows; return rows;
    }

    private void PaintHistory(Graphics g)
    {
        var card = Theme.R(MainX, TopY, MainW, PageBottom - TopY);
        Theme.FillRound(g, Card, card, 20); Theme.StrokeRound(g, CardLine, RectangleF.Inflate(card, -0.5f, -0.5f), 20, 1f);
        Theme.DrawText(g, "会话历史", Theme.F(21, FontStyle.Bold), Ink, Theme.R(card.X + 24, card.Y + 14, 260, 32), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, "每次解除限制后归档；当前活动会话不会在这里重复列出。", FSmall, Muted, Theme.R(card.X + 24, card.Y + 48, 470, 20), StringAlignment.Near, StringAlignment.Center, false, false);
        PaintSmallButton(g, HistoryLogsRect, "打开日志文件夹", _hoverHistoryLogs);
        PaintSmallButton(g, HistoryDataRect, "打开数据目录", _hoverHistoryData);
        var rows = HistoryRows();
        float ry = card.Y + 98;
        using (var sep = new Pen(A(Color.White, 16), 1f)) g.DrawLine(sep, card.X + 24, ry, card.Right - 24, ry);
        ry += 12;
        if (rows.Count == 0) Theme.DrawText(g, "暂无已归档的历史会话。完成一次清场并手动解除后，这里会出现记录。", FRegular, Subtle, Theme.R(card.X + 24, ry + 34, card.Width - 48, 30), StringAlignment.Near, StringAlignment.Center, false, false);
        foreach (var h in rows)
        {
            Theme.FillRound(g, RowBg, Theme.R(card.X + 18, ry, card.Width - 36, 53), 13);
            using (var dot = new SolidBrush(h.Recloses > 0 ? Orange : Mint)) g.FillEllipse(dot, card.X + 38, ry + 22, 8, 8);
            Theme.DrawText(g, h.Started.ToString("yyyy-MM-dd  HH:mm:ss"), FListName, Ink, Theme.R(card.X + 62, ry + 3, 250, 46), StringAlignment.Near, StringAlignment.Center, false, false);
            Theme.DrawText(g, $"关闭 {h.Programs} 个程序", FSmall, Theme.Hex("#C5DBD5"), Theme.R(card.X + 330, ry + 3, 170, 46), StringAlignment.Near, StringAlignment.Center, false, false);
            Theme.DrawText(g, h.Recloses > 0 ? $"守卫再次关闭 {h.Recloses} 次" : "无重复重启", FSmall, h.Recloses > 0 ? Orange : Muted, Theme.R(card.X + 500, ry + 3, 220, 46), StringAlignment.Near, StringAlignment.Center, false, false);
            Theme.DrawText(g, "已手动解除", FRowBold, Mint, Theme.R(card.Right - 156, ry + 3, 126, 46), StringAlignment.Far, StringAlignment.Center, false, false);
            ry += 61;
        }
        Theme.DrawText(g, "提示：日志里记录了真实的清理、恢复与熔断事件；本页只显示本机已解除的会话。", FCardSub, Subtle, Theme.R(card.X + 24, card.Bottom - 47, card.Width - 48, 24), StringAlignment.Near, StringAlignment.Center, false, true);
    }

    // ------------------------------------------------------------------ rules page
    private void PaintRules(Graphics g)
    {
        float w = (MainW - 16) / 2f, h = 320f, gap = 16f;
        PaintRuleCard(g, MainX, TopY, w, h, "手动选择 · 全部可见", Mint, "扫描会列出当前运行的全部程序（同一程序的多个进程合并显示）。未锁定的普通程序默认不勾选，点击行即可切换，勾选状态自动保存。\n\n清单右上角可一键「全选」全部当前可选项，再点一次「取消全选」；不会选中任何仍被锁定的项目。");
        PaintRuleCard(g, MainX + w + gap, TopY, w, h, "锁定保护 · 高级模式可选", Theme.Hex("#56B8FF"), "默认禁用：OEM/硬件辅助、可选 Windows 组件、商店组件等。可在设置开启高级模式后手动解禁为橙色可选行；开启本身不会自动勾选，关闭高级模式会清空这些选择。\n\n永久保护：Windows 内核、桌面外壳、核心服务、Defender 与 GameClear 自身，高级模式也不能解除。");
        PaintRuleCard(g, MainX, TopY + h + gap, w, VH - 32 - (TopY + h + gap), "清场后处理 · 点选切换", Orange, "仪表盘可选「只关一次」：清场后不追关，允许你手动重开；或「持续屏蔽」：普通用户程序若异常自动重启，最多再关闭 2 次，随后标记为“自动重启 · 已放行”。\n\n服务型、覆盖层、远程控制、AI 助手及模拟器等始终只尝试关闭一次。");
        PaintRuleCard(g, MainX + w + gap, TopY + h + gap, w, VH - 32 - (TopY + h + gap), "解除限制 · 只恢复系统", Purple, "解除只会停止守卫、还原原来的电源方案与游戏模式。\n\n不会自动打开任何被关闭的程序，是否重新打开、什么时候打开完全由你决定。\n\n强制结束不会恢复未保存内容。");
    }

    private static void PaintRuleCard(Graphics g, float x, float y, float w, float h, string title, Color accent, string body)
    {
        var card = Theme.R(x, y, w, h);
        Theme.FillRound(g, Card, card, 20); Theme.StrokeRound(g, CardLine, RectangleF.Inflate(card, -0.5f, -0.5f), 20, 1f);
        Theme.FillRound(g, accent, Theme.R(x + 24, y + 23, 4, 22), 2);
        Theme.DrawText(g, title, Theme.F(21, FontStyle.Bold), Ink, Theme.R(x + 40, y + 16, w - 64, 36), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, body, FSub, Theme.Hex("#C0D3CE"), Theme.R(x + 24, y + 66, w - 48, h - 88), StringAlignment.Near, StringAlignment.Near, wrap: true, ellipsis: false);
    }

    // ------------------------------------------------------------------ settings page
    private void PaintSettings(Graphics g)
    {
        var card = Theme.R(MainX, TopY, MainW, PageBottom - TopY);
        Theme.FillRound(g, Card, card, 20); Theme.StrokeRound(g, CardLine, RectangleF.Inflate(card, -0.5f, -0.5f), 20, 1f);
        Theme.DrawText(g, "守卫设置", Theme.F(18, FontStyle.Bold), Ink, Theme.R(card.X + 36, card.Y + 25, 260, 30), StringAlignment.Near, StringAlignment.Center, false, false);
        var gr = SettingsGuardRow();
        bool on = _settings.GuardRespawns;
        Theme.FillRound(g, _hoverSettingsGuard && CanEdit ? RowHover : RowBg, gr, 15);
        Theme.DrawText(g, "持续屏蔽自动重启", Theme.F(17, FontStyle.Bold), Ink, Theme.R(gr.X + 22, gr.Y + 12, 340, 26), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, on ? "普通程序异常重启时由守卫处理；30 秒内累计 2 次即熔断放行。" : "只在开启游戏模式时关闭一次；后续重启不再处理。", FSmall, Muted, Theme.R(gr.X + 22, gr.Y + 40, 610, 21), StringAlignment.Near, StringAlignment.Center, false, true);
        var sw = Theme.R(gr.Right - 92, gr.Y + 23, 56, 30);
        Theme.FillRound(g, on ? (CanEdit ? Mint : A(Mint, 145)) : Theme.Hex("#365252"), sw, 15);
        float kx = on ? sw.X + 29 : sw.X + 3;
        using (var kb = new SolidBrush(on ? Theme.Hex("#06251E") : Theme.Hex("#C6D9D4"))) g.FillEllipse(kb, kx, sw.Y + 4, 22, 22);
        Theme.DrawText(g, on ? "已开启" : "已关闭", FCardSub, on ? Mint : Muted, Theme.R(gr.Right - 170, gr.Y + 6, 68, 20), StringAlignment.Far, StringAlignment.Center, false, false);
        // Advanced Mode: explicit opt-in to unlock default-disabled OEM/optional rows.
        var ar = SettingsAdvancedRow();
        bool advOn = _settings.AdvancedMode;
        Theme.FillRound(g, _hoverSettingsAdvanced && CanEdit ? Theme.Hex("#3A3328") : RowBg, ar, 15);
        if (advOn) Theme.StrokeRound(g, A(Orange, 95), RectangleF.Inflate(ar, -0.5f, -0.5f), 15, 1f);
        Theme.DrawText(g, "高级模式 · 解禁默认禁用项", Theme.F(17, FontStyle.Bold), advOn ? Theme.Hex("#FFD08A") : Ink, Theme.R(ar.X + 22, ar.Y + 9, 430, 26), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, advOn ? "已解禁 OEM/硬件辅助与可选组件；内核、桌面外壳、Defender 仍永久保护。" : "默认关闭。开启后可手动勾选默认禁用项，不会自动选中任何程序。", FSmall, advOn ? Theme.Hex("#DDBD8C") : Muted, Theme.R(ar.X + 22, ar.Y + 35, 610, 21), StringAlignment.Near, StringAlignment.Center, false, true);
        var asw = Theme.R(ar.Right - 92, ar.Y + 18, 56, 30);
        Theme.FillRound(g, advOn ? (CanEdit ? Orange : A(Orange, 145)) : Theme.Hex("#365252"), asw, 15);
        float akx = advOn ? asw.X + 29 : asw.X + 3;
        using (var akb = new SolidBrush(advOn ? Theme.Hex("#2B1A08") : Theme.Hex("#C6D9D4"))) g.FillEllipse(akb, akx, asw.Y + 4, 22, 22);
        Theme.DrawText(g, advOn ? "已开启" : "已关闭", FCardSub, advOn ? Orange : Muted, Theme.R(ar.Right - 170, ar.Y + 2, 68, 20), StringAlignment.Far, StringAlignment.Center, false, false);
        using (var sep = new Pen(A(Color.White, 16), 1f)) g.DrawLine(sep, card.X + 24, 350, card.Right - 24, 350);
        Theme.DrawText(g, "窗口与快捷键", Theme.F(18, FontStyle.Bold), Ink, Theme.R(card.X + 36, 360, 300, 30), StringAlignment.Near, StringAlignment.Center, false, false);
        (string, string)[] rows =
        [
            ("再次启动", "唤起当前已运行的清场窗口（单控制器）"),
            ("最小化按钮", "正常进入任务栏；托盘图标继续常驻可找回"),
            ("全局热键", _hotkeyOk ? "Ctrl + Alt + G　随时清场 / 解除限制" : "未注册 · 可使用托盘图标或再次启动找回")
        ];
        float ry = 404;
        foreach (var row in rows)
        {
            Theme.DrawText(g, row.Item1, FRegular, Muted, Theme.R(card.X + 38, ry, 140, 30), StringAlignment.Near, StringAlignment.Center, false, false);
            Theme.DrawText(g, row.Item2, FRegular, Theme.Hex("#D7E8E2"), Theme.R(card.X + 178, ry, card.Width - 216, 30), StringAlignment.Far, StringAlignment.Center, false, true);
            ry += 34;
        }
        using (var sep = new Pen(A(Color.White, 16), 1f)) g.DrawLine(sep, card.X + 24, 518, card.Right - 24, 518);
        Theme.DrawText(g, "数据、更新与诊断", Theme.F(18, FontStyle.Bold), Ink, Theme.R(card.X + 36, 526, 360, 30), StringAlignment.Near, StringAlignment.Center, false, false);
        PaintSmallButton(g, SettingsLogsRect, "打开日志文件夹", _hoverSettingsLogs);
        PaintSmallButton(g, SettingsDataRect, "打开数据目录", _hoverSettingsData);
        PaintSmallButton(g, SettingsUpdateRect, _checkingUpdate ? "检查中…" : _downloadingUpdate ? "正在更新…" : "检查更新", _hoverSettingsUpdate, enabled: !_checkingUpdate && !_busy && !_refreshing);
        PaintSmallButton(g, SettingsThemeRect, "配色主题", _hoverSettingsTheme);
        using (var sep = new Pen(A(Color.White, 16), 1f)) g.DrawLine(sep, card.X + 24, 646, card.Right - 24, 646);
        Theme.DrawText(g, "清场 GameClear  v0.9.1", Theme.F(16, FontStyle.Bold), Theme.Hex("#D4E8E1"), Theme.R(card.X + 36, 665, 350, 26), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, "本地运行 · 不上传数据 · 可随时手动解除限制", FSmall, Muted, Theme.R(card.X + 36, 695, 620, 22), StringAlignment.Near, StringAlignment.Center, false, false);
        Theme.DrawText(g, "程序设置保存在当前用户的本地应用数据目录", FSmall, Subtle, Theme.R(card.Right - 390, 680, 354, 24), StringAlignment.Far, StringAlignment.Center, false, true);
    }

    // ------------------------------------------------------------------ icons + tray colors
    private static Icon BuildAppIcon()
    {
        using var bmp = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
            var rect = new RectangleF(2, 2, 60, 60);
            using var grad = new LinearGradientBrush(rect, Theme.Hex("#7BFFD6"), Theme.Hex("#16BDD6"), 45f);
            using var path = Theme.Round(rect, 18); g.FillPath(grad, path);
            using var bolt = new SolidBrush(Theme.Hex("#06201B"));
            g.FillPolygon(bolt, new[] { new PointF(39f, 9f), new PointF(14f, 36f), new PointF(29f, 36f), new PointF(24f, 55f), new PointF(51f, 26f), new PointF(35f, 26f) });
        }
        IntPtr h = bmp.GetHicon();
        try { using var temp = Icon.FromHandle(h); return (Icon)temp.Clone(); }
        finally { NativeUi.DestroyIcon(h); }
    }

    private sealed class TealMenuRenderer : ToolStripProfessionalRenderer
    {
        internal TealMenuRenderer() : base(new TealColors()) { RoundedEdges = false; }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var rect = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
            using var b = new SolidBrush(e.Item.Selected ? Theme.Hex("#2C4C4D") : Theme.Hex("#1C3536"));
            e.Graphics.FillRectangle(b, rect);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(Theme.Hex("#365657"), 1); e.Graphics.DrawLine(pen, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2);
        }
        private sealed class TealColors : ProfessionalColorTable
        {
            public override Color MenuBorder => Theme.Hex("#365657");
            public override Color MenuItemBorder => Color.Transparent;
            public override Color ToolStripDropDownBackground => Theme.Hex("#1C3536");
            public override Color ImageMarginGradientBegin => Theme.Hex("#1C3536");
            public override Color ImageMarginGradientMiddle => Theme.Hex("#1C3536");
            public override Color ImageMarginGradientEnd => Theme.Hex("#1C3536");
        }
    }
}
