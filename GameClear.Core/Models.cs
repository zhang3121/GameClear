using System.Text.Json.Serialization;

namespace GameClear.Core;

public sealed class CatalogEntry
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string[] ProcessNames { get; set; } = [];
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public string Risk { get; set; } = "低";
    /// <summary>Included in the one-click clear-out without the user ticking anything.</summary>
    public bool AutoClean { get; set; }
    /// <summary>Re-close it if it restarts while the session is active.</summary>
    public bool Guard { get; set; } = true;
    /// <summary>Whether reopening it on release makes sense for this bundle.</summary>
    public bool Relaunch { get; set; } = true;
    public string RelaunchProcess { get; set; } = "";
    /// <summary>A short glyph shown in the list (plain text, no external icon dependency).</summary>
    public string Glyph { get; set; } = "·";
    public string Accent { get; set; } = "#33E6A0";
}

public sealed class ProgramInfo
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string[] ProcessNames { get; set; } = [];
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public string Risk { get; set; } = "低";
    public string Glyph { get; set; } = "·";
    public string Accent { get; set; } = "#33E6A0";
    public bool IsKnown { get; set; } = true;
    public bool AutoClean { get; set; }
    public bool Relaunch { get; set; }
    public bool Guard { get; set; } = true;
    public string RelaunchProcess { get; set; } = "";
    public string RelaunchPath { get; set; } = "";
    public bool Selected { get; set; }
    public bool Locked { get; set; }
    /// <summary>Default-disabled, but unlockable when the user explicitly enables Advanced Mode.</summary>
    public bool RequiresAdvanced { get; set; }
    /// <summary>Core OS/security/self protection that Advanced Mode never unlocks.</summary>
    public bool AlwaysLocked { get; set; }
    public string LockReason { get; set; } = "";
    public long WorkingSetBytes { get; set; }
    public long PrivateBytes { get; set; }
    public int ProcessCount { get; set; }
    public string ProcessName { get; set; } = "";
    [JsonIgnore] public string WorkingSetText => Format.Bytes(WorkingSetBytes);
    [JsonIgnore] public string Detail => IsKnown ? Description : $"未收录 · {ProcessName}.exe";
}

public sealed class ScanSnapshot
{
    public List<ProgramInfo> Programs { get; set; } = [];
    public int ProtectedCount { get; set; }
    public int TotalProcessCount { get; set; }
    public DateTime ScannedAt { get; set; } = DateTime.Now;
    public int SelectedCount => Programs.Count(p => p.Selected);
    public long SelectedMemory => Programs.Where(p => p.Selected).Sum(p => p.WorkingSetBytes);
    public long SelectedPrivateMemory => Programs.Where(p => p.Selected).Sum(p => p.PrivateBytes);
}

public sealed class AppSettings
{
    /// <summary>Version 2 changed the automatic list and retired the old remote-control opt-ins.</summary>
    public int? SchemaVersion { get; set; }
    public HashSet<string> DisabledAutoIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> EnabledOptionalIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Default off. Only an explicit opt-in makes advanced-unlockable rows selectable.</summary>
    public bool AdvancedMode { get; set; }
    /// <summary>Selections made only while Advanced Mode is on; cleared when it is turned off.</summary>
    public HashSet<string> AdvancedSelectedIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool SidebarCollapsed { get; set; }
    /// <summary>UI palette: teal (classic), black, white, violet or ocean.</summary>
    public string ThemeId { get; set; } = "teal";
    /// <summary>User-defined left-to-right, top-to-bottom order of dashboard telemetry modules.</summary>
    public List<string> DashboardModuleOrder { get; set; } = [];
    /// <summary>Telemetry modules the user chose not to display.</summary>
    public HashSet<string> HiddenDashboardModules { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool GuardRespawns { get; set; } = true;
    public string AcknowledgedSignature { get; set; } = "";
    public bool MinimizeToTrayHintShown { get; set; }
    public bool AutoStartWithWindows { get; set; }
}

public sealed class ClosedProgram
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string[] ProcessNames { get; set; } = [];
    public bool Guard { get; set; }
    public bool Relaunch { get; set; }
    public string RelaunchProcess { get; set; } = "";
    public string RelaunchPath { get; set; } = "";
    public int KilledCount { get; set; }
    public List<int> Pids { get; set; } = [];
    public long WorkingSetBytes { get; set; }
    /// <summary>How many times the respawn guard has re-closed this program in this session.</summary>
    public int RecloseCount { get; set; }
    public DateTime? LastRecloseUtc { get; set; }
    /// <summary>Circuit breaker: the program kept auto-restarting, so it is no longer fought.</summary>
    public bool GuardSuppressed { get; set; }
}

public sealed class RegistryValueSnapshot
{
    public string Hive { get; set; } = "HKCU";
    public string SubKey { get; set; } = "";
    public string Name { get; set; } = "";
    public int? Value { get; set; }
}

public sealed class SystemSnapshot
{
    public string OriginalSchemeGuid { get; set; } = "";
    public string OriginalSchemeName { get; set; } = "";
    public string AppliedSchemeGuid { get; set; } = "";
    public List<RegistryValueSnapshot> RegistryValues { get; set; } = [];
    public DateTime CapturedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class SessionJournal
{
    public int Version { get; set; } = 1;
    public string State { get; set; } = "Active";
    public DateTime StartedUtc { get; set; } = DateTime.UtcNow;
    public int OwnerPid { get; set; }
    public string OwnerName { get; set; } = "";
    public bool GuardRespawns { get; set; }
    public SystemSnapshot? System { get; set; }
    public List<ClosedProgram> Programs { get; set; } = [];
    public int BlockedRespawns { get; set; }
    public long WorkingSetBefore { get; set; }
    public long AvailableMemoryBefore { get; set; }
    public double GpuUsedBefore { get; set; }
}

public sealed class RestoreResult
{
    public bool SettingsRestored { get; set; }
    public List<string> Reopened { get; set; } = [];
    public List<string> FailedToReopen { get; set; } = [];
    public List<string> Notes { get; set; } = [];
    public string? Error { get; set; }
}

public static class Format
{
    public static string Bytes(long bytes)
    {
        if (bytes <= 0) return "—";
        double mb = bytes / 1048576.0;
        if (mb >= 1024) return $"{mb / 1024.0:0.0} GB";
        return $"{mb:0} MB";
    }

    public static string Bytes(double bytes) => Bytes((long)Math.Round(bytes));
}
