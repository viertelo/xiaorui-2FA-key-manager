namespace SecureAuthenticator.Core;

/// <summary>Portable builds opt in through portable.mode beside the executable.</summary>
public static class AppPaths
{
    public static string DataDirectory => ResolveDataDirectory(AppContext.BaseDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
    public static string VaultPath => Environment.GetEnvironmentVariable("SECUREAUTHENTICATOR_VAULT_PATH")
        ?? Path.Combine(DataDirectory, "vault.db");

    public static string ResolveDataDirectory(string applicationDirectory, string localAppDataDirectory) =>
        File.Exists(Path.Combine(applicationDirectory, "portable.mode"))
            ? Path.Combine(Path.GetFullPath(applicationDirectory), "Data")
            : Path.Combine(localAppDataDirectory, "SecureAuthenticator");
}
