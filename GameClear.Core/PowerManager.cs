using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GameClear.Core;

/// <summary>
/// Captures and temporarily applies only reversible, documented Windows game
/// settings: the active power scheme and Game Mode registry values.
/// </summary>
public static partial class PowerManager
{
    public const string HighPerformanceGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    private const string GameBarKey = @"Software\Microsoft\GameBar";
    private static readonly string[] GameModeValues = ["AutoGameModeEnabled", "AllowAutoGameMode"];

    [GeneratedRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.CultureInvariant)]
    private static partial Regex GuidRegex();

    public static SystemSnapshot Capture()
    {
        var snapshot = new SystemSnapshot();
        var active = QueryActiveScheme();
        snapshot.OriginalSchemeGuid = active.Guid;
        snapshot.OriginalSchemeName = active.Name;
        snapshot.AppliedSchemeGuid = HighPerformanceGuid;

        using var key = Registry.CurrentUser.OpenSubKey(GameBarKey, writable: false);
        foreach (var valueName in GameModeValues)
        {
            object? value = key?.GetValue(valueName);
            snapshot.RegistryValues.Add(new RegistryValueSnapshot
            {
                Hive = "HKCU",
                SubKey = GameBarKey,
                Name = valueName,
                Value = value == null ? null : Convert.ToInt32(value)
            });
        }
        return snapshot;
    }

    public static (bool Success, List<string> Notes) Apply(SystemSnapshot snapshot)
    {
        var notes = new List<string>();
        bool success = true;

        if (!string.Equals(snapshot.OriginalSchemeGuid, HighPerformanceGuid, StringComparison.OrdinalIgnoreCase))
        {
            if (RunPowerCfg($"/setactive {HighPerformanceGuid}"))
            {
                notes.Add("电源方案已切换到高性能");
                AppLog.Info("Power scheme -> High performance");
            }
            else
            {
                success = false;
                notes.Add("无法切换电源方案（需要管理员权限）");
                AppLog.Warn("Power scheme could not be changed");
            }
        }
        else
        {
            AppLog.Info("Power scheme already High performance; unchanged");
        }

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(GameBarKey, writable: true);
            if (key != null)
            {
                foreach (var (name, _) in snapshot.RegistryValues.Select(v => (v.Name, v.Value)))
                {
                    key.SetValue(name, 1, RegistryValueKind.DWord);
                }
                notes.Add("Windows 游戏模式已开启");
            }
        }
        catch (Exception ex)
        {
            success = false;
            notes.Add("无法设置 Windows 游戏模式");
            AppLog.Error("Failed to enable Game Mode", ex);
        }
        return (success, notes);
    }

    public static (bool Success, List<string> Notes) Restore(SystemSnapshot? snapshot)
    {
        var notes = new List<string>();
        if (snapshot == null) return (true, notes);
        bool success = true;

        if (!string.IsNullOrWhiteSpace(snapshot.OriginalSchemeGuid))
        {
            if (RunPowerCfg($"/setactive {snapshot.OriginalSchemeGuid}"))
            {
                notes.Add($"已恢复电源方案：{snapshot.OriginalSchemeName}");
                AppLog.Info("Power scheme restored: " + snapshot.OriginalSchemeGuid);
            }
            else
            {
                success = false;
                notes.Add("恢复电源方案失败");
                AppLog.Warn("Power scheme restore failed");
            }
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(GameBarKey, writable: true);
            if (key != null)
            {
                foreach (var value in snapshot.RegistryValues)
                {
                    if (value.Value.HasValue) key.SetValue(value.Name, value.Value.Value, RegistryValueKind.DWord);
                    else key.DeleteValue(value.Name, throwOnMissingValue: false);
                }
                notes.Add("已恢复原游戏模式设置");
            }
        }
        catch (Exception ex)
        {
            success = false;
            notes.Add("恢复游戏模式设置失败");
            AppLog.Error("Failed to restore Game Mode", ex);
        }
        return (success, notes);
    }

    public static (string Guid, string Name) QueryActiveScheme()
    {
        var (ok, output, _) = CapturePowerCfg("/getactivescheme");
        if (ok)
        {
            var match = GuidRegex().Match(output);
            if (match.Success)
            {
                string guid = match.Value.ToLowerInvariant();
                string name = guid switch
                {
                    HighPerformanceGuid => "高性能",
                    "381b4222-f694-41f0-9685-ff5bb260df2e" => "平衡",
                    "a1841308-3541-4fab-bc81-f71556f20b4a" => "节能",
                    "e9a42b02-d5df-448d-aa00-03f14749eb61" => "卓越性能",
                    _ => "当前电源方案"
                };
                return (guid, name);
            }
        }
        return ("", "未知");
    }

    private static bool RunPowerCfg(string arguments)
    {
        return CapturePowerCfg(arguments, out _, out _);
    }

    private static (bool Ok, string Output, string Error) CapturePowerCfg(string arguments)
    {
        return CapturePowerCfg(arguments, out string output, out string error) ? (true, output, error) : (false, output, error);
    }

    private static bool CapturePowerCfg(string arguments, out string output, out string error)
    {
        try
        {
            var psi = new ProcessStartInfo("powercfg.exe", arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8,
                StandardErrorEncoding = System.Text.Encoding.UTF8
            };
            using var p = Process.Start(psi);
            if (p == null) { output = ""; error = "powercfg did not start"; return false; }
            output = p.StandardOutput.ReadToEnd();
            error = p.StandardError.ReadToEnd();
            if (!p.WaitForExit(5000)) { try { p.Kill(); } catch { } output = ""; error = "timeout"; return false; }
            return p.ExitCode == 0;
        }
        catch (Exception ex)
        {
            output = "";
            error = ex.Message;
            return false;
        }
    }
}
