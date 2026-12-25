using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Management;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace GameClear.Core;

public sealed record FanSnapshot(string Id, string Name, double? Rpm, string Hardware, string Status);

/// <summary>
/// CPU load/frequency come from Windows APIs and work on any Windows PC.
/// CPU temperature and fan RPM depend on firmware/EC sensors exposed through
/// LibreHardwareMonitor; missing sensors stay unavailable rather than fabricated.
/// </summary>
public sealed record HardwareSnapshot(
    bool CpuAvailable,
    string CpuName,
    double CpuLoadPercent,
    double CpuFrequencyMhz,
    double? CpuTemperatureC,
    IReadOnlyList<FanSnapshot> Fans,
    string SensorNote,
    DateTime SampledUtc)
{
    public static HardwareSnapshot Unavailable => new(false, "", 0, 0, null, [], "正在检测硬件传感器…", DateTime.MinValue);
    public int FanCount => Fans.Count;
}

public static class HardwareMetricsService
{
    private static readonly object Gate = new();
    private static Computer? _computer;
    private static bool _openAttempted;
    private static string _sensorNote = "";
    private static ulong _prevIdle, _prevKernel, _prevUser;
    private static bool _hasCpuTimes;
    private static PerformanceCounter[]? _thermalCounters;
    private static bool _thermalInit;
    private static List<FanSnapshot>? _wmiFans;

