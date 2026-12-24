using System.Diagnostics;

namespace GameClear.Core;

public static class ProcessScanner
{
    private static readonly HashSet<string> HardProtected = new(StringComparer.OrdinalIgnoreCase)
    {
        // Windows core and shell. Never selectable, even manually.
        "system", "idle", "registry", "memory compression", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso", "dwm", "explorer", "fontdrvhost", "sihost", "ctfmon", "taskhostw", "runtimebroker", "shellexperiencehost", "startmenuexperiencehost", "searchhost", "searchapp", "textinputhost", "applicationframehost", "conhost", "dllhost", "msedgewebview2", "widgets", "widgetservice", "phoneexperiencehost", "lockapp", "logonui", "userinit", "wudfhost", "dashost", "spoolsv", "audiodg", "wmiapsrv", "wmiprvse", "unsecapp", "backgroundtaskhost", "gamebarftserver", "hpservice", "securityhealthservice", "securityhealthsystray", "smartscreen", "antimalwareservice", "mpdefendercoreservice", "msmpeng", "nissrv", "senseir", "senseorgdownload", "sensecm", "mssense", "wsctrlsvc", "mpcmdrun",
        // Audio, input, display, networking and OEM control software.
        "rtkaudioservice64", "rtkaudioservice", "rtkbtman4", "rtkdevicetray", "ravbg64", "ravbootstrapper", "audiosrv", "audioendpointbuilder", "nahimic3", "nahimicsvc64", "nahimicsvc32", "nahimicservice", "a hub", "control center", "controlcenter", "nvidia app", "nvcontainer", "nvdisplay.container", "nvdisplay.containerdev", "nvtelemetry", "nvsphelper64", "nvngx_update", "nvdriverchecker", "nvxdsync", "igfxem", "igfxtray", "intelcphdcpsvc", "inteldisplayaudioservice", "onelaunchservice", "dellpower", "armourieservice", "lghub_updater", "sogoucloud", "sogouime", "sgtool", "qqpinyin", "imewm", "wemeetapp",
        // Game launchers, games and anti-cheat are never in the clear-out list.
        "steam", "steamwebhelper", "steamservice", "gameoverlayui", "epicgameslauncher", "epicwebhelper", "epicovrservice", "wegame", "wegamehelper", "tgp_daemon", "tgp_manager", "tenio", "battle.net", "battle.net helper", "agent", "eaapp", "eadesktop", "origin", "ubisoftconnect", "upc", "riotclientservices", "riotclientux", "hyphelper", "hyp", "mihoyo", "zenlesszonezero", "yuanshen", "starrail", "bh3", "genshinimpact", "client-win64-shipping", "deltaforceclient-win64-shipping", "valorant-win64-shipping", "yysls", "ace-tray", "ace-guard", "ace-guard client", "sguard64", "sguardsvc64", "easyanticheat", "easyanticheat_eos", "beservice", "beclient_x64", "belauncher", "vgk", "vgc", "vgtray", "faceitclient", "faceitservice", "mhyprot", "mhyprot2", "mhyprot3", "anti cheat expert", "anticheatexpert", "neacomponent", "neacontinue", "neacenter", "neafsafeadapter", "tp_up", "tinyice", "lduninst",
        // Shell/OEM helpers that are automatically restarted or are essential to the laptop.
        "tabtip", "tabtip32", "inputapp", "gcuservice", "systraycomponent", "workbuddyhelper", "jobobjecthelper"
    };

