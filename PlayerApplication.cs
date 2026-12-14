using System.Diagnostics;
using Forms = System.Windows.Forms;

namespace ITWorkload.MediaAgent;

public sealed class PlayerApplication : Forms.ApplicationContext
{
    private readonly BridgeRuntime bridge = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly PlayerForm window;
    private readonly Forms.NotifyIcon tray;
    private readonly Forms.ToolStripMenuItem pause;
    private readonly Task listener;
    private PlayerSettings settings = PlayerSettings.Load();
    private bool exiting;
    private bool changing;

    public PlayerApplication(bool background)
    {
        window = new PlayerForm(settings);
        _ = window.Handle; // Marshal pipe callbacks to this UI thread, including when hidden.
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Открыть настройки", null, (_, _) => ShowWindow());
        menu.Items.Add("Подключить сайт", null, (_, _) => OpenWebsite());
        pause = new Forms.ToolStripMenuItem("Приостановить", null, async (_, _) => await Toggle());
        menu.Items.Add(pause);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Выход", null, async (_, _) => await Quit());
        tray = new Forms.NotifyIcon
        {
            Text = "Плеер IT Workload",
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath) ?? System.Drawing.SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true,
        };
        tray.DoubleClick += (_, _) => ShowWindow();
        window.ApplyRequested += async (origin, startup) => await Apply(origin, startup);
        window.PairRequested += OpenWebsite;
        window.ToggleRequested += async () => await Toggle();
        window.CopyRequested += () => { Forms.Clipboard.SetText(settings.Key); window.SetMessage("Ключ скопирован. Его можно вставить в настройки плеера на сайте."); };
        window.FormClosing += (_, e) => { if (!exiting) { e.Cancel = true; window.Hide(); } };
        window.ExitRequested += async () => await Quit();
        window.ReadMedia = () => bridge.Read();
        listener = InstanceChannel.Listen(command =>
        {
            if (!window.IsDisposed) window.BeginInvoke(new Action(async () => { if (command == "show") ShowWindow(); else await Quit(); }));
        }, lifetime.Token);
        Microsoft.Win32.SystemEvents.SessionEnding += SessionEnding;
        if (!background) ShowWindow();
        Forms.Application.Idle += StartOnce;
    }

    private async void StartOnce(object? sender, EventArgs e)
    {
        Forms.Application.Idle -= StartOnce;
        LegacyMigration.StopOldBridge();
        await StartBridge();
    }
    private void ShowWindow()
    {
        if (window.IsDisposed) return;
        window.Show();
        if (window.WindowState == Forms.FormWindowState.Minimized) window.WindowState = Forms.FormWindowState.Normal;
        window.Activate();
    }
    private async Task StartBridge()
    {
        try
        {
            await bridge.Start(settings.Origin, settings.Key);
            window.SetRunning(true, "Плеер работает в фоне", "Теперь нажмите «Подключить сайт». Окно можно закрыть — значок останется в системном трее.");
            pause.Text = "Приостановить";
            tray.Text = "Плеер IT Workload · работает";
        }
        catch
        {
            window.SetRunning(false, "Не удалось включить подключение", "Возможно, уже запущена старая версия плеера. Закройте её окно и нажмите «Возобновить».");
            tray.Text = "Плеер IT Workload · требуется внимание";
            pause.Text = "Возобновить";
        }
    }
    private async Task Apply(string value, bool startup)
    {
        if (changing) return;
        var origin = PlayerSettings.NormalizeOrigin(value);
        if (origin is null) { window.SetMessage("Укажите HTTPS-адрес сайта. HTTP подходит только для localhost."); return; }
        changing = true;
        window.SetBusy(true);
        var previous = settings;
        try
        {
            settings = settings with { Origin = origin };
            settings.Save();
            StartupRegistration.Set(startup);
            if (previous.Origin != origin) { await bridge.Stop(); await StartBridge(); }
            window.SetOrigin(origin);
            window.SetMessage("Настройки сохранены. Автозапуск " + (startup ? "включён." : "выключен."));
        }
        catch { window.SetMessage("Не удалось сохранить настройки. Проверьте доступ к папке пользователя."); }
        finally { changing = false; window.SetBusy(false); }
    }
    private async Task Toggle()
    {
        if (changing || exiting) return;
        changing = true; window.SetBusy(true);
        try
        {
            if (bridge.Running)
            {
                await bridge.Stop();
                window.SetRunning(false, "Подключение приостановлено", "Нажмите «Возобновить», чтобы вернуть плеер на сайт.");
                pause.Text = "Возобновить"; tray.Text = "Плеер IT Workload · приостановлен";
            }
            else await StartBridge();
        }
        finally { changing = false; window.SetBusy(false); }
    }
    private void OpenWebsite()
    {
        if (!bridge.Running) { ShowWindow(); window.SetMessage("Сначала включите подключение кнопкой «Возобновить»."); return; }
        try { Process.Start(new ProcessStartInfo(settings.PairingUrl) { UseShellExecute = true }); }
        catch { window.SetMessage("Не удалось открыть браузер. Нажмите «Скопировать ключ» и подключитесь в настройках плеера сайта."); }
    }
    private void SessionEnding(object? sender, Microsoft.Win32.SessionEndingEventArgs e)
    {
        if (!window.IsDisposed) window.BeginInvoke(new Action(async () => await Quit()));
    }
    private async Task Quit()
    {
        if (exiting) return;
        exiting = true;
        lifetime.Cancel();
        tray.Visible = false;
        window.StopPolling();
        try { await bridge.Stop(); } catch { /* Exit remains available after a bridge failure. */ }
        window.Close();
        ExitThread();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Microsoft.Win32.SystemEvents.SessionEnding -= SessionEnding;
            lifetime.Cancel();
            window.Dispose();
            tray.Icon?.Dispose();
            tray.ContextMenuStrip?.Dispose();
            tray.Dispose();
            lifetime.Dispose();
        }
        base.Dispose(disposing);
    }
}

