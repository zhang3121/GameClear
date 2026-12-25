using System.Diagnostics;

namespace GameClear.Core;

public static class ProcessScanner
{
    // Two protection tiers:
    // 1) Always locked: Windows kernel/shell and Defender. No setting can unlock these.
    // 2) Advanced-unlockable: OEM/driver helpers and optional OS components that are
    //    disabled by default. Only explicit opt-in Advanced Mode makes them selectable.
    private static readonly HashSet<string> AlwaysLockedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        // Windows core, desktop shell and input plumbing.
        "system", "idle", "registry", "memory compression", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso", "svchost", "dwm", "explorer", "fontdrvhost", "sihost", "ctfmon", "taskhostw", "runtimebroker", "shellexperiencehost", "startmenuexperiencehost", "searchhost", "searchapp", "textinputhost", "applicationframehost", "conhost", "dllhost", "lockapp", "logonui", "userinit", "wudfhost", "dashost", "audiodg", "audiosrv", "audioendpointbuilder", "wmiapsrv", "wmiprvse", "unsecapp",
        // Defender / security. Never a clear-out target.
        "securityhealthservice", "securityhealthsystray", "smartscreen", "antimalwareservice", "mpdefendercoreservice", "msmpeng", "nissrv", "senseir", "senseorgdownload", "sensecm", "mssense", "wsctrlsvc", "mpcmdrun", "defendersessionhelper"
    };

    private static readonly HashSet<string> AdvancedUnlockableNames = new(StringComparer.OrdinalIgnoreCase)
    {
        // Optional Windows/OEM helpers. Not needed for boot, but may reduce functionality.
        "msedgewebview2", "spoolsv", "hpservice", "tabtip", "tabtip32", "inputapp",
        // Hardware vendor control/audio helpers: disabled by default, explicitly unlockable.
        "rtkaudioservice64", "rtkaudioservice", "rtkbtman4", "rtkdevicetray", "ravbg64", "ravbootstrapper", "nahimic3", "nahimicsvc64", "nahimicsvc32", "nahimicservice", "nahimicnotifsys", "senaryaudioapp", "wavesaudioservice", "waves syssvc", "a-volute ns", "a hub", "control center", "controlcenter", "nvidia app", "nvcontainer", "nvdisplay.container", "nvdisplay.containerdev", "nvtelemetry", "nvsphelper64", "nvngx_update", "nvdriverchecker", "nvxdsync", "igfxem", "igfxtray", "intelcphdcpsvc", "inteldisplayaudioservice", "onelaunchservice", "dellpower", "armourieservice", "lghub_updater", "gcuservice", "systraycomponent", "fvcontainer"
    };

    /// <summary>Default-disabled by policy: always locked or only unlockable via Advanced Mode.</summary>
    public static bool IsHardProtectedName(string name) => AlwaysLockedNames.Contains(Normalize(name)) || AdvancedUnlockableNames.Contains(Normalize(name));
    /// <summary>Non-negotiable safety floor. Even Advanced Mode and manual journal entries cannot target these.</summary>
    public static bool IsAlwaysLockedName(string name) => AlwaysLockedNames.Contains(Normalize(name));
    public static bool IsAdvancedUnlockableName(string name) => AdvancedUnlockableNames.Contains(Normalize(name));

    public static bool IsInsideWindows(string? path)
    {
        if (string.IsNullOrEmpty(path)) return true;
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return path.StartsWith(win + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAdvancedInstallPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        return path.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(@"C:\Program Files\WindowsApps\", StringComparison.OrdinalIgnoreCase)
            || path.Contains(@"\Program Files\OEM\", StringComparison.OrdinalIgnoreCase)
            || path.Contains(@"\AiStoneService\", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Store/MSIX/OEM install locations are default-disabled.</summary>
    public static bool IsProtectedInstallPath(string? path) => IsInsideWindows(path) || IsAdvancedInstallPath(path);

    public static string Normalize(string processName)
    {
        string n = processName.Trim().ToLowerInvariant();
        if (n.EndsWith(".exe", StringComparison.Ordinal)) n = n[..^4];
        return n;
    }

    private sealed class RawProcess
    {
        public int Pid;
        public string Name = "";
        public long WorkingSet;
        public long Private;
        public string? Path;
        public int SessionId;
        public int ParentPid;
        public long StartTicksUtc;
    }

    public static ScanSnapshot Scan(AppSettings settings, HostProtectionContext? inheritedProtection = null)
    {
        var snapshot = new ScanSnapshot();
        var parentMap = NativeMethods.GetParentProcessIds();
        var raw = new List<RawProcess>();
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                string name = Normalize(p.ProcessName);
                int session = -1;
                try { session = p.SessionId; } catch { }
                long ws = 0;
                long priv = 0;
                try { ws = p.WorkingSet64; } catch { }
                try { priv = p.PrivateMemorySize64; } catch { }
                long startTicks = 0;
                try { startTicks = p.StartTime.ToUniversalTime().Ticks; } catch { }
                string? path = null;
                try { path = p.MainModule?.FileName; } catch { }
                int parentPid = parentMap.TryGetValue(p.Id, out int ppid) ? ppid : 0;
                raw.Add(new RawProcess { Pid = p.Id, Name = name, WorkingSet = ws, Private = priv, Path = path, SessionId = session, ParentPid = parentPid, StartTicksUtc = startTicks });
            }
            catch
            {
                // A process disappeared or is inaccessible; ignore it.
            }
            finally
            {
                p.Dispose();
            }
        }
        snapshot.TotalProcessCount = raw.Count;
        // Only GameClear's own process instance is "self". Launcher ancestors and
        // other ordinary apps are deliberately NOT self-locked.
        var selfPids = new HashSet<int> { Environment.ProcessId };
        if (inheritedProtection != null)
        {
            var aliveInherited = inheritedProtection.GetAlivePids();
            foreach (var r in raw)
            {
                var identity = inheritedProtection.Processes.FirstOrDefault(i => i.Pid == r.Pid);
                if (identity == null) continue;
                if (identity.StartTicksUtc != 0 && r.StartTicksUtc != 0 && identity.StartTicksUtc != r.StartTicksUtc) continue;
                if (aliveInherited.Contains(r.Pid) && string.Equals(identity.Name, "gameclear", StringComparison.OrdinalIgnoreCase)) selfPids.Add(r.Pid);
            }
        }
        var alwaysByNamePids = new HashSet<int>(selfPids);
        var advancedByNamePids = new HashSet<int>();
        foreach (var r in raw)
        {
            if (IsAlwaysLockedName(r.Name)) alwaysByNamePids.Add(r.Pid);
            else if (IsAdvancedUnlockableName(r.Name)) advancedByNamePids.Add(r.Pid);
        }
        var alwaysProtectedPids = new HashSet<int>(alwaysByNamePids);
        var advancedProtectedPids = new HashSet<int>(advancedByNamePids);
        // Path rules never create permanent locks. Unknown Windows/OEM binaries and
        // inaccessible processes are default-disabled, unlockable only in Advanced Mode.
        foreach (var r in raw)
        {
            if (alwaysProtectedPids.Contains(r.Pid) || advancedProtectedPids.Contains(r.Pid)) continue;
            if (string.IsNullOrEmpty(r.Path) || IsInsideWindows(r.Path) || IsAdvancedInstallPath(r.Path))
                advancedProtectedPids.Add(r.Pid);
        }
        snapshot.ProtectedCount = alwaysProtectedPids.Count + advancedProtectedPids.Count;
        var matchedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in Catalog.All)
        {
            var names = entry.ProcessNames.Select(Normalize).ToHashSet(StringComparer.OrdinalIgnoreCase);
            matchedNames.UnionWith(names);
            var hits = raw.Where(r => names.Contains(r.Name)).ToList();
            if (hits.Count == 0) continue;
            // Curated ordinary applications are classified by their executable names,
            // never by an inaccessible/service path that would falsely make them core.
            bool self = hits.Any(h => selfPids.Contains(h.Pid));
            bool always = self || hits.Any(h => alwaysByNamePids.Contains(h.Pid));
            bool advanced = !always && hits.Any(h => advancedByNamePids.Contains(h.Pid));
            bool unlocked = !always && (!advanced || settings.AdvancedMode);
            bool locked = !unlocked;
            string lockReason = always ? (self ? "清场自身 · 永久保护" : "系统核心 / 安全 · 永久保护")
                : advanced ? (settings.AdvancedMode ? "高级模式已解禁 · 请谨慎操作" : "默认禁用 · 可在设置中开启高级模式") : "";

            string relaunchTarget = Normalize(string.IsNullOrEmpty(entry.RelaunchProcess) ? entry.ProcessNames.FirstOrDefault() ?? "" : entry.RelaunchProcess);
            var relaunchHit = hits.FirstOrDefault(h => h.Name.Equals(relaunchTarget, StringComparison.OrdinalIgnoreCase)) ?? hits[0];
            bool selected = unlocked && (advanced ? settings.AdvancedSelectedIds : settings.EnabledOptionalIds).Contains(entry.Id);
            snapshot.Programs.Add(new ProgramInfo
            {
                Id = entry.Id,
                DisplayName = entry.DisplayName,
                ProcessNames = names.ToArray(),
                ProcessName = relaunchHit.Name,
                Category = entry.Category,
                Description = entry.Description,
                Risk = entry.Risk,
                Glyph = entry.Glyph,
                Accent = entry.Accent,
                IsKnown = true,
                AutoClean = entry.AutoClean,
                Guard = entry.Guard && unlocked && !advanced,
                Locked = locked,
                RequiresAdvanced = advanced,
                AlwaysLocked = always,
                LockReason = lockReason,
                Relaunch = entry.Relaunch,
                RelaunchProcess = entry.RelaunchProcess,
                RelaunchPath = relaunchHit.Path ?? "",
                Selected = selected,
                WorkingSetBytes = hits.Sum(h => h.WorkingSet),
                PrivateBytes = hits.Sum(h => h.Private),
                ProcessCount = hits.Count
            });
        }

        // Every remaining running process name is listed too. Critical Windows
        // processes, hardware/OEM helpers and other-session services are locked;
        // everything else is manually selectable and excluded by default.
        foreach (var group in raw.Where(r => !matchedNames.Contains(r.Name)).GroupBy(r => r.Name))
        {
            var hits = group.ToList();
            bool isSelf = hits.Any(h => selfPids.Contains(h.Pid));
            bool always = isSelf || hits.Any(h => alwaysProtectedPids.Contains(h.Pid));
            bool advanced = !always && hits.Any(h => advancedProtectedPids.Contains(h.Pid));
            bool unlocked = !always && (!advanced || settings.AdvancedMode);
            bool locked = !unlocked;
            string lockReason = always ? (isSelf ? "清场自身 · 永久保护" : "系统核心 / 安全 · 永久保护")
                : advanced ? (settings.AdvancedMode ? "高级模式已解禁 · 请谨慎操作" : "默认禁用 · 可在设置中开启高级模式") : "";
            long ws = hits.Sum(h => h.WorkingSet);
            var usable = hits.FirstOrDefault(h => !string.IsNullOrEmpty(h.Path));
            string id = "manual:" + group.Key;
            snapshot.Programs.Add(new ProgramInfo
            {
                Id = id,
                DisplayName = usable != null ? DisplayFor(hits, usable) : group.Key,
                ProcessNames = [group.Key],
                ProcessName = group.Key,
                Category = always ? "系统保护" : advanced ? "高级选项" : "其他程序",
                Description = "",
                Risk = locked ? "保留" : advanced ? "高" : "中",
                Glyph = group.Key.Length > 0 ? char.ToUpperInvariant(group.Key[0]).ToString() : "·",
                Accent = always ? "#718D89" : advanced ? (locked ? "#B89654" : "#FFB866") : "#92A4C4",
                IsKnown = false,
                AutoClean = false,
                Guard = false,
                Relaunch = true,
                RelaunchProcess = group.Key,
                RelaunchPath = usable?.Path ?? "",
                Locked = locked,
                RequiresAdvanced = advanced,
                AlwaysLocked = always,
                LockReason = lockReason,
                Selected = unlocked && (advanced ? settings.AdvancedSelectedIds : settings.EnabledOptionalIds).Contains(id),
                WorkingSetBytes = ws,
                PrivateBytes = hits.Sum(h => h.Private),
                ProcessCount = hits.Count
            });
        }

        snapshot.Programs = snapshot.Programs
            .OrderByDescending(p => p.Selected)
            .ThenBy(p => p.Locked)
            .ThenByDescending(p => p.PrivateBytes)
            .ToList();
        return snapshot;
    }

    private static string DisplayFor(List<RawProcess> hits, RawProcess usable)
    {
        try
        {
            string? fileName = usable.Path;
            if (!string.IsNullOrEmpty(fileName) && File.Exists(fileName))
            {
                string? desc = FileVersionInfo.GetVersionInfo(fileName).FileDescription;
                if (!string.IsNullOrWhiteSpace(desc) && desc.Length <= 34) return desc.Trim();
            }
        }
        catch { }
        string n = hits[0].Name;
        return n.Length > 0 ? char.ToUpperInvariant(n[0]) + n[1..] : n;
    }

    /// <summary>Plan signature for the first-run acknowledgement.</summary>
    public static string Signature(IEnumerable<ProgramInfo> programs)
    {
        return string.Join("|", programs.Where(p => p.Selected).Select(p => p.Id).OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
    }
}
