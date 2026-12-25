using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GameClear.Core;

namespace GameClear.SelfTest;

internal static class Program
{
    private static int _passed;
    private static int _failed;
    private const string DummyName = "GameClearDummy";

    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Contains("--scan"))
        {
            var inherited = HostProtectionContext.LoadFresh();
            if (inherited != null) Console.WriteLine("Inherited host protection: " + inherited.Summary);
            var scan = ProcessScanner.Scan(SettingsStore.Load(), inherited);
            Console.WriteLine($"Selected {scan.SelectedCount} / {scan.Programs.Count} | working set {Format.Bytes(scan.SelectedMemory)} | total processes {scan.TotalProcessCount}");
            foreach (var p in scan.Programs)
            {
                string mode = p.Locked ? (p.AlwaysLocked ? "[永久锁定]" : "[高级可解锁]") : p.RequiresAdvanced ? "[高级已解禁]" : "";
                Console.WriteLine($"{(p.Selected ? "AUTO " : "     ")} {p.DisplayName,-40} {Format.Bytes(p.WorkingSetBytes),9} {p.ProcessCount,3} proc  {p.Category,-10} {mode} {(p.IsKnown ? "" : "[" + p.ProcessName + "]")}");
            }
            return 0;
        }
        string dataDir = Path.Combine(Path.GetTempPath(), "GameClear-SelfTest-" + Guid.NewGuid().ToString("N")[..8]);
        Environment.SetEnvironmentVariable("GAMECLEAR_DATA_DIR", dataDir);
        string? dummy = FindDummy();
        CleanupDummies();
        try
        {
            if (dummy == null || !File.Exists(dummy))
            {
                Console.WriteLine("FAIL: GameClearDummy.exe not found. Build GameClear.DummyGame first.");
                return 2;
            }
            Console.WriteLine("GameClear engine integration test");
            Console.WriteLine("Data dir: " + dataDir);
            Console.WriteLine("Dummy:    " + dummy);
            Console.WriteLine("Guard processes before test: " + CountDummy());
            TestPowerSnapshotReadOnly();
            TestHostContextAndCatalog();
            TestRemoteUpdateService();
            TestAdvancedModeSafety();
            TestHardwareTelemetry();
            TestStartGuardRestore(dummy);
            TestGuardCircuitBreaker(dummy);
            TestOneShotGuardDisabled(dummy);
            TestInheritedHostProtection(dummy);
            TestCrashRecovery(dummy);
            Console.WriteLine();
            Console.WriteLine($"RESULT: {_passed} passed, {_failed} failed");
            return _failed == 0 ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.WriteLine("UNEXPECTED: " + ex);
            return 1;
        }
        finally
        {
            CleanupDummies();
            try { if (Directory.Exists(dataDir)) Directory.Delete(dataDir, true); } catch { }
        }
    }

    private static void TestPowerSnapshotReadOnly()
    {
        var snap = PowerManager.Capture();
        Check(snap.OriginalSchemeGuid.Length == 36, "power scheme GUID can be read");
        Check(snap.RegistryValues.Count == 2, "Game Mode registry values can be snapshotted");
        Console.WriteLine("  Current scheme: " + snap.OriginalSchemeName + " (" + snap.OriginalSchemeGuid + ")");
    }

    private static void TestRemoteUpdateService()
    {
        Console.WriteLine();
        Console.WriteLine("[Update] GitHub release parsing, integrity verification and tamper rejection");
        var current = new Version(0, 6, 0, 0);
        Check(UpdateService.ParseTag("v0.6.1") == new Version(0, 6, 0 + 1), "release tag v0.6.1 parses as semantic version");
        Check(UpdateService.ParseTag("v1.2.3-beta+abc") == new Version(1, 2, 3), "prerelease/build suffix is ignored for ordering");
        Check(UpdateService.ParseTag("not-a-version") == null, "invalid tag is rejected");
        string digest = new('a', 64);
        string json = $$"""
        {"tag_name":"v0.6.1","body":"## 更新\r\n- 修复若干问题","html_url":"https://github.com/zhang3121/GameClear/releases/tag/v0.6.1","draft":false,"prerelease":false,
         "assets":[{"name":"README.md","size":10,"digest":"sha256:bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb","browser_download_url":"https://example.invalid/readme"},
                    {"name":"GameClear.exe","size":123456,"digest":"sha256:{{digest}}","browser_download_url":"https://example.invalid/GameClear.exe"}]}
        """;
        var parsed = UpdateService.ParseLatestRelease(json, current);
        Check(parsed.Success && parsed.UpdateAvailable && parsed.LatestText == "v0.6.1", "newer GitHub release is detected");
        Check(parsed.DownloadUrl.EndsWith("/GameClear.exe", StringComparison.Ordinal) && parsed.AssetSize == 123456, "installer asset URL and size are selected");
        Check(parsed.ExpectedSha256 == digest && UpdateService.IsSha256(parsed.ExpectedSha256), "GitHub SHA-256 digest is extracted");
        Check(parsed.ReleaseNotes.Contains("修复若干问题"), "release notes are carried into the prompt");
        Check(!UpdateService.ParseLatestRelease(json, new Version(0, 6, 1)).UpdateAvailable, "same version does not prompt again");
        Check(!UpdateService.ParseLatestRelease(json, new Version(0, 7, 0)).UpdateAvailable, "older release never downgrades");
        var noDigest = UpdateService.ParseLatestRelease(json.Replace("sha256:" + digest, ""), current);
        Check(noDigest.UpdateAvailable && string.IsNullOrEmpty(noDigest.ExpectedSha256), "missing digest is detected and never invented");
        Check(!UpdateService.IsSha256("../bad") && !UpdateService.IsSha256(new string('z', 64)), "malformed hashes are rejected");
        Check(!UpdateService.ParseLatestRelease("not json", current).Success, "invalid JSON returns a safe error");
        UpdateService.DownloadVerifiedAsync(new UpdateCheckResult { UpdateAvailable = true, DownloadUrl = "http://example.invalid/a.exe", ExpectedSha256 = digest }, Path.Combine(AppPaths.DataDirectory, "unsafe.bin")).ContinueWith(t => Check(t.IsFaulted && t.Exception!.InnerException is InvalidDataException, "non-HTTPS update URL is refused")).Wait();

        byte[] payload = Encoding.UTF8.GetBytes("GameClear updater self-test payload " + new string('x', 8000));
        string payloadHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(payload)).ToLowerInvariant();
        string goodPath = Path.Combine(AppPaths.DataDirectory, "update-good.bin");
        using (var server = new TinyHttpServer(payload))
        {
            var update = new UpdateCheckResult { UpdateAvailable = true, DownloadUrl = server.Url, ExpectedSha256 = payloadHash, AssetSize = payload.Length };
            var percents = new CaptureProgress();
            string verified = UpdateService.DownloadVerifiedAsync(update, goodPath, percents, allowInsecureLoopbackForTests: true).GetAwaiter().GetResult();
            Check(verified == payloadHash && UpdateService.ComputeSha256(goodPath) == payloadHash, "HTTPS download helper verifies and persists exact bytes");
            Check(percents.Values.Count > 0 && percents.Values[^1] == 100, "progress reaches 100 percent");
        }
        string badPath = Path.Combine(AppPaths.DataDirectory, "update-tampered.bin");
        using (var server = new TinyHttpServer(payload))
        {
            var tampered = new UpdateCheckResult { UpdateAvailable = true, DownloadUrl = server.Url, ExpectedSha256 = new string('0', 64), AssetSize = payload.Length };
            bool rejected = false;
            try { UpdateService.DownloadVerifiedAsync(tampered, badPath, allowInsecureLoopbackForTests: true).GetAwaiter().GetResult(); }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected && !File.Exists(badPath) && !File.Exists(badPath + ".part"), "tampered payload is rejected and partial files are removed");
        }
    }

    private static void TestAdvancedModeSafety()
    {
        Console.WriteLine();
        Console.WriteLine("[Advanced] Default-disabled rows unlock only by explicit opt-in; permanent floor stays locked");
        var ctx = HostProtectionContext.CaptureCurrent();
        var normal = new AppSettings { SchemaVersion = SettingsStore.CurrentSchemaVersion };
        var normalScan = ProcessScanner.Scan(normal, ctx);
        var candidates = normalScan.Programs.Where(p => p.RequiresAdvanced && p.Locked && p.LockReason.Contains("默认禁用")).ToList();
        Check(candidates.Count > 0, "default-disabled OEM/hardware/optional rows are present and locked by default");
        Check(candidates.Any(p => ProcessScanner.IsAdvancedUnlockableName(p.ProcessName)), "advanced candidates come from the advanced tier, not the permanent core tier");
        Check(ProcessScanner.IsAlwaysLockedName("svchost") && ProcessScanner.IsAlwaysLockedName("lsass") && ProcessScanner.IsAlwaysLockedName("msmpeng") && ProcessScanner.IsAlwaysLockedName("csrss"), "kernel/service/security core names are permanently locked");
        Check(!ProcessScanner.IsAlwaysLockedName("nvcontainer") && ProcessScanner.IsAdvancedUnlockableName("nvcontainer"), "OEM hardware helper is advanced-unlockable, not permanent");
        Check(!ProcessScanner.IsAlwaysLockedName("todesk") && !ProcessScanner.IsAdvancedUnlockableName("todesk"), "ordinary remote-control software is outside both locked tiers");
        var permanentIds = normalScan.Programs.Where(p => p.AlwaysLocked).Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Check(permanentIds.Count > 0 && normalScan.Programs.Where(p => permanentIds.Contains(p.Id)).All(p => p.Locked), "permanent rows are locked in normal mode");
        if (candidates.Count == 0) return;
        var chosen = candidates[0];
        var advanced = new AppSettings { SchemaVersion = SettingsStore.CurrentSchemaVersion, AdvancedMode = true };
        var before = ProcessScanner.Scan(advanced, ctx);
        Check(before.SelectedCount == 0 && before.Programs.Where(p => p.RequiresAdvanced && p.Locked == false).All(p => !p.Selected), "turning on Advanced Mode alone selects nothing automatically");
        advanced.AdvancedSelectedIds.Add(chosen.Id);
        var advScan = ProcessScanner.Scan(advanced, ctx);
        var unlocked = advScan.Programs.Single(p => p.Id == chosen.Id);
        Check(!unlocked.Locked && unlocked.RequiresAdvanced && unlocked.Selected, "explicit advanced selection unlocks and selects only that row");
        Check(unlocked.LockReason.Contains("高级模式已解禁") && unlocked.Guard == false, "advanced-unlocked row is visibly marked and never put behind respawn guard");
        Check(advScan.SelectedCount == 1, "other default-disabled rows remain unchecked after opt-in");
        Check(advScan.Programs.Where(p => permanentIds.Contains(p.Id)).All(p => p.Locked && p.AlwaysLocked), "Advanced Mode never unlocks permanent core/security/self rows");
        var stale = new AppSettings { SchemaVersion = SettingsStore.CurrentSchemaVersion };
        stale.AdvancedSelectedIds.Add(chosen.Id);
        var staleScan = ProcessScanner.Scan(stale, ctx);
        Check(staleScan.Programs.Single(p => p.Id == chosen.Id).Locked && staleScan.SelectedCount == 0, "advanced selections are ignored when Advanced Mode is off");
        SettingsStore.Save(advanced);
        var loaded = SettingsStore.Load();
        Check(loaded.AdvancedMode && loaded.AdvancedSelectedIds.Contains(chosen.Id), "Advanced Mode and its separate selections persist in settings");
        SettingsStore.Save(normal);
        var cleared = SettingsStore.Load();
        Check(!cleared.AdvancedMode && cleared.AdvancedSelectedIds.Count == 0, "normal settings remain default-off with no advanced selections");
        Console.WriteLine($"  Default scan: {normalScan.Programs.Count} rows, {candidates.Count} advanced-unlockable, {permanentIds.Count} permanently locked. Example unlocked: {chosen.DisplayName}.");
    }

    private static void TestHardwareTelemetry()
    {
        Console.WriteLine();
        Console.WriteLine("[Hardware] CPU load/frequency, optional temperature and per-fan modules");
        _ = HardwareMetricsService.Read();
        Thread.Sleep(1150);
        var sample = HardwareMetricsService.Read();
        Check(sample.CpuAvailable && !string.IsNullOrWhiteSpace(sample.CpuName), "CPU name and telemetry backend are available through Windows APIs");
        Check(sample.CpuLoadPercent >= 0 && sample.CpuLoadPercent <= 100, "CPU utilization is bounded in percent");
        Check(sample.CpuFrequencyMhz >= 0, "CPU frequency is reported in MHz without negative values");
        if (sample.CpuTemperatureC is double temp) Check(temp >= 15 && temp <= 125, "CPU/thermal-zone temperature is a plausible Celsius value");
        else Console.WriteLine("  No CPU temperature sensor was exposed on this machine; UI shows unavailable.");
        Check(sample.Fans.All(f => !string.IsNullOrWhiteSpace(f.Id) && !string.IsNullOrWhiteSpace(f.Name)), "every detected fan gets an independent named module");
        Check(sample.Fans.All(f => f.Rpm == null || f.Rpm >= 0), "fan RPM is either a real nonnegative reading or explicitly unavailable");
        Check(sample.FanCount == sample.Fans.Count, "fan module count equals detected cooling devices/sensors");
        Console.WriteLine($"  {sample.CpuName}: {sample.CpuLoadPercent:0.0}% @ {sample.CpuFrequencyMhz:0} MHz, temp={sample.CpuTemperatureC?.ToString("0") ?? "unavailable"}°C, fans={sample.Fans.Count} [{string.Join("; ", sample.Fans.Select(f => $"{f.Name}:{(f.Rpm.HasValue ? f.Rpm.Value.ToString("0") + " RPM" : "unavailable")}"))}]");
        var prefs = new AppSettings { SchemaVersion = SettingsStore.CurrentSchemaVersion, SidebarCollapsed = true, ThemeId = "violet" };
        prefs.DashboardModuleOrder.AddRange(["metric:cpu_temp", "metric:cpu_load", "fan:fan-1"]);
        prefs.HiddenDashboardModules.Add("metric:gpu_temp");
        SettingsStore.Save(prefs);
        var loaded = SettingsStore.Load();
        Check(loaded.SidebarCollapsed && loaded.DashboardModuleOrder.SequenceEqual(prefs.DashboardModuleOrder), "sidebar state and custom dashboard module order persist");
        Check(loaded.HiddenDashboardModules.Contains("metric:gpu_temp") && !loaded.HiddenDashboardModules.Contains("metric:cpu_load"), "hidden dashboard module set persists independently");
        Check(loaded.ThemeId == "violet", "selected color palette persists in settings");
        SettingsStore.Save(new AppSettings { SchemaVersion = SettingsStore.CurrentSchemaVersion, GuardRespawns = true });
    }

    private sealed class TinyHttpServer : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly Task _done;
        public string Url { get; }
        public TinyHttpServer(byte[] payload)
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            Url = $"http://127.0.0.1:{port}/GameClear.exe";
            _done = Task.Run(async () =>
            {
                try
                {
                    using var client = await _listener.AcceptTcpClientAsync();
                    using var stream = client.GetStream();
                    byte[] buffer = new byte[8192];
                    int received = 0;
                    while (received < buffer.Length)
                    {
                        int count = await stream.ReadAsync(buffer.AsMemory(received));
                        if (count <= 0) break;
                        received += count;
                        if (Encoding.ASCII.GetString(buffer, 0, received).Contains("\r\n\r\n", StringComparison.Ordinal)) break;
                    }
                    string header = $"HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(header));
                    await stream.WriteAsync(payload);
                    await stream.FlushAsync();
                }
                catch { }
            });
        }
        public void Dispose()
        {
            _listener.Stop();
            try { _done.Wait(1000); } catch { }
        }
    }

    private sealed class CaptureProgress : IProgress<int>
    {
        public List<int> Values { get; } = [];
        public void Report(int value) => Values.Add(value);
    }

    private static void TestHostContextAndCatalog()
    {
        Console.WriteLine();
        Console.WriteLine("[0] Launcher identity & manual full-process scan");
        var ctx = HostProtectionContext.CaptureCurrent();
        Check(ctx.Processes.Any(p => p.Pid == Environment.ProcessId), "captured context includes current controller");
        Check(ctx.Processes.Count >= 2, "captured context includes launcher ancestors");
        ctx.Save();
        var loaded = HostProtectionContext.LoadFresh();
        Check(loaded != null && loaded!.Processes.Any(p => p.Pid == Environment.ProcessId), "elevated child can reload fresh inherited host identities");
        var wb = Catalog.All.Single(c => c.Id == "workbuddy");
        var ds = Catalog.All.Single(c => c.Id == "deepseek_harness");
        Check(!wb.AutoClean && !ds.AutoClean, "AI/work assistants are opt-in, never auto-cleared");
        Check(!wb.Guard && !ds.Guard, "AI/work assistants are not placed behind the respawn guard");
        Check(Catalog.All.Any(c => c.Id == "ds_emulator") && Catalog.All.Any(c => c.Id == "obs"), "curated metadata remains available for names/categories/tooltips");
        var liveScan = ProcessScanner.Scan(new AppSettings { SchemaVersion = SettingsStore.CurrentSchemaVersion }, ctx);
        Check(liveScan.Programs.Count >= 10, "scanner lists all running programs, not only a curated shortlist");
        Check(liveScan.SelectedCount == 0, "manual-selection default selects nothing");
        Check(liveScan.Programs.Any(p => p.Locked), "drivers/system/OEM programs are visible but locked");
        Check(liveScan.Programs.Any(p => p.Locked && p.LockReason.Contains("清场自身")), "only actual GameClear process is labeled as self and locked");
        var aiRows = liveScan.Programs.Where(p => p.ProcessNames.Contains("deepseek harness")).ToList();
        Check(aiRows.Count > 0 && aiRows.All(p => !p.Locked), "DeepSeek Harness host is an ordinary unlocked selectable program");
        var wbRows = liveScan.Programs.Where(p => p.ProcessNames.Contains("workbuddy")).ToList();
        Check(wbRows.Count > 0 && wbRows.All(p => !p.Locked && !p.Selected), "WorkBuddy is visible, unlocked and manually selectable (unchecked by default)");
        Check(liveScan.Programs.All(p => !p.Selected || !p.Locked), "no locked program can be selected");
        Console.WriteLine("  Captured chain: " + ctx.Summary);
    }

    private static void TestInheritedHostProtection(string dummy)
    {
        Console.WriteLine();
        Console.WriteLine("[5] Launcher ancestor is an ordinary selectable target, not self");
        var launched = StartDummy(dummy);
        Check(WaitUntil(() => launched != null && CountDummy() >= 1, 3000), "controlled dummy running as simulated host");
        Process? hostProc = null;
        try
        {
            hostProc = Process.GetProcessesByName(DummyName).FirstOrDefault();
            if (hostProc == null) { Check(false, "could not inspect simulated host"); return; }
            var context = new HostProtectionContext
            {
                OriginalPid = hostProc.Id,
                CapturedUtc = DateTime.UtcNow,
                Processes = [new ProtectedProcessIdentity { Pid = hostProc.Id, Name = DummyName, StartTicksUtc = hostProc.StartTime.ToUniversalTime().Ticks }]
            };
            var settings = new AppSettings { GuardRespawns = true };
            using var engine = new SessionEngine(settings, applySystemTweaks: false, hostProtection: context);
            var scan = ProcessScanner.Scan(settings, context);
            var row = scan.Programs.FirstOrDefault(p => p.ProcessNames.Contains(DummyName, StringComparer.OrdinalIgnoreCase));
            Check(row != null && !row.Locked && string.IsNullOrEmpty(row.LockReason), "simulated launcher process is not treated as GameClear or locked");
            Check(row != null && !row.Selected, "unlocked launcher is unchecked by default");
            var info = new ProgramInfo
            {
                Id = "selftest-selectable-host", DisplayName = "模拟普通程序", ProcessNames = [DummyName],
                ProcessName = DummyName, RelaunchProcess = DummyName, RelaunchPath = dummy,
                Selected = true, Guard = true, Relaunch = true, WorkingSetBytes = 1
            };
            var started = engine.Start([info]);
            Check(started.ProgramsClosed == 1 && started.ProcessesClosed >= 1, "manually selected ordinary process was actually closed");
            Check(WaitUntil(() => CountDummy() == 0, 2500), "ordinary program closed even if named in inherited context");
            Check(engine.State == SessionState.Active && engine.Journal!.Programs[0].KilledCount >= 1, "engine journal records the manual close of the ordinary program");
            var released = engine.Restore();
            Thread.Sleep(900);
            Check(released.Reopened.Count == 0 && CountDummy() == 0, "release leaves selected ordinary program closed for manual reopen");
        }
        finally
        {
            hostProc?.Dispose();
            CleanupDummies();
        }
    }

    private static void TestStartGuardRestore(string dummy)
    {
        Console.WriteLine();
        Console.WriteLine("[1] Close -> guard respawn -> manual restore");
        var settings = new AppSettings { GuardRespawns = true };
        using var engine = new SessionEngine(settings, applySystemTweaks: false);
        Check(engine.State == SessionState.Idle && engine.PendingRecovery == null, "engine starts idle");
        var launched = StartDummy(dummy);
        Check(WaitUntil(() => CountDummy() >= 1, 3000), "controlled dummy process is running");
        var info = new ProgramInfo
        {
            Id = "selftest-dummy", DisplayName = "受控测试程序", ProcessNames = [DummyName],
            ProcessName = DummyName, RelaunchProcess = DummyName, RelaunchPath = dummy,
            Selected = true, Guard = true, Relaunch = true, WorkingSetBytes = 1
        };
        var memoryBefore = NativeMethods.ReadMemory().AvailableBytes;
        var started = engine.Start([info]);
        Check(started.ProgramsClosed == 1, "Start reports one program closed");
        Check(started.ProcessesClosed >= 1, "Start reports at least one process closed");
        Check(WaitUntil(() => CountDummy() == 0, 2500), "dummy was actually terminated");
        Check(engine.State == SessionState.Active, "session is Active after Start");
        Check(File.Exists(AppPaths.SessionFile), "active journal persisted to disk");
        Check(engine.GuardRunning, "respawn guard timer is active");
        Console.WriteLine("  Memory available before/after close (MB): "
            + $"{memoryBefore / 1048576.0:0.0} -> {NativeMethods.ReadMemory().AvailableBytes / 1048576.0:0.0}");

        // Simulate the program trying to restart itself during the game.
        var second = StartDummy(dummy);
        Check(WaitUntil(() => CountDummy() >= 1, 1800), "dummy relaunched externally during active session");
        bool guarded = WaitUntil(() => CountDummy() == 0 && (engine.Journal?.BlockedRespawns ?? 0) >= 1, 5000);
        Check(guarded, "guard automatically closed the respawned dummy");
        Check((engine.Journal?.BlockedRespawns ?? 0) >= 1, "journal records blocked respawn count");
        Check(engine.State == SessionState.Active, "session remains Active until manual restore");

        var restore = engine.Restore();
        Check(engine.State == SessionState.Idle, "Restore returns engine to Idle");
        Check(restore.Error == null, "Restore completes without error");
        Check(restore.Reopened.Count == 0, "Restore does not reopen any program automatically");
        Check(restore.FailedToReopen.Count == 0, "no relaunch failures");
        Thread.Sleep(1300);
        Check(CountDummy() == 0, "previously closed dummy stays closed after manual release");
        Check(restore.Notes.Any(n => n.Contains("不会自动打开")), "release explains that reopening is manual");
        Check(!File.Exists(AppPaths.SessionFile), "active journal removed after restore");
        Check(Directory.GetFiles(AppPaths.HistoryDirectory, "session-*.json").Length >= 1, "restored journal archived to history");
        CleanupDummies();
    }

    private static void TestCrashRecovery(string dummy)
    {
        Console.WriteLine();
        Console.WriteLine("[2] Abnormal owner exit -> settings-only recovery on next launch");
        var settings = new AppSettings { GuardRespawns = false };
        var engineA = new SessionEngine(settings, applySystemTweaks: false);
        StartDummy(dummy);
        Check(WaitUntil(() => CountDummy() >= 1, 3000), "dummy running before simulated crash");
        var info = new ProgramInfo
        {
            Id = "selftest-dummy", DisplayName = "受控测试程序", ProcessNames = [DummyName],
            ProcessName = DummyName, RelaunchProcess = DummyName, RelaunchPath = dummy,
            Selected = true, Guard = true, Relaunch = true, WorkingSetBytes = 1
        };
        engineA.Start([info]);
        Check(WaitUntil(() => CountDummy() == 0, 2500), "dummy closed before simulated crash");
        engineA.Dispose();
        // The test host is still alive, so mark the journal's owner as dead to
        // emulate the application having been killed or crashed.
        string json = File.ReadAllText(AppPaths.SessionFile);
        json = Regex.Replace(json, "\"OwnerPid\"\\s*:\\s*\\d+", "\"OwnerPid\": 999999");
        File.WriteAllText(AppPaths.SessionFile, json);
        var engineB = new SessionEngine(settings, applySystemTweaks: false);
        Check(engineB.PendingRecovery != null, "next launch detects unfinished journal");
        Check(engineB.State == SessionState.Idle, "recovery is not silently applied");
        var recovered = engineB.RestoreRecovered();
        Check(recovered.Error == null && engineB.State == SessionState.Idle, "explicit recovery succeeds and returns to Idle");
        Check(recovered.Reopened.Count == 0 && recovered.FailedToReopen.Count == 0, "recovery restores settings only and reopens nothing");
        Thread.Sleep(1300);
        Check(CountDummy() == 0, "dummy remains closed after crash recovery");
        Check(engineB.PendingRecovery == null && !File.Exists(AppPaths.SessionFile), "pending journal cleared after recovery");
        engineB.Dispose();
        CleanupDummies();
    }

    private static void TestGuardCircuitBreaker(string dummy)
    {
        Console.WriteLine();
        Console.WriteLine("[3] Repeated auto-restart -> circuit breaker releases it (no infinite kill loop)");
        var settings = new AppSettings { GuardRespawns = true };
        using var engine = new SessionEngine(settings, applySystemTweaks: false);
        StartDummy(dummy);
        Check(WaitUntil(() => CountDummy() >= 1, 3000), "dummy running before breaker test");
        var info = new ProgramInfo
        {
            Id = "selftest-dummy", DisplayName = "受控测试程序", ProcessNames = [DummyName],
            ProcessName = DummyName, RelaunchProcess = DummyName, RelaunchPath = dummy,
            Selected = true, Guard = true, Relaunch = true, WorkingSetBytes = 1
        };
        engine.Start([info]);
        Check(WaitUntil(() => CountDummy() == 0, 2500), "initial close completed");

        StartDummy(dummy);
        Check(WaitUntil(() => (engine.Journal?.Programs[0].RecloseCount ?? 0) >= 1 && CountDummy() == 0, 5000), "first automatic respawn was re-closed");
        Check(engine.Journal!.Programs[0].GuardSuppressed == false, "breaker still armed after first respawn");
        StartDummy(dummy);
        Check(WaitUntil(() => engine.Journal.Programs[0].GuardSuppressed && CountDummy() == 0, 5000), "second automatic respawn tripped the breaker");
        int killsAtBreaker = engine.Journal.BlockedRespawns;
        int blockedBefore = engine.Journal.Programs[0].RecloseCount;
        StartDummy(dummy);
        Check(WaitUntil(() => CountDummy() >= 1, 1500), "third launch is allowed to stay running");
        Thread.Sleep(3200); // at least two further guard ticks
        Check(CountDummy() >= 1, "guard no longer kills the auto-restarting program");
        Check(engine.Journal.BlockedRespawns == killsAtBreaker, "blocked-respawn counter stops growing after breaker trips");
        Check(engine.Journal.Programs[0].RecloseCount == blockedBefore, "re-close counter stops growing after breaker trips");
        Console.WriteLine($"  Breaker: initial close + {blockedBefore} guard re-close(s), then released");
        var restore = engine.Restore();
        Check(engine.State == SessionState.Idle && restore.Error == null, "manual restore still works after breaker");
        CleanupDummies();
    }

    private static void TestOneShotGuardDisabled(string dummy)
    {
        Console.WriteLine();
        Console.WriteLine("[4] Service/overlay-style entry (Guard=false) is never re-killed");
        var settings = new AppSettings { GuardRespawns = true };
        using var engine = new SessionEngine(settings, applySystemTweaks: false);
        StartDummy(dummy);
        WaitUntil(() => CountDummy() >= 1, 3000);
        var info = new ProgramInfo
        {
            Id = "selftest-dummy-oneshot", DisplayName = "受控服务型程序", ProcessNames = [DummyName],
            ProcessName = DummyName, RelaunchProcess = DummyName, RelaunchPath = dummy,
            Selected = true, Guard = false, Relaunch = false, WorkingSetBytes = 1
        };
        engine.Start([info]);
        Check(WaitUntil(() => CountDummy() == 0, 2500), "one-shot initial close completed");
        StartDummy(dummy);
        Thread.Sleep(3200);
        Check(CountDummy() >= 1, "auto-restarted one-shot program is left alone");
        Check(engine.Journal!.BlockedRespawns == 0, "no guard re-closes were attempted for Guard=false");
        Check(engine.Journal.Programs[0].GuardSuppressed == false, "one-shot entry is not marked as a breaker trip");
        engine.Restore();
        CleanupDummies();
    }

    private static Process? StartDummy(string path)
    {
        try
        {
            return Process.Start(new ProcessStartInfo(path)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(path) ?? ""
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine("  Could not start dummy: " + ex.Message);
            return null;
        }
    }

    private static int CountDummy()
    {
        try
        {
            var found = Process.GetProcessesByName(DummyName);
            int n = found.Count(p => { try { return !p.HasExited; } catch { return false; } finally { p.Dispose(); } });
            return n;
        }
        catch { return 0; }
    }

    private static void CleanupDummies()
    {
        foreach (var p in Process.GetProcessesByName(DummyName))
        {
            try { p.Kill(); } catch { } finally { p.Dispose(); }
        }
    }

    private static bool WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            if (condition()) return true;
            Thread.Sleep(80);
        }
        return condition();
    }

    private static void Check(bool condition, string name)
    {
        if (condition) { _passed++; Console.WriteLine("  PASS  " + name); }
        else { _failed++; Console.WriteLine("  FAIL  " + name); }
    }

    private static string? FindDummy()
    {
        string? dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++)
        {
            foreach (string config in new[] { "Release", "Debug" })
            {
                string candidate = Path.Combine(dir, "GameClear.DummyGame", "bin", config, "net10.0-windows", DummyName + ".exe");
                if (File.Exists(candidate)) return candidate;
                candidate = Path.Combine(dir, "GameClear", "GameClear.DummyGame", "bin", config, "net10.0-windows", DummyName + ".exe");
                if (File.Exists(candidate)) return candidate;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        return null;
    }
}
