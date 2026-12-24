using System.Diagnostics;
using System.Globalization;

namespace GameClear.Core;

public readonly record struct GpuSnapshot(bool Available, double UsedMb, double TotalMb, double Utilization, double TemperatureC, double PowerW, string Name)
{
    public double FreeMb => Math.Max(0, TotalMb - UsedMb);
    public static GpuSnapshot Unavailable => new(false, 0, 0, 0, 0, 0, "");
}

public static class MetricsService
{
    private static readonly Lazy<string?> NvidiaSmiPath = new(FindNvidiaSmi);

    public static GpuSnapshot ReadGpu()
    {
        string? smi = NvidiaSmiPath.Value;
        if (smi == null) return GpuSnapshot.Unavailable;
        try
        {
            var psi = new ProcessStartInfo(smi,
                "--query-gpu=name,memory.used,memory.total,utilization.gpu,temperature.gpu,power.draw --format=csv,noheader,nounits")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var p = Process.Start(psi);
            if (p == null) return GpuSnapshot.Unavailable;
            string line = p.StandardOutput.ReadLine() ?? "";
            if (!p.WaitForExit(1800))
            {
                try { p.Kill(); } catch { }
                return GpuSnapshot.Unavailable;
            }
            if (p.ExitCode != 0) return GpuSnapshot.Unavailable;
            var parts = line.Split(',').Select(x => x.Trim()).ToArray();
            if (parts.Length < 6) return GpuSnapshot.Unavailable;
            if (!TryNum(parts[1], out double used) || !TryNum(parts[2], out double total)) return GpuSnapshot.Unavailable;
            TryNum(parts[3], out double util);
            TryNum(parts[4], out double temp);
            TryNum(parts[5], out double power);
            return new GpuSnapshot(true, used, total, util, temp, power, parts[0]);
        }
        catch (Exception ex)
        {
            AppLog.Warn("GPU metrics unavailable: " + ex.Message);
            return GpuSnapshot.Unavailable;
        }
    }

    private static bool TryNum(string text, out double value)
    {
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static string? FindNvidiaSmi()
    {
        var candidates = new List<string>();
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                try { candidates.Add(Path.Combine(dir.Trim('"'), "nvidia-smi.exe")); } catch { }
            }
        }
        candidates.Add(Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe"));
        candidates.Add(@"C:\Program Files\NVIDIA Corporation\NVSMI\nvidia-smi.exe");
        return candidates.FirstOrDefault(File.Exists);
    }
}