    public static HardwareSnapshot Read()
    {
        lock (Gate)
        {
            string cpuName = ReadCpuName();
            try
            {
                ReadCpuTimes(out double load);
                double freq = ReadCpuFrequencyMhz();
                EnsureComputer();
                double? temp = null;
                var fans = new List<FanSnapshot>();
                if (_computer != null)
                {
                    foreach (var hardware in _computer.Hardware) UpdateRecursive(hardware);
                    foreach (var hardware in _computer.Hardware)
                    {
                        foreach (var sensor in hardware.Sensors)
                        {
                            if (sensor.Value is not float value || float.IsNaN(value) || float.IsInfinity(value)) continue;
                            if (sensor.SensorType == SensorType.Fan)
                            {
                            double rpm = Math.Max(0, value);
                                if (rpm <= 0) continue;
                                string id = string.IsNullOrWhiteSpace(sensor.Identifier.ToString()) ? hardware.Identifier + "/fan/" + sensor.Index : sensor.Identifier.ToString();
                                if (!fans.Any(f => f.Id == id))
                                    fans.Add(new FanSnapshot(id, CleanSensorName(sensor.Name, hardware.Name), rpm, hardware.Name, "硬件传感器"));
                            }
                        }
                    }
                    foreach (var hardware in _computer.Hardware.Where(h => h.HardwareType == HardwareType.Cpu))
                    {
                        var temps = hardware.Sensors.Where(s => s.SensorType == SensorType.Temperature).Where(s => s.Value is float v && !float.IsNaN(v) && !float.IsInfinity(v) && v >= 1 && v <= 130).ToList();
                        var pick = temps.FirstOrDefault(s => s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase))
                            ?? temps.FirstOrDefault(s => s.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Tdie", StringComparison.OrdinalIgnoreCase))
                            ?? temps.FirstOrDefault(s => s.Name.Contains("Core Average", StringComparison.OrdinalIgnoreCase))
                            ?? temps.FirstOrDefault(s => s.Name.Contains("Core Max", StringComparison.OrdinalIgnoreCase))
                            ?? temps.FirstOrDefault(s => !s.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase));
                        if (pick?.Value is float selected) { temp = Math.Round(selected, 0); break; }
                    }
                    // Laptop fans are sometimes exposed on a SuperIO/EC child rather than the root motherboard row.
                    foreach (var hardware in _computer.Hardware.SelectMany(h => h.SubHardware))
                    {
                        foreach (var sensor in hardware.Sensors)
                        {
                            if (sensor.SensorType != SensorType.Fan || sensor.Value is not float value || float.IsNaN(value) || float.IsInfinity(value) || value <= 0) continue;
                            string id = string.IsNullOrWhiteSpace(sensor.Identifier.ToString()) ? hardware.Identifier + "/fan/" + sensor.Index : sensor.Identifier.ToString();
                            if (!fans.Any(f => f.Id == id))
                                fans.Add(new FanSnapshot(id, CleanSensorName(sensor.Name, hardware.Name), Math.Max(0, value), hardware.Name, "硬件传感器"));
                        }
                    }
                }
                if (temp == null) temp = ReadAcpiTemperature();
                if (fans.Count == 0) fans = ReadWindowsFans();
                string note = _sensorNote;
                if (temp != null && temp < 100 && _sensorNote.Length == 0) note = "CPU 温度来自 ACPI 热区；";
                return new HardwareSnapshot(true, cpuName, Math.Round(load, 1), Math.Round(freq, 0), temp == null ? null : Math.Round(temp.Value, 0), fans, note, DateTime.UtcNow);
            }
            catch (Exception ex)
            {
                AppLog.Warn("Hardware metrics read failed: " + ex.Message);
                _sensorNote = "传感器暂不可用：" + ex.Message;
                return new HardwareSnapshot(false, cpuName, 0, 0, null, [], _sensorNote, DateTime.UtcNow);
            }
        }
    }

    private static void UpdateRecursive(IHardware hardware)
    {
        hardware.Update();
        foreach (var child in hardware.SubHardware) UpdateRecursive(child);
    }

    private static void EnsureComputer()
    {
        if (_openAttempted) return;
        _openAttempted = true;
        try
        {
            _computer = new Computer { IsCpuEnabled = true, IsMotherboardEnabled = true, IsControllerEnabled = true };
            _computer.Open();
            _sensorNote = "";
        }
        catch (Exception ex)
        {
            _computer = null;
            _sensorNote = "温度/风扇传感器不可用：" + ex.Message;
            AppLog.Warn("Sensor backend unavailable: " + ex.Message);
        }
    }

    private static double? ReadAcpiTemperature()
    {
        try
        {
            if (!_thermalInit)
            {
                _thermalInit = true;
                var category = new PerformanceCounterCategory("Thermal Zone Information");
                var found = new List<PerformanceCounter>();
                foreach (string instance in category.GetInstanceNames())
                {
                    foreach (var counter in category.GetCounters(instance))
                    {
                        if (string.Equals(counter.CounterName, "Temperature", StringComparison.OrdinalIgnoreCase)) found.Add(counter);
                        else counter.Dispose();
                    }
                }
                _thermalCounters = found.ToArray();
            }
            if (_thermalCounters == null) return null;
            foreach (var counter in _thermalCounters)
            {
                try
                {
                    float value = counter.NextValue();
                    // ACPI counters report deci-Kelvin on some systems and Kelvin on others.
                    double celsius = value > 1500 ? value / 10.0 - 273.15 : value - 273.15;
                    if (celsius >= 15 && celsius <= 125) return celsius;
                }
                catch { }
            }
        }
        catch (Exception ex) { AppLog.Warn("ACPI thermal counter unavailable: " + ex.Message); }
        return null;
    }

    private static List<FanSnapshot> ReadWindowsFans()
    {
        if (_wmiFans != null) return _wmiFans;
        var fans = new List<FanSnapshot>();
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT DeviceID, DesiredSpeed, Status FROM Win32_Fan");
            int index = 0;
            foreach (ManagementObject device in searcher.Get())
            {
                index++;
                double? rpm = null;
                try
                {
                    object? speed = device["DesiredSpeed"];
                    if (speed != null && double.TryParse(speed.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double parsed) && parsed > 0) rpm = parsed;
                }
                catch { }
                string id = "wmi:fan:" + (device["DeviceID"]?.ToString() ?? index.ToString());
                string name = $"风扇 {index}";
                string status = rpm.HasValue ? "Windows 冷却设备" : "固件未公开转速";
                fans.Add(new FanSnapshot(id, name, rpm, "Win32_Fan", status));
            }
        }
        catch (Exception ex) { AppLog.Warn("Win32_Fan unavailable: " + ex.Message); }
        // Cache only successful non-empty enumeration; retry later if WMI was temporarily busy.
        if (fans.Count > 0) _wmiFans = fans;
        return fans;
    }

    private static string CleanSensorName(string name, string hardware)
    {
        string n = (name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(n)) n = "Fan";
        return n;
    }

    private static string ReadCpuName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            string? name = key?.GetValue("ProcessorNameString") as string;
            if (!string.IsNullOrWhiteSpace(name)) return name.Trim();
        }
        catch { }
        return Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "CPU";
    }

    private static void ReadCpuTimes(out double load)
    {
        load = 0;
        try
        {
            if (!GetSystemTimes(out var idle, out var kernel, out var user)) return;
            ulong i = ToUlong(idle), k = ToUlong(kernel), u = ToUlong(user);
            if (_hasCpuTimes)
            {
                ulong di = i - _prevIdle, dk = k - _prevKernel, du = u - _prevUser;
                ulong total = dk + du;
                if (total > 0) load = Math.Clamp(100.0 * (total - di) / total, 0, 100);
            }
            _prevIdle = i; _prevKernel = k; _prevUser = u; _hasCpuTimes = true;
        }
        catch { }
    }

    private static ulong ToUlong(FILETIME time) => ((ulong)time.High << 32) | time.Low;

    private static double ReadCpuFrequencyMhz()
    {
        try
        {
            int count = Environment.ProcessorCount;
            int size = Marshal.SizeOf<PROCESSOR_POWER_INFORMATION>();
            IntPtr buffer = Marshal.AllocHGlobal(size * count);
            try
            {
                uint status = CallNtPowerInformation(11, IntPtr.Zero, 0, buffer, (uint)(size * count));
                if (status != 0) return 0;
                double sum = 0; int valid = 0;
                for (int i = 0; i < count; i++)
                {
                    var info = Marshal.PtrToStructure<PROCESSOR_POWER_INFORMATION>(buffer + i * size);
                    if (info.CurrentMhz > 0) { sum += info.CurrentMhz; valid++; }
                }
                return valid > 0 ? sum / valid : 0;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        catch { return 0; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME { public uint Low; public uint High; }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESSOR_POWER_INFORMATION
    {
        public uint Number, MaxMhz, CurrentMhz, MhzLimit, MaxIdleState, CurrentIdleState;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

    [DllImport("powrprof.dll")]
    private static extern uint CallNtPowerInformation(int informationLevel, IntPtr inputBuffer, uint inputBufferLength, IntPtr outputBuffer, uint outputBufferLength);
}
