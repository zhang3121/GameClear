using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GameClear.Core;

public sealed class ProtectedProcessIdentity
{
    public int Pid { get; set; }
    public string Name { get; set; } = "";
    public long StartTicksUtc { get; set; }
}

/// <summary>
/// Identity of the launcher chain captured before UAC. Elevation can change the
/// parent chain, so the elevated child reloads this short-lived snapshot and
/// must treat every still-matching process as part of its own host tree.
/// </summary>
public sealed class HostProtectionContext
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    public DateTime CapturedUtc { get; set; } = DateTime.UtcNow;
    public int OriginalPid { get; set; }
    public List<ProtectedProcessIdentity> Processes { get; set; } = [];

    [JsonIgnore]
    public string Summary => string.Join(", ", Processes.Select(p => $"{p.Name}({p.Pid})"));

    public static HostProtectionContext CaptureCurrent()
    {
        var context = new HostProtectionContext { OriginalPid = Environment.ProcessId, CapturedUtc = DateTime.UtcNow };
        foreach (int pid in NativeMethods.GetSelfAndAncestorPids())
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                long ticks = 0;
                try { ticks = p.StartTime.ToUniversalTime().Ticks; } catch { }
                context.Processes.Add(new ProtectedProcessIdentity { Pid = pid, Name = ProcessScanner.Normalize(p.ProcessName), StartTicksUtc = ticks });
            }
            catch { }
        }
        return context;
    }

    public void Save()
    {
        try
        {
            AppPaths.Ensure();
            string tmp = AppPaths.HostContextFile + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOptions));
            File.Move(tmp, AppPaths.HostContextFile, true);
        }
        catch (Exception ex) { AppLog.Warn("Could not persist host protection context: " + ex.Message); }
    }

    public static HostProtectionContext? LoadFresh(TimeSpan? maxAge = null)
    {
        try
        {
            if (!File.Exists(AppPaths.HostContextFile)) return null;
            var context = JsonSerializer.Deserialize<HostProtectionContext>(File.ReadAllText(AppPaths.HostContextFile), JsonOptions);
            if (context == null) return null;
            TimeSpan age = DateTime.UtcNow - context.CapturedUtc;
            if (age < TimeSpan.FromMinutes(-1) || age > (maxAge ?? TimeSpan.FromMinutes(10))) return null;
            return context;
        }
        catch { return null; }
    }

    /// <summary>Returns PIDs from the captured chain that are still the same process instance.</summary>
    public HashSet<int> GetAlivePids()
    {
        var alive = new HashSet<int>();
        foreach (var identity in Processes)
        {
            try
            {
                using var p = Process.GetProcessById(identity.Pid);
                if (p.HasExited) continue;
                long ticks = 0;
                try { ticks = p.StartTime.ToUniversalTime().Ticks; } catch { }
                if (identity.StartTicksUtc != 0 && ticks != 0 && ticks != identity.StartTicksUtc) continue;
                alive.Add(identity.Pid);
            }
            catch { }
        }
        return alive;
    }
}
