using System.Diagnostics;

namespace ITWorkload.MediaAgent;

public static class LegacyMigration
{
    // Only the old version of this same per-user bridge; never stop media applications or services.
    public static bool IsOldBridge(string? product, int version, int session, int currentSession) =>
        product == "ITWorkload.MediaAgent" && version < 2 && session == currentSession;

    public static void StopOldBridge()
    {
        var current = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcessesByName("ITWorkload.MediaAgent"))
        {
            using (process)
            {
                if (process.Id == current.Id) continue;
                try
                {
                    var version = process.MainModule?.FileVersionInfo;
                    if (version is not null && IsOldBridge(version.ProductName, version.FileMajorPart, process.SessionId, current.SessionId))
                    {
                        process.Kill();
                        process.WaitForExit(3000);
                    }
                }
                catch (System.ComponentModel.Win32Exception) { }
                catch (InvalidOperationException) { }
            }
        }
    }
}

