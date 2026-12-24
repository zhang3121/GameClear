using System.Diagnostics;
using System.Text.Json;

namespace GameClear.Core;

public enum SessionState
{
    Idle,
    Active,
    Restoring
}

public sealed class StartResult
{
    public int ProgramsClosed { get; set; }
    public int ProcessesClosed { get; set; }
    public List<string> Notes { get; set; } = [];
}

/// <summary>
/// Owns the one-click game session: close selected programs, guard against
/// respawns, persist a journal, and restore on explicit user request only.
/// </summary>
public sealed class SessionEngine : IDisposable
{
    private readonly object _gate = new();
    private readonly AppSettings _settings;
    private readonly bool _applySystemTweaks;
    private readonly HostProtectionContext? _hostProtection;
    private readonly JsonSerializerOptions _json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    private System.Threading.Timer? _guardTimer;
    private int _guardBusy;
    private SessionJournal? _pendingRecovery;
    private bool _disposed;

    public SessionState State { get; private set; } = SessionState.Idle;
    public SessionJournal? Journal { get; private set; }
    public SessionJournal? PendingRecovery => _pendingRecovery;
    public bool GuardRunning => _guardTimer != null && State == SessionState.Active;
    public event EventHandler? Changed;

    public SessionEngine(AppSettings settings, bool applySystemTweaks = true, HostProtectionContext? hostProtection = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _applySystemTweaks = applySystemTweaks;
        _hostProtection = hostProtection;
        LoadPendingJournal();
    }

    private void LoadPendingJournal()
    {
        try
        {
            if (!File.Exists(AppPaths.SessionFile)) return;
            var pending = JsonSerializer.Deserialize<SessionJournal>(File.ReadAllText(AppPaths.SessionFile), _json);
            if (pending == null || !string.Equals(pending.State, "Active", StringComparison.OrdinalIgnoreCase)) return;
            if (IsOwnerStillAlive(pending)) return; // Another live copy owns this session.
            _pendingRecovery = pending;
            AppLog.Warn($"找到未解除的历史会话（{pending.StartedUtc.ToLocalTime():yyyy-MM-dd HH:mm}），等待用户恢复");
        }
        catch (Exception ex)
        {
            AppLog.Error("读取会话日志失败", ex);
        }
    }

