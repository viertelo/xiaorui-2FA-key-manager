using System.Text.Json;

namespace SecureAuthenticator.Core;

public sealed class AppPreferences
{
    public int Theme { get; set; }
    public int AutoLockMinutes { get; set; } = 5;
    /// <summary>"" = Follow system UI language, "zh-CN", "zh-TW", "en-US", "ja-JP".</summary>
    public string Language { get; set; } = "";

    private static string DefaultPath => Path.Combine(AppPaths.DataDirectory, "settings.json");

    public AppPreferences Clone() => new() { Theme = Theme, AutoLockMinutes = AutoLockMinutes, Language = Language };

    public static AppPreferences Load(string? pathOverride = null)
    {
        try
        {
            string path = pathOverride ?? DefaultPath;
            var p = JsonSerializer.Deserialize<AppPreferences>(File.ReadAllText(path));
            if (p == null || p.Theme is < 0 or > 2 || p.AutoLockMinutes is not (0 or 1 or 5 or 15 or 30))
                return new();
            if (p.Language is not ("" or "zh-CN" or "zh-TW" or "en-US" or "ja-JP")) p.Language = "";
            return p;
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
