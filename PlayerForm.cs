using Microsoft.Win32;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace ITWorkload.MediaAgent;

public sealed class PlayerForm : Forms.Form
{
    private readonly Forms.TextBox origin = new() { Dock = Forms.DockStyle.Top, AccessibleName = "Адрес сайта" };
    private readonly Forms.CheckBox startup = new() { Text = "Запускать при входе в Windows", AutoSize = true, AccessibleName = "Автозапуск" };
    private readonly Forms.Button apply = ActionButton("Сохранить настройки");
    private readonly Forms.Button pair = ActionButton("Подключить сайт");
    private readonly Forms.Button toggle = ActionButton("Приостановить");
    private readonly Forms.Label state = TextLabel("Запускается…", 15, true);
    private readonly Forms.Label message = TextLabel("Подготавливаем подключение к вашему сайту.", 10);
    private readonly Forms.Label track = TextLabel("Ожидание медиасессии Windows", 12, true);
    private readonly Forms.Label artist = TextLabel("Включите музыку в своём приложении.", 10);
    private readonly Forms.PictureBox cover = new() { Width = 72, Height = 72, SizeMode = Forms.PictureBoxSizeMode.Zoom, AccessibleName = "Обложка" };
    private readonly Forms.Timer poll = new() { Interval = 5000 };
    private bool polling;

    public event Action<string, bool>? ApplyRequested;
    public event Action? PairRequested;
    public event Action? ToggleRequested;
    public event Action? CopyRequested;
    public event Action? ExitRequested;
    public Func<Task<MediaSnapshot?>>? ReadMedia { get; set; }

