using System.Diagnostics;
using GameClear.Core;

namespace GameClear.App;

/// <summary>
/// The newly downloaded binary acts as its own tiny installer. It waits for the
/// old UI to exit, re-verifies its hash, replaces the original exe and relaunches.
/// </summary>
internal static class SelfUpdater
{
    internal const string ApplySwitch = "--apply-update";
    internal const string SkipCheckSwitch = "--skip-update-check";

    internal static bool IsUpdaterInvocation(string[] args) => args.Length > 0 && string.Equals(args[0], ApplySwitch, StringComparison.OrdinalIgnoreCase);

    internal static bool CanWriteDirectory(string targetPath)
    {
        try
        {
            string directory = Path.GetDirectoryName(targetPath) ?? "";
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return false;
            string probe = Path.Combine(directory, ".gameclear-write-" + Guid.NewGuid().ToString("N") + ".tmp");
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch { return false; }
    }

    internal static bool StartInstaller(string pendingExe, string targetExe, int parentPid, string expectedSha256, out string error)
    {
        error = "";
        try
        {
            bool needsElevation = !Elevation.IsAdministrator() && !CanWriteDirectory(targetExe);
            string arguments = $"{ApplySwitch} \"{targetExe}\" {parentPid} {expectedSha256}";
            var psi = new ProcessStartInfo
            {
                FileName = pendingExe,
                Arguments = arguments,
                UseShellExecute = needsElevation,
                WorkingDirectory = Path.GetDirectoryName(pendingExe) ?? AppPaths.UpdatesDirectory
            };
            if (needsElevation) psi.Verb = "runas";
            var process = Process.Start(psi);
            if (process == null) { error = "系统没有启动更新程序"; return false; }
            process.Dispose();
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            AppLog.Error("Could not start updater", ex);
            return false;
        }
    }

    internal static int RunInstaller(string[] args)
    {
        string self = Environment.ProcessPath ?? "";
        string target = args.Length > 1 ? args[1] : "";
        string expected = args.Length > 3 ? args[3].Trim().ToLowerInvariant() : "";
        if (args.Length < 4 || !int.TryParse(args[2], out int oldPid) || string.IsNullOrWhiteSpace(self) || string.IsNullOrWhiteSpace(target))
        {
            AppLog.Error("Updater arguments are invalid");
            MessageBox.Show("自动更新启动参数无效，请从 Releases 页面手动下载新版。", "清场自动更新", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 2;
        }
        string logContext = $"updater={self} target={target} oldPid={oldPid}";
        try
        {
            AppLog.Info("Updater started: " + logContext);
            if (!UpdateService.IsSha256(expected)) throw new InvalidDataException("更新摘要格式无效");
            string selfHash = UpdateService.ComputeSha256(self);
            if (!string.Equals(selfHash, expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("更新程序自身的 SHA-256 不一致");
            try
            {
                using var old = Process.GetProcessById(oldPid);
                if (!old.HasExited && !old.WaitForExit(30000)) throw new TimeoutException("旧版本清场还没有完全退出，无法替换文件");
            }
            catch (ArgumentException) { /* Already exited. */ }
            string targetDirectory = Path.GetDirectoryName(target) ?? throw new InvalidOperationException("目标路径无效");
            if (!Directory.Exists(targetDirectory)) throw new DirectoryNotFoundException("找不到原程序所在目录");
            string targetTemp = Path.Combine(targetDirectory, ".GameClear.update-" + Guid.NewGuid().ToString("N") + ".tmp");
            Exception? last = null;
            bool replaced = false;
            for (int attempt = 0; attempt < 40 && !replaced; attempt++)
            {
                try
                {
                    File.Copy(self, targetTemp, true);
                    File.Move(targetTemp, target, true);
                    replaced = true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    last = ex;
                    try { if (File.Exists(targetTemp)) File.Delete(targetTemp); } catch { }
                    if (attempt < 39) Thread.Sleep(250);
                }
            }
            if (!replaced) throw new IOException("无法替换原程序文件，它可能仍被占用或目录没有写入权限", last);
            string installedHash = UpdateService.ComputeSha256(target);
            if (!string.Equals(installedHash, expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("替换后的文件校验失败");
            AppLog.Info($"Updater installed verified binary to {target}");
            try { Directory.Delete(Path.GetDirectoryName(self) ?? "", true); } catch { /* The running updater itself keeps its folder busy; next launch cleans it. */ }
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, WorkingDirectory = targetDirectory });
            return 0;
        }
        catch (Exception ex)
        {
            AppLog.Error("Updater failed: " + logContext, ex);
            try
            {
                if (File.Exists(target) && !string.Equals(Path.GetFullPath(target), Path.GetFullPath(self), StringComparison.OrdinalIgnoreCase))
                    Process.Start(new ProcessStartInfo(target, SkipCheckSwitch) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(target) ?? "" });
            }
            catch { }
            MessageBox.Show("自动更新没有完成：" + ex.Message + "\n\n原程序已保留，你也可以从 GitHub Releases 手动下载新版。", "清场自动更新", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }

    internal static void CleanupOldDownloads()
    {
        try
        {
            if (!Directory.Exists(AppPaths.UpdatesDirectory)) return;
            foreach (string dir in Directory.EnumerateDirectories(AppPaths.UpdatesDirectory))
            {
                try { Directory.Delete(dir, true); } catch { }
            }
            foreach (string file in Directory.EnumerateFiles(AppPaths.UpdatesDirectory))
            {
                try { File.Delete(file); } catch { }
            }
        }
        catch { }
    }
}
