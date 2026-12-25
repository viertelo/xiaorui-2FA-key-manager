using System.Text.Json;

namespace SecureAuthenticator.Core;

public sealed class AppPreferences
{
    public int Theme { get; set; }
    public int AutoLockMinutes { get; set; } = 5;

    private static string DefaultPath => Path.Combine(AppPaths.DataDirectory, "settings.json");

    public AppPreferences Clone() => new() { Theme = Theme, AutoLockMinutes = AutoLockMinutes };

    public static AppPreferences Load(string? pathOverride = null)
    {
        try
        {
            string path = pathOverride ?? DefaultPath;
            var p = JsonSerializer.Deserialize<AppPreferences>(File.ReadAllText(path));
            return p != null && p.Theme is >= 0 and <= 2 && p.AutoLockMinutes is 0 or 1 or 5 or 15 or 30 ? p : new();
        }
        catch { return new(); }
    }

    public void Save(string? pathOverride = null)
    {
        string path = pathOverride ?? DefaultPath;
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this));
            File.Move(temp, path, true);
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); }
            catch { /* Never mask primary save error. */ }
        }
    }
}