    public PlayerForm(PlayerSettings settings)
    {
        Text = "Плеер IT Workload";
        Name = "ITWorkloadMediaSettings";
        Font = new Drawing.Font("Segoe UI", 10);
        AutoScaleMode = Forms.AutoScaleMode.Dpi;
        ClientSize = new Drawing.Size(640, 710);
        MinimumSize = new Drawing.Size(600, 680);
        StartPosition = Forms.FormStartPosition.CenterScreen;
        Icon = Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath);
        var layout = new Forms.TableLayoutPanel
        {
            Dock = Forms.DockStyle.Fill, ColumnCount = 1, Padding = new Forms.Padding(26, 22, 26, 18),
            AutoScroll = true,
        };
        layout.ColumnStyles.Add(new Forms.ColumnStyle(Forms.SizeType.Percent, 100));
        Controls.Add(layout);
        void Row(Forms.Control control)
        {
            var row = layout.RowCount++;
            layout.RowStyles.Add(new Forms.RowStyle(Forms.SizeType.AutoSize));
            control.Margin = new Forms.Padding(0, 0, 0, 13);
            control.Anchor = Forms.AnchorStyles.Left | Forms.AnchorStyles.Right;
            layout.Controls.Add(control, 0, row);
        }
        Row(TextLabel("Плеер IT Workload", 24, true));
        Row(TextLabel("Музыка из Windows — в шапке вашего сайта", 11));
        Row(state);
        message.MaximumSize = new Drawing.Size(570, 0);
        Row(message);
        var media = new Forms.TableLayoutPanel { ColumnCount = 2, AutoSize = true, Padding = new Forms.Padding(0, 7, 0, 8) };
        media.ColumnStyles.Add(new Forms.ColumnStyle(Forms.SizeType.Absolute, 90));
        media.ColumnStyles.Add(new Forms.ColumnStyle(Forms.SizeType.Percent, 100));
        media.Controls.Add(cover, 0, 0);
        media.SetRowSpan(cover, 2);
        track.MaximumSize = new Drawing.Size(475, 0);
        artist.MaximumSize = new Drawing.Size(475, 0);
        media.Controls.Add(track, 1, 0);
        media.Controls.Add(artist, 1, 1);
        Row(media);
        Row(TextLabel("Адрес вашего сайта", 10, true));
        pair.Enabled = false;
        origin.Text = settings.Origin;
        Row(origin);
        startup.Checked = StartupRegistration.Enabled;
        Row(startup);
        var actions = new Forms.FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = Forms.Padding.Empty };
        actions.Controls.Add(pair); actions.Controls.Add(apply); actions.Controls.Add(toggle);
        Row(actions);
        var help = TextLabel("Нажмите «Подключить сайт»: браузер откроется с готовым подключением. Если он запросит доступ к этому устройству — разрешите.\n\nЗакрытие этого окна оставляет плеер работать в системном трее.", 10);
        help.MaximumSize = new Drawing.Size(570, 0);
        Row(help);
        var secondary = new Forms.FlowLayoutPanel { AutoSize = true, WrapContents = true };
        var copy = ActionButton("Скопировать ключ");
        var hide = ActionButton("Свернуть к часам");
        var exit = ActionButton("Выйти из плеера");
        copy.Click += (_, _) => CopyRequested?.Invoke();
        hide.Click += (_, _) => Hide();
        exit.Click += (_, _) => ExitRequested?.Invoke();
        secondary.Controls.Add(copy); secondary.Controls.Add(hide); secondary.Controls.Add(exit);
        Row(secondary);
        pair.Click += (_, _) => PairRequested?.Invoke();
        apply.Click += (_, _) => ApplyRequested?.Invoke(origin.Text, startup.Checked);
        toggle.Click += (_, _) => ToggleRequested?.Invoke();
        poll.Tick += async (_, _) => await RefreshMedia();
        Shown += async (_, _) => { poll.Start(); await RefreshMedia(); };
        SystemEvents.UserPreferenceChanged += ThemeChanged;
        ApplyTheme();
    }

    private static Forms.Label TextLabel(string text, float size, bool bold = false) => new()
    {
        Text = text, AutoSize = true, Font = new Drawing.Font("Segoe UI", size, bold ? Drawing.FontStyle.Bold : Drawing.FontStyle.Regular),
        UseMnemonic = false,
    };
    private static Forms.Button ActionButton(string text) => new()
    {
        Text = text, AccessibleName = text, AutoSize = true, AutoSizeMode = Forms.AutoSizeMode.GrowAndShrink,
        Padding = new Forms.Padding(11, 6, 11, 6), Margin = new Forms.Padding(0, 0, 8, 8), UseVisualStyleBackColor = true,
    };
    public void SetOrigin(string value) => origin.Text = value;
    public void SetBusy(bool busy) { apply.Enabled = !busy; toggle.Enabled = !busy; }
    public void SetMessage(string text) => message.Text = text;
    public void SetRunning(bool running, string title, string detail)
    {
        state.Text = title;
        message.Text = detail;
        pair.Enabled = running;
        toggle.Text = running ? "Приостановить" : "Возобновить";
        toggle.AccessibleName = toggle.Text;
        if (running) _ = RefreshMedia();
        if (!running)
        {
            track.Text = "Подключение выключено";
            artist.Text = "Музыка на компьютере продолжает играть.";
            ReplaceCover(null);
        }
    }
    private async Task RefreshMedia()
    {
        if (polling || !Visible || !pair.Enabled || ReadMedia is null) return;
        polling = true;
        try
        {
            var value = await ReadMedia();
            if (IsDisposed || !pair.Enabled) return;
            track.Text = value is null ? "Нет активной медиасессии" : (value.Playing ? "▶ " : "Ⅱ ") + (string.IsNullOrEmpty(value.Title) ? "Без названия" : value.Title);
            artist.Text = value is null ? "Включите музыку в своём приложении Windows." : string.Join(" · ", new[] { value.Artist, value.Source }.Where(s => !string.IsNullOrEmpty(s)));
            Drawing.Image? image = null;
            if (value?.Artwork is { } art)
            {
                try
                {
                    using var stream = new MemoryStream(Convert.FromBase64String(art[(art.IndexOf(',') + 1)..]));
                    using var original = Drawing.Image.FromStream(stream);
                    image = new Drawing.Bitmap(original);
                }
                catch (ArgumentException) { }
                catch (FormatException) { }
            }
            ReplaceCover(image);
        }
        catch { if (!IsDisposed) { track.Text = "Не удалось обновить медиасессию"; artist.Text = "Windows пока не передала данные. Обновим автоматически."; } }
        finally { polling = false; }
    }
    private void ReplaceCover(Drawing.Image? value)
    {
        var old = cover.Image; cover.Image = value; old?.Dispose();
    }
    public void StopPolling() => poll.Stop();
    private void ThemeChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(ApplyTheme));
    }
    private void ApplyTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        var dark = !Forms.SystemInformation.HighContrast && key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        var background = dark ? Drawing.Color.FromArgb(30, 25, 34) : Drawing.SystemColors.Window;
        var foreground = dark ? Drawing.Color.FromArgb(244, 238, 246) : Drawing.SystemColors.WindowText;
        var input = dark ? Drawing.Color.FromArgb(49, 42, 55) : Drawing.SystemColors.Window;
        void Paint(Forms.Control control)
        {
            control.ForeColor = foreground;
            control.BackColor = control is Forms.TextBox || control is Forms.Button ? input : background;
            foreach (Forms.Control child in control.Controls) Paint(child);
        }
        Paint(this);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { SystemEvents.UserPreferenceChanged -= ThemeChanged; poll.Dispose(); ReplaceCover(null); }
        base.Dispose(disposing);
    }
}

