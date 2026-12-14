using System.Diagnostics;
using ITWorkload.MediaAgent;
using Forms = System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--self-test"))
        {
            ProtocolChecks.Run().GetAwaiter().GetResult();
            DesktopChecks.Run();
            return 0;
        }
        if (args.Contains("--probe"))
        {
            var probe = new WindowsMedia();
            var first = probe.Read().GetAwaiter().GetResult();
            var again = probe.Read().GetAwaiter().GetResult();
            Console.WriteLine(first is null ? "NO_SESSION" : "ACTIVE_SESSION: playing=" + first.Playing + "; artwork=" + (first.Artwork is not null) + "; stableSessionId=" + (first.Id == again?.Id));
            return 0;
        }
        if (args.Contains("--shutdown")) return InstanceChannel.Send("shutdown") ? 0 : 1;
        if (!Environment.UserInteractive || Process.GetCurrentProcess().SessionId == 0) return 2;
        using var mutex = new Mutex(true, InstanceChannel.Name, out var firstInstance);
        if (!firstInstance) { InstanceChannel.Send("show"); return 0; }
        ApplicationConfiguration.Initialize();
        Forms.Application.SetUnhandledExceptionMode(Forms.UnhandledExceptionMode.CatchException);
        Forms.Application.ThreadException += (_, _) => Forms.MessageBox.Show(
            "Не удалось выполнить действие. Откройте настройки плеера и повторите попытку.", "Плеер IT Workload", Forms.MessageBoxButtons.OK, Forms.MessageBoxIcon.Warning);
        try
        {
            using var context = new PlayerApplication(args.Contains("--background"));
            Forms.Application.Run(context);
            return 0;
        }
        catch (Exception error)
        {
            Forms.MessageBox.Show("Не удалось запустить плеер. " + error.Message, "Плеер IT Workload", Forms.MessageBoxButtons.OK, Forms.MessageBoxIcon.Error);
            return 1;
        }
    }
}