    private static bool IsOwnerStillAlive(SessionJournal journal)
    {
        try
        {
            using var owner = Process.GetProcessById(journal.OwnerPid);
            return !owner.HasExited && string.Equals(owner.ProcessName, journal.OwnerName, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public StartResult Start(IReadOnlyList<ProgramInfo> chosen)
    {
        StartResult result = new();
        List<ClosedProgram> planned;
        lock (_gate)
        {
            if (State != SessionState.Idle) throw new InvalidOperationException("已经有正在运行的游戏会话。");
            if (_pendingRecovery != null) throw new InvalidOperationException("上次会话尚未解除，请先恢复。");
            var selected = chosen.Where(p => p.Selected && !p.Locked).ToList();
            if (selected.Count == 0) throw new InvalidOperationException("当前没有可清场的程序。");

            var myself = Process.GetCurrentProcess();
            var journal = new SessionJournal
            {
                State = "Active",
                StartedUtc = DateTime.UtcNow,
                OwnerPid = myself.Id,
                OwnerName = myself.ProcessName,
                GuardRespawns = _settings.GuardRespawns,
                WorkingSetBefore = selected.Sum(p => p.WorkingSetBytes)
            };
            journal.AvailableMemoryBefore = NativeMethods.ReadMemory().AvailableBytes;
            var gpu = MetricsService.ReadGpu();
            journal.GpuUsedBefore = gpu.Available ? gpu.UsedMb : 0;
            planned = selected.Select(p => new ClosedProgram
            {
                Id = p.Id,
                DisplayName = p.DisplayName,
                ProcessNames = p.ProcessNames.Select(ProcessScanner.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                Guard = p.Guard,
                Relaunch = p.Relaunch,
                RelaunchProcess = p.RelaunchProcess,
                RelaunchPath = p.RelaunchPath,
                WorkingSetBytes = p.WorkingSetBytes
            }).ToList();
            journal.Programs = planned;

            // Persist the intent before the first destructive action so a crash
            // mid-session still leaves enough information for recovery.
            Journal = journal;
            SaveJournal();

            if (_applySystemTweaks)
            {
                var snapshot = PowerManager.Capture();
                journal.System = snapshot;
                var applied = PowerManager.Apply(snapshot);
                result.Notes.AddRange(applied.Notes);
                AppLog.Info("System tweaks: " + string.Join("; ", applied.Notes));
            }
        }

        int closedPrograms = 0;
        int closedProcesses = 0;
        foreach (var entry in planned.OrderByDescending(p => p.WorkingSetBytes))
        {
            var (pids, bytes) = TerminateNames(entry.ProcessNames);
            entry.Pids = pids;
            entry.KilledCount = pids.Count;
            entry.WorkingSetBytes = bytes > 0 ? bytes : entry.WorkingSetBytes;
            if (pids.Count > 0)
            {
                closedPrograms++;
                closedProcesses += pids.Count;
                AppLog.Info($"Cleared [{entry.DisplayName}] pids={string.Join(",", pids)} ws={Format.Bytes(bytes)}");
            }
            else
            {
                AppLog.Warn($"No process closed for [{entry.DisplayName}] (may have exited already)");
            }
            lock (_gate) SaveJournal();
        }

        lock (_gate)
        {
            State = SessionState.Active;
            if (_settings.GuardRespawns)
            {
                _guardTimer = new System.Threading.Timer(_ => GuardSweep(), null, 1200, 1200);
            }
            SaveJournal();
            result.ProgramsClosed = closedPrograms;
            result.ProcessesClosed = closedProcesses;
            AppLog.Info($"Session started: closed {closedPrograms} programs / {closedProcesses} processes; guard={_settings.GuardRespawns}");
        }
        RaiseChanged();
        return result;
    }

    private void GuardSweep()
    {
        if (Interlocked.Exchange(ref _guardBusy, 1) != 0) return;
        try
        {
            bool changed = false;
            lock (_gate)
            {
                if (State != SessionState.Active || Journal == null || !_settings.GuardRespawns || _disposed) return;
                foreach (var entry in Journal.Programs.Where(p => p.Guard && !p.GuardSuppressed))
                {
                    var (pids, _) = TerminateNames(entry.ProcessNames);
                    if (pids.Count > 0)
                    {
                        RecordRecloseLocked(entry, pids.Count);
                        changed = true;
                        if (entry.GuardSuppressed)
                            AppLog.Warn($"Guard breaker tripped for [{entry.DisplayName}]: it auto-restarted {entry.RecloseCount} times; releasing it instead of fighting");
                        else
                            AppLog.Info($"Session guard re-closed [{entry.DisplayName}] count={pids.Count}");
                    }
                }
                if (changed) SaveJournal();
            }
            if (changed) RaiseChanged();
        }
        catch (Exception ex)
        {
            AppLog.Error("会话守卫异常", ex);
        }
        finally
        {
            Interlocked.Exchange(ref _guardBusy, 0);
        }
    }

    /// <summary>Test hook: run one guard sweep synchronously.</summary>
    public int RunGuardSweepNow()
    {
        lock (_gate)
        {
            if (State != SessionState.Active || Journal == null || !_settings.GuardRespawns) return 0;
            int total = 0;
            foreach (var entry in Journal.Programs.Where(p => p.Guard && !p.GuardSuppressed))
            {
                int n = TerminateNames(entry.ProcessNames).Pids.Count;
                if (n > 0)
                {
                    RecordRecloseLocked(entry, n);
                    total += n;
                }
            }
            if (total > 0) SaveJournal();
            return total;
        }
    }

    /// <summary>
    /// A respawning program can be automatically restarted by a Windows service,
    /// OEM agent or shell hook. Re-killing it forever burns CPU and makes the PC
    /// stutter. Allow at most two re-closes within a 30-second window (the first
    /// close at session start does not count), then let it run for this session.
    /// Must be called while holding _gate.
    /// </summary>
    private void RecordRecloseLocked(ClosedProgram entry, int count)
    {
        DateTime now = DateTime.UtcNow;
        if (entry.LastRecloseUtc.HasValue && now - entry.LastRecloseUtc.Value > TimeSpan.FromSeconds(30))
            entry.RecloseCount = 0;
        entry.RecloseCount += count;
        entry.LastRecloseUtc = now;
        if (Journal != null) Journal.BlockedRespawns += count;
        if (entry.RecloseCount >= 2) entry.GuardSuppressed = true;
    }

    /// <summary>Restore a journal left behind by an abnormally terminated process.</summary>
    public RestoreResult RestoreRecovered()
    {
        lock (_gate)
        {
            if (_pendingRecovery == null) throw new InvalidOperationException("没有待恢复的历史会话。");
            Journal = _pendingRecovery;
            _pendingRecovery = null;
            State = SessionState.Active;
        }
        return Restore();
    }

    public RestoreResult Restore()
    {
        SessionJournal? journal;
        lock (_gate)
        {
            if (State != SessionState.Active || Journal == null) throw new InvalidOperationException("当前没有已开启的会话。");
            State = SessionState.Restoring;
            _guardTimer?.Change(Timeout.Infinite, Timeout.Infinite);
            _guardTimer?.Dispose();
            _guardTimer = null;
            journal = Journal;
        }
        RaiseChanged();
        var result = new RestoreResult();
        try
        {
            if (journal.System != null)
            {
                var restored = PowerManager.Restore(journal.System);
                result.SettingsRestored = restored.Success;
                result.Notes.AddRange(restored.Notes);
            }
            else
            {
                result.SettingsRestored = true;
            }

            foreach (var entry in journal.Programs)
            {
                if (entry.KilledCount <= 0) continue;
            if (!entry.Relaunch)
            {
                result.Notes.Add($"{entry.DisplayName} 不自动重开，需要时请手动启动");
                continue;
            }
                if (AnyRunning(entry.ProcessNames))
                {
                    result.Notes.Add($"{entry.DisplayName} 已经在运行");
                    continue;
                }
                if (string.IsNullOrWhiteSpace(entry.RelaunchPath) || !File.Exists(entry.RelaunchPath))
                {
                    result.FailedToReopen.Add(entry.DisplayName);
                    AppLog.Warn($"Relaunch path missing for [{entry.DisplayName}]: {entry.RelaunchPath}");
                    continue;
                }
                try
                {
                    var psi = new ProcessStartInfo(entry.RelaunchPath)
                    {
                        UseShellExecute = true,
                        WorkingDirectory = Path.GetDirectoryName(entry.RelaunchPath) ?? ""
                    };
                    var started = Process.Start(psi);
                    if (started != null)
                    {
                        result.Reopened.Add(entry.DisplayName);
                        AppLog.Info($"Reopened [{entry.DisplayName}] {entry.RelaunchPath}");
                    }
                    else result.FailedToReopen.Add(entry.DisplayName);
                }
                catch (Exception ex)
                {
                    result.FailedToReopen.Add(entry.DisplayName);
                    AppLog.Error($"Relaunch failed [{entry.DisplayName}]", ex);
                }
            }
            AppLog.Info($"Session restored: reopened={result.Reopened.Count}, failed={result.FailedToReopen.Count}, settings={result.SettingsRestored}");
        }
        catch (Exception ex)
        {
            result.Error = ex.Message;
            AppLog.Error("恢复会话时出错", ex);
        }
        finally
        {
            lock (_gate)
            {
                ArchiveJournal(journal);
                Journal = null;
                State = SessionState.Idle;
            }
            RaiseChanged();
        }
        return result;
    }

    private static bool AnyRunning(IEnumerable<string> names)
    {
        foreach (string name in names)
        {
            try
            {
                var found = Process.GetProcessesByName(name);
                bool any = found.Any(p => { try { return !p.HasExited; } catch { return false; } finally { p.Dispose(); } });
                if (any) return true;
            }
            catch { }
        }
        return false;
    }

    private (List<int> Pids, long FreedWorkingSet) TerminateNames(IEnumerable<string> names)
    {
        var protectedPids = NativeMethods.GetSelfAndAncestorPids();
        if (_hostProtection != null) protectedPids.UnionWith(_hostProtection.GetAlivePids());
        var normalized = names.Select(ProcessScanner.Normalize)
            .Where(n => !string.IsNullOrWhiteSpace(n) && n.Length <= 200)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (normalized.Count == 0) return ([], 0);
        var parentMap = NativeMethods.GetParentProcessIds();
        var pids = new List<int>();
        long freed = 0;

        // Never kill a whole tree that contains this process, an ancestor, or an
        // inherited host identity. Check this before touching any member.
        bool touchesProtected = false;
        foreach (int pid in protectedPids)
        {
            int cursor = pid;
            for (int depth = 0; depth < 64; depth++)
            {
                if (!parentMap.TryGetValue(cursor, out int parent) || parent <= 0 || parent == cursor) break;
                try
                {
                    using var ancestor = Process.GetProcessById(parent);
                    if (normalized.Contains(ProcessScanner.Normalize(ancestor.ProcessName)))
                    {
                        touchesProtected = true;
                        break;
                    }
                }
                catch { }
                cursor = parent;
            }
            if (touchesProtected) break;
        }

        var candidates = new Dictionary<int, long>();
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (proc.Id <= 4) continue;
                string name = ProcessScanner.Normalize(proc.ProcessName);
                if (!normalized.Contains(name)) continue;
                if (protectedPids.Contains(proc.Id)) { touchesProtected = true; continue; }
                if (proc.HasExited) continue;
                long ws = 0;
                try { ws = proc.WorkingSet64; } catch { }
                candidates[proc.Id] = ws;
            }
            catch { }
            finally { proc.Dispose(); }
        }
        if (touchesProtected)
        {
            AppLog.Warn("Skipped closing a process group because it contains GameClear's host or a protected identity: " + string.Join(",", normalized));
            return (pids, freed);
        }
        if (candidates.Count == 0) return (pids, freed);

        // Build the descendant closure ourselves and kill only exact PIDs. This
        // avoids Process.Kill(entireProcessTree:true), which blindly terminates
        // every descendant including a protected controlling process.
        var killSet = new HashSet<int>(candidates.Keys);
        bool grew = true;
        while (grew)
        {
            grew = false;
            foreach (var pair in parentMap)
            {
                if (killSet.Contains(pair.Key) || protectedPids.Contains(pair.Key) || pair.Key <= 4) continue;
                if (killSet.Contains(pair.Value))
                {
                    killSet.Add(pair.Key);
                    grew = true;
                }
            }
        }
        int Depth(int pid)
        {
            int d = 0, cursor = pid;
            var seen = new HashSet<int>();
            while (d < 64 && seen.Add(cursor) && parentMap.TryGetValue(cursor, out int parent) && parent > 0 && parent != cursor)
            {
                d++; cursor = parent;
            }
            return d;
        }
        foreach (int pid in killSet.OrderByDescending(Depth))
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                if (p.HasExited) continue;
                long ws = 0;
                try { ws = p.WorkingSet64; } catch { }
                p.Kill();
                try { p.WaitForExit(700); } catch { }
                bool exited;
                try { exited = p.HasExited; } catch { exited = true; }
                if (exited)
                {
                    pids.Add(pid);
                    freed += ws;
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Could not close pid {pid}: {ex.Message}");
            }
        }
        return (pids, freed);
    }

    private void SaveJournal()
    {
        if (Journal == null) return;
        try
        {
            AppPaths.Ensure();
            string temp = AppPaths.SessionFile + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(Journal, _json));
            File.Move(temp, AppPaths.SessionFile, true);
        }
        catch (Exception ex)
        {
            AppLog.Error("写入会话日志失败", ex);
        }
    }

    private void ArchiveJournal(SessionJournal journal)
    {
        try
        {
            journal.State = "Restored";
            AppPaths.Ensure();
            string archive = Path.Combine(AppPaths.HistoryDirectory, $"session-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.WriteAllText(archive, JsonSerializer.Serialize(journal, _json));
            if (File.Exists(AppPaths.SessionFile)) File.Delete(AppPaths.SessionFile);
        }
        catch (Exception ex)
        {
            AppLog.Error("归档会话日志失败", ex);
        }
    }

    private void RaiseChanged()
    {
        try { Changed?.Invoke(this, EventArgs.Empty); } catch { }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _guardTimer?.Dispose();
            _guardTimer = null;
        }
    }
}
