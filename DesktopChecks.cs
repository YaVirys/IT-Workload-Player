using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ITWorkload.MediaAgent;

public static class DesktopChecks
{
    public static void Run()
    {
        var checks = 0;
        void Check(bool success, string label) { if (!success) throw new Exception(label); checks++; }
        Check(PlayerSettings.NormalizeOrigin(" https://itw.sladunitsa.local/path?a=1 ") == PlayerSettings.DefaultOrigin, "Paste full site address");
        Check(PlayerSettings.NormalizeOrigin("http://server.local") is null, "Reject insecure remote site");
        Check(PlayerSettings.NormalizeOrigin("https://user@site.local") is null, "Reject userinfo");
        Check(PlayerSettings.NormalizeOrigin("garbage") is null, "Reject invalid address");
        Check(PlayerSettings.NormalizeOrigin("http://localhost:8090/") == "http://localhost:8090", "Local development");

        var first = PlayerSettings.Create(PlayerSettings.DefaultOrigin);
        Check(first.Key.Length == 64 && first.Key.All(Uri.IsHexDigit), "Strong generated key");
        Check(!first.ProtectedKey.Contains(first.Key), "Encrypted at rest");
        var second = JsonSerializer.Deserialize<PlayerSettings>(JsonSerializer.Serialize(new { first.Origin, first.ProtectedKey }))!;
        Check(second.Key == first.Key && second.Origin == first.Origin, "DPAPI settings roundtrip");
        Check(PlayerSettings.Create(first.Origin).Key != first.Key, "Different installations get different keys");
        Check(first.PairingUrl == first.Origin + "/#itw-media-key=" + first.Key, "Pairing fragment excludes server query");
        Check(!new Uri(first.PairingUrl).Query.Contains(first.Key), "Pairing key stays out of query");
        Check(StartupRegistration.Command(@"C:\Program Files\IT Workload\Player.exe") == "\"C:\\Program Files\\IT Workload\\Player.exe\" --background", "Quoted startup path");

        Check(LegacyMigration.IsOldBridge("ITWorkload.MediaAgent", 1, 1, 1), "Old console bridge migration");
        Check(!LegacyMigration.IsOldBridge("ITWorkload.MediaAgent", 1, 0, 1), "Do not touch services or another session");
        Check(!LegacyMigration.IsOldBridge("Плеер IT Workload", 2, 1, 1), "Do not terminate the new application");
        using var form = new PlayerForm(first);
        Check(form.Text == "Плеер IT Workload", "Window title");
        form.SetRunning(true, "Проверка", "Фоновый режим");
        form.SetOrigin("https://workload.example");
        var applied = false;
        form.ApplyRequested += (origin, _) => applied = origin == "https://workload.example";
        System.Windows.Forms.Button? FindButton(System.Windows.Forms.Control root, string text)
        {
            foreach (System.Windows.Forms.Control child in root.Controls)
            {
                if (child is System.Windows.Forms.Button button && button.Text == text) return button;
                if (FindButton(child, text) is { } match) return match;
            }
            return null;
        }
        form.Show();
        FindButton(form, "Сохранить настройки")!.PerformClick();
        Check(applied, "Settings button preserves handler");
        var pairCalled = false;
        form.PairRequested += () => pairCalled = true;
        FindButton(form, "Подключить сайт")!.PerformClick();
        Check(pairCalled, "Pairing button handler");
        form.SetRunning(false, "Приостановлено", "");
        Check(FindButton(form, "Подключить сайт")!.Enabled == false, "Cannot pair a stopped bridge");
        Check(FindButton(form, "Возобновить") is not null, "Resume state");
        form.Hide();
        Console.WriteLine("PASS: " + checks + " desktop/settings checks. No startup registration changed.");
    }
}

