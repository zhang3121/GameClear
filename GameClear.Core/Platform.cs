using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

namespace GameClear.Core;

public static class AppPaths
{
    public static string DataDirectory
    {
        get
        {
            var custom = Environment.GetEnvironmentVariable("GAMECLEAR_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(custom)) return custom;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GameClear");
        }
    }

    public static string LogDirectory => Path.Combine(DataDirectory, "logs");
    public static string HistoryDirectory => Path.Combine(DataDirectory, "history");
    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");
    public static string SessionFile => Path.Combine(DataDirectory, "session.json");
    public static string HostContextFile => Path.Combine(DataDirectory, "host-context.json");
    public static string UpdatesDirectory => Path.Combine(DataDirectory, "updates");
    public static string LatestLogFile => Path.Combine(LogDirectory, "gameclear.log");

    public static void Ensure()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(LogDirectory);
        Directory.CreateDirectory(HistoryDirectory);
    }
}

public static class AppLog
{
    private static readonly object Gate = new();

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? ex = null) => Write("ERROR", ex == null ? message : $"{message}: {ex.Message}");

    private static void Write(string level, string message)
    {
        try
        {
            AppPaths.Ensure();
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
            lock (Gate) File.AppendAllText(AppPaths.LatestLogFile, line, Encoding.UTF8);
        }
        catch
        {
            // Logging must never break a session.
        }
    }
}

public static class SettingsStore
{
    public const int CurrentSchemaVersion = 4;
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static AppSettings Load()
    {
        try
        {
            AppPaths.Ensure();
            if (File.Exists(AppPaths.SettingsFile))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFile), Options);
                if (loaded != null)
                {
                    loaded.DisabledAutoIds = new HashSet<string>(loaded.DisabledAutoIds ?? [], StringComparer.OrdinalIgnoreCase);
                    loaded.EnabledOptionalIds = new HashSet<string>(loaded.EnabledOptionalIds ?? [], StringComparer.OrdinalIgnoreCase);
                    loaded.AdvancedSelectedIds = new HashSet<string>(loaded.AdvancedSelectedIds ?? [], StringComparer.OrdinalIgnoreCase);
                    loaded.DashboardModuleOrder ??= [];
                    loaded.HiddenDashboardModules = new HashSet<string>(loaded.HiddenDashboardModules ?? [], StringComparer.OrdinalIgnoreCase);
                    if (loaded.SchemaVersion is null or < CurrentSchemaVersion)
                    {
                        Migrate(loaded);
                    }
                    return loaded;
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("读取设置失败，使用默认设置", ex);
        }
        return new AppSettings { SchemaVersion = CurrentSchemaVersion };
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            AppPaths.Ensure();
            settings.SchemaVersion = CurrentSchemaVersion;
            var temp = AppPaths.SettingsFile + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
            File.Move(temp, AppPaths.SettingsFile, true);
        }
        catch (Exception ex)
        {
            AppLog.Error("保存设置失败", ex);
        }
    }

    /// <summary>
    /// Older releases auto-selected a curated list. Schema 4 switches to explicit
    /// manual selection: keep only programs the user explicitly opted into and
    /// require fresh confirmation of the resulting plan.
    /// </summary>
    private static void Migrate(AppSettings old)
    {
        old.SchemaVersion = CurrentSchemaVersion;
        old.MinimizeToTrayHintShown = false;
        old.DisabledAutoIds.Remove("manual:tabtip");
        old.DisabledAutoIds.Remove("manual:gcuservice");
        old.DisabledAutoIds.Remove("manual:systraycomponent");
        old.EnabledOptionalIds.Remove("manual:gcuservice");
        old.EnabledOptionalIds.Remove("manual:gameviewerhealthd");
        old.EnabledOptionalIds.Remove("manual:systraycomponent");
        old.EnabledOptionalIds.Remove("manual:backgrounddownload");
        old.EnabledOptionalIds.Remove("manual:wpscloudsvr");
        old.DisabledAutoIds.Clear();
        var explicitlySelectable = Catalog.All.Where(c => !c.AutoClean).Select(c => c.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        old.EnabledOptionalIds.RemoveWhere(id => !explicitlySelectable.Contains(id));
        old.AcknowledgedSignature = "";
        AppLog.Warn("Settings migrated to schema v4: manual selection enabled; only explicit opt-ins are kept");
        Save(old);
    }
}

public static class Elevation
{
    public static bool IsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Starts a new elevated copy. Returns false when the user cancels UAC.</summary>
    public static bool RelaunchElevated(string arguments)
    {
        try
        {
            var exe = Environment.ProcessPath ?? System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? "";
            var psi = new System.Diagnostics.ProcessStartInfo(exe, arguments)
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppContext.BaseDirectory
            };
            System.Diagnostics.Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Warn("未获得管理员权限: " + ex.Message);
            return false;
        }
    }

}

public static class NativeMethods
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct PROCESSENTRY32W
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    private static readonly IntPtr InvalidHandleValue = new(-1);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(IntPtr hObject);

    public static Dictionary<int, int> GetParentProcessIds()
    {
        var result = new Dictionary<int, int>();
        IntPtr snapshot = CreateToolhelp32Snapshot(0x00000002, 0);
        if (snapshot == IntPtr.Zero || snapshot == InvalidHandleValue) return result;
        try
        {
            var entry = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32W>() };
            if (Process32FirstW(snapshot, ref entry))
            {
                do
                {
                    result[(int)entry.th32ProcessID] = (int)entry.th32ParentProcessID;
                } while (Process32NextW(snapshot, ref entry));
            }
        }
        finally
        {
            CloseHandle(snapshot);
        }
        return result;
    }

    public static HashSet<int> GetSelfAndAncestorPids()
    {
        var parents = GetParentProcessIds();
        var protectedPids = new HashSet<int>();
        int current = Environment.ProcessId;
        for (int depth = 0; depth < 64 && current > 0; depth++)
        {
            if (!protectedPids.Add(current)) break;
            if (!parents.TryGetValue(current, out int parent) || parent == current) break;
            current = parent;
        }
        return protectedPids;
    }

    public static MemorySnapshot ReadMemory()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref status))
        {
            return new MemorySnapshot(0, 0, 0);
        }
        return new MemorySnapshot((long)status.ullTotalPhys, (long)status.ullAvailPhys, status.dwMemoryLoad);
    }
}

public readonly record struct MemorySnapshot(long TotalBytes, long AvailableBytes, uint LoadPercent);
