using System.Drawing.Text;
using System.Diagnostics;
using GameClear.Core;

namespace GameClear.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => AppLog.Error("UI thread exception", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => AppLog.Error("Unhandled exception", e.ExceptionObject as Exception);
        try
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero))
            {
                Theme.Scale = Math.Clamp(g.DpiX / 96f, 1f, 3f);
            }
            AppPaths.Ensure();
            Theme.UseTheme(SettingsStore.Load().ThemeId);
            if (SelfUpdater.IsUpdaterInvocation(args))
            {
                Environment.ExitCode = SelfUpdater.RunInstaller(args);
                return;
            }
            bool elevatedHandoff = args.Contains("--elevated-start", StringComparer.OrdinalIgnoreCase)
                || args.Contains("--elevated-restore", StringComparer.OrdinalIgnoreCase);
            using var single = new SingleInstance();
            // During UAC handoff the old starter is still closing for a moment.
            if (!single.Acquire(elevatedHandoff ? 10000 : 0))
            {
                AppLog.Info("Another GameClear controller is already running; asking it to show its window");
                SingleInstance.SignalExisting();
                return;
            }
            if (!elevatedHandoff) SelfUpdater.CleanupOldDownloads();
            // Capture the launcher/automation host chain before UAC changes it.
            // The normal instance persists it for the elevated handoff child.
            HostProtectionContext hostContext;
            if (elevatedHandoff)
            {
                hostContext = HostProtectionContext.LoadFresh() ?? HostProtectionContext.CaptureCurrent();
                AppLog.Info("Elevated instance loaded launcher context for self-only protection: " + hostContext.Summary);
            }
            else
            {
                hostContext = HostProtectionContext.CaptureCurrent();
                if (!Elevation.IsAdministrator())
                {
                    hostContext.Save();
                    AppLog.Info("Captured launcher context for self-only protection: " + hostContext.Summary);
                }
            }
            AppLog.Info($"GameClear v0.9.1 starting | admin={Elevation.IsAdministrator()} | dpiScale={Theme.Scale:0.###} | pid={Environment.ProcessId} | args={string.Join(" ", args)}");
            var mainForm = new MainFormV4(args, single, hostContext);
            Application.Run(mainForm);
            if (mainForm.RestartForTheme)
            {
                string target = Environment.ProcessPath ?? "";
                single.Dispose();
                if (target.Length > 0)
                    Process.Start(new ProcessStartInfo(target, SelfUpdater.SkipCheckSwitch) { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("Fatal startup error", ex);
            MessageBox.Show("清场启动失败：" + ex.Message + "\n\n日志：" + AppPaths.LatestLogFile, "清场 GameClear", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
