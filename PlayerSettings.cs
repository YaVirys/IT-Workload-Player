using Microsoft.Win32;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ITWorkload.MediaAgent;

public sealed record PlayerSettings(string Origin, string ProtectedKey)
{
    public const string DefaultOrigin = "https://itw.sladunitsa.local";
    public static string DirectoryPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IT Workload Media");
    public static string FilePath => Path.Combine(DirectoryPath, "settings.json");

    public static string? NormalizeOrigin(string value)
    {
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) || !string.IsNullOrEmpty(uri.UserInfo)) return null;
        var origin = uri.GetLeftPart(UriPartial.Authority);
        return AgentSecurity.ValidOrigin(origin) ? origin : null;
    }
    public string Key => Encoding.ASCII.GetString(ProtectedData.Unprotect(Convert.FromBase64String(ProtectedKey), null, DataProtectionScope.CurrentUser));
    public static PlayerSettings Create(string origin) => new(origin, Convert.ToBase64String(
        ProtectedData.Protect(Encoding.ASCII.GetBytes(Convert.ToHexString(RandomNumberGenerator.GetBytes(32))), null, DataProtectionScope.CurrentUser)));
    public static PlayerSettings Load()
    {
        if (File.Exists(FilePath))
        {
            // Fail visibly on damaged settings; never silently lose an existing pairing.
            var settings = JsonSerializer.Deserialize<PlayerSettings>(File.ReadAllText(FilePath))
                ?? throw new InvalidDataException("Файл настроек пуст.");
            if (!AgentSecurity.ValidOrigin(settings.Origin) || settings.Key.Length != 64) throw new InvalidDataException("Настройки плеера повреждены.");
            return settings;
        }
        var created = Create(DefaultOrigin);
        created.Save();
        return created;
    }
    public void Save()
    {
        Directory.CreateDirectory(DirectoryPath);
        var temporary = Path.Combine(DirectoryPath, "settings-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            // Never serialize the public decrypted Key property.
            File.WriteAllText(temporary, JsonSerializer.Serialize(new { Origin, ProtectedKey }));
            File.Move(temporary, FilePath, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    public string PairingUrl => Origin + "/#itw-media-key=" + Key;
}

public static class StartupRegistration
{
    private const string RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "ITWorkloadMedia";
    public static string Command(string executable) => "\"" + executable + "\" --background";
    public static bool Enabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryPath);
            return string.Equals(key?.GetValue(ValueName) as string, Command(System.Windows.Forms.Application.ExecutablePath), StringComparison.OrdinalIgnoreCase);
        }
    }
    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RegistryPath);
        if (enabled) key.SetValue(ValueName, Command(System.Windows.Forms.Application.ExecutablePath), RegistryValueKind.String);
        else key.DeleteValue(ValueName, false);
    }
}

