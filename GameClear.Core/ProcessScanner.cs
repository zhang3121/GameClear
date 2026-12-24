using System.Diagnostics;

namespace GameClear.Core;

public static class ProcessScanner
{
    // Locked rows are limited to Windows/driver/security/OEM hardware essentials.
    // Ordinary apps (games, launchers, AI assistants, remote-control tools, work
    // software, emulators) are deliberately selectable even if they run as a
    // service or use a Windows package path; the user decides what to disable.
    private static readonly HashSet<string> SystemCriticalNames = new(StringComparer.OrdinalIgnoreCase)
    {
        // Windows core, shell and input.
        "system", "idle", "registry", "memory compression", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso", "dwm", "explorer", "fontdrvhost", "sihost", "ctfmon", "taskhostw", "runtimebroker", "shellexperiencehost", "startmenuexperiencehost", "searchhost", "searchapp", "textinputhost", "applicationframehost", "conhost", "dllhost", "msedgewebview2", "lockapp", "logonui", "userinit", "wudfhost", "dashost", "spoolsv", "audiodg", "wmiapsrv", "wmiprvse", "unsecapp", "hpservice", "tabtip", "tabtip32", "inputapp",
        // Defender / security.
        "securityhealthservice", "securityhealthsystray", "smartscreen", "antimalwareservice", "mpdefendercoreservice", "msmpeng", "nissrv", "senseir", "senseorgdownload", "sensecm", "mssense", "wsctrlsvc", "mpcmdrun",
        // Audio, input, display, networking drivers and OEM hardware control.
        "rtkaudioservice64", "rtkaudioservice", "rtkbtman4", "rtkdevicetray", "ravbg64", "ravbootstrapper", "audiosrv", "audioendpointbuilder", "nahimic3", "nahimicsvc64", "nahimicsvc32", "nahimicservice", "nahimicnotifsys", "senaryaudioapp", "wavesaudioservice", "waves syssvc", "a-volute ns", "a hub", "control center", "controlcenter", "nvidia app", "nvcontainer", "nvdisplay.container", "nvdisplay.containerdev", "nvtelemetry", "nvsphelper64", "nvngx_update", "nvdriverchecker", "nvxdsync", "igfxem", "igfxtray", "intelcphdcpsvc", "inteldisplayaudioservice", "onelaunchservice", "dellpower", "armourieservice", "lghub_updater", "gcuservice", "systraycomponent", "fvcontainer"
    };

    /// <summary>Names that must never be this application's target even if a third-party service shares them.</summary>
    public static bool IsHardProtectedName(string name) => SystemCriticalNames.Contains(Normalize(name));

    public static bool IsInsideWindows(string? path)
    {
        if (string.IsNullOrEmpty(path)) return true;
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return path.StartsWith(win + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Store/MSIX/OEM install locations are managed by Windows/OEM tools and never force-killed.</summary>
    public static bool IsProtectedInstallPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        if (IsInsideWindows(path)) return true;
        return path.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(@"C:\Program Files\WindowsApps\", StringComparison.OrdinalIgnoreCase)
            || path.Contains(@"\Program Files\OEM\", StringComparison.OrdinalIgnoreCase)
            || path.Contains(@"\AiStoneService\", StringComparison.OrdinalIgnoreCase);
    }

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
        var protectedPids = new HashSet<int>(selfPids);
        foreach (var r in raw)
        {
            if (IsHardProtectedName(r.Name) || IsProtectedInstallPath(r.Path))
                protectedPids.Add(r.Pid);
        }
        snapshot.ProtectedCount = protectedPids.Count;
        var matchedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in Catalog.All)
        {
            var names = entry.ProcessNames.Select(Normalize).ToHashSet(StringComparer.OrdinalIgnoreCase);
            matchedNames.UnionWith(names);
            var hits = raw.Where(r => names.Contains(r.Name)).ToList();
            if (hits.Count == 0) continue;
            // Every running program is visible. Only real Windows/driver/OEM
            // essentials and GameClear itself are locked; ordinary apps including
            // AI assistants, remote tools and games remain manually selectable.
            bool locked = hits.Any(h => protectedPids.Contains(h.Pid));
            string lockReason = !locked ? ""
                : hits.Any(h => selfPids.Contains(h.Pid)) ? "清场自身 · 保护" : "系统关键 / 驱动 · 保护";

            string relaunchTarget = Normalize(string.IsNullOrEmpty(entry.RelaunchProcess) ? entry.ProcessNames.FirstOrDefault() ?? "" : entry.RelaunchProcess);
            var relaunchHit = hits.FirstOrDefault(h => h.Name.Equals(relaunchTarget, StringComparison.OrdinalIgnoreCase)) ?? hits[0];
            bool selected = !locked && settings.EnabledOptionalIds.Contains(entry.Id);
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
                Guard = entry.Guard && !locked,
                Locked = locked,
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
            bool systemPath = hits.All(h => IsProtectedInstallPath(h.Path) || string.IsNullOrEmpty(h.Path));
            bool locked = isSelf || systemPath || hits.Any(h => protectedPids.Contains(h.Pid)) || IsHardProtectedName(group.Key);
            string lockReason = !locked ? "" : isSelf ? "清场自身 · 保护" : "系统关键 / 硬件驱动 · 保护";
            long ws = hits.Sum(h => h.WorkingSet);
            var usable = hits.FirstOrDefault(h => !string.IsNullOrEmpty(h.Path));
            string id = "manual:" + group.Key;
            snapshot.Programs.Add(new ProgramInfo
            {
                Id = id,
                DisplayName = usable != null ? DisplayFor(hits, usable) : group.Key,
                ProcessNames = [group.Key],
                ProcessName = group.Key,
                Category = locked ? "系统保护" : "其他程序",
                Description = "",
                Risk = locked ? "保留" : "中",
                Glyph = group.Key.Length > 0 ? char.ToUpperInvariant(group.Key[0]).ToString() : "·",
                Accent = locked ? "#718D89" : "#92A4C4",
                IsKnown = false,
                AutoClean = false,
                Guard = false,
                Relaunch = true,
                RelaunchProcess = group.Key,
                RelaunchPath = usable?.Path ?? "",
                Locked = locked,
                LockReason = lockReason,
                Selected = !locked && settings.EnabledOptionalIds.Contains(id),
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