    private static readonly HashSet<string> KeepExtra = new(StringComparer.OrdinalIgnoreCase)
    {
        // Work/creative editors stay protected. Large AI assistants WorkBuddy and
        // DeepSeek Harness are deliberately handled by Catalog as opt-out targets.
        "wechatdevtools", "hxoutlook", "onecommander", "powertoys", "everything", "listary", "bandizip", "7zfm", "winrar", "winword", "excel", "powerpnt", "wps", "et", "wpp", "acrobat", "photoshop", "illustrator", "premiere pro", "afterfx", "blender", "unity", "devenv", "idea64", "pycharm64", "webstorm64", "code", "cursor", "sublime_text", "notepad++", "notepad", "mspaint", "snippingtool", "calculatorapp", "systemsettings", "taskmgr", "mmc", "regedit", "cmd", "powershell", "pwsh", "windowsterminal", "wt", "openwith", "credentialui", "useraccountcontrol", "consent", "wscript", "cscript", "mshta", "rundll32", "explorer",
        // Audio effects, Windows companion features and other vendor helpers.
        "senaryaudioapp", "nahimicnotifsys", "wavesaudioservice", "waves syssvc", "fvcontainer", "crossdeviceservice",
        "crashpad_handler", "promecefpluginhost", "promecefsubprocess", "a-volute ns", "microsoftstartfeedprovider",
        // WPS services/helpers and Visual Studio updater are work software, not game bloat.
        "wpscloudsvr", "wpscenter", "wpsupdate", "wpscloudsync", "wpsnotify", "wpscloudsvc", "wpsmail", "kingsoft",
        "backgrounddownload", "servicehub.roslyncodeanalysisservice", "servicehub.host.dotnet.x64", "servicehub.threadservice", "vsixinstaller"
    };

    public static bool IsHardProtectedName(string name)
    {
        string n = Normalize(name);
        return HardProtected.Contains(n)
            || KeepExtra.Contains(n)
            || n.EndsWith("-win64-shipping", StringComparison.OrdinalIgnoreCase)
            || n.EndsWith("-win64-shipping.exe", StringComparison.OrdinalIgnoreCase);
    }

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

    /// <summary>Children owned by an AI assistant bundle die with its root process tree; don't list them separately.</summary>
    public static bool IsBundleOwnedPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        return path.Contains(@"\.workbuddy\", StringComparison.OrdinalIgnoreCase)
            || path.Contains(@"\workbuddy\resources\", StringComparison.OrdinalIgnoreCase)
            || path.Contains(@"\deepseek\resources\", StringComparison.OrdinalIgnoreCase);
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
        var ownPids = NativeMethods.GetSelfAndAncestorPids();
        var parentMap = NativeMethods.GetParentProcessIds();
        int currentSession;
        try { currentSession = Process.GetCurrentProcess().SessionId; } catch { currentSession = -1; }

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
        // Self/ancestors, Windows, OEM/driver helpers, editors and children
        // physically installed inside an AI bundle are protected from selection.
        var hostPids = new HashSet<int>(ownPids);
        if (inheritedProtection != null)
        {
            var aliveInherited = inheritedProtection.GetAlivePids();
            // Only protect an inherited PID when it still refers to the same process instance.
            foreach (var r in raw)
            {
                var identity = inheritedProtection.Processes.FirstOrDefault(i => i.Pid == r.Pid);
                if (identity == null) continue;
                if (identity.StartTicksUtc != 0 && r.StartTicksUtc != 0 && identity.StartTicksUtc != r.StartTicksUtc) continue;
                if (aliveInherited.Contains(r.Pid)) hostPids.Add(r.Pid);
            }
        }
        var protectedPids = new HashSet<int>(hostPids);
        foreach (var r in raw)
        {
            if (IsHardProtectedName(r.Name) || IsProtectedInstallPath(r.Path) || IsBundleOwnedPath(r.Path))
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
            // Every running program is visible. A bundle containing this app, a
            // host/ancestor, a driver/OEM helper or a non-interactive service is
            // shown as locked and cannot be selected.
            bool hasHost = hits.Any(h => hostPids.Contains(h.Pid));
            bool locked = hasHost || hits.Any(h => protectedPids.Contains(h.Pid) || h.SessionId != currentSession);
            string lockReason = hasHost ? "清场自身 / 宿主进程"
                : locked ? (hits.Any(h => h.SessionId != currentSession) ? "系统服务 / 驱动 · 保护" : "系统关键 / 驱动 · 保护") : "";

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
            bool hasHost = hits.Any(h => hostPids.Contains(h.Pid));
            bool otherSession = hits.Any(h => h.SessionId != currentSession);
            bool systemPath = hits.All(h => IsProtectedInstallPath(h.Path) || string.IsNullOrEmpty(h.Path));
            bool locked = hasHost || otherSession || systemPath || hits.Any(h => protectedPids.Contains(h.Pid)) || IsHardProtectedName(group.Key);
            string lockReason = hasHost ? "清场自身 / 宿主进程"
                : locked ? (otherSession ? "系统服务 / 驱动 · 保护" : "系统关键 / 硬件驱动 · 保护") : "";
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
