using Microsoft.UI.Xaml;
using SecureAuthenticator.Crypto;
using SecureAuthenticator.Vault;
using SecureAuthenticator.Backup;
namespace SecureAuthenticator_WinUI;
public partial class App : Application
{
    public static MainWindow? MainWindow { get; private set; }
    public static CryptoService Crypto { get; } = new();
    public static VaultService Vault { get; } = new(Crypto, SecureAuthenticator.Core.AppPaths.VaultPath);
    public static BackupService Backup { get; } = new(Crypto);
    private Mutex? _instance;
    public App()
    {
        InitializeComponent();
        UnhandledException += (_, _) => Vault.Lock();
    }
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        string suffix = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(SecureAuthenticator.Core.BrowserProtocol.PipeName)));
        _instance = new Mutex(true, @"Local\SecureAuthenticator-" + suffix, out bool created);
        if (!created) { Exit(); return; }
        MainWindow = new MainWindow();
        MainWindow.Closed += (_, _) => { Vault.Dispose(); _instance.Dispose(); };
        MainWindow.Activate();
    }
}
