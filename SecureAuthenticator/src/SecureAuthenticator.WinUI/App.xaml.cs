using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using SecureAuthenticator.Core.Interfaces;
using SecureAuthenticator.Crypto;
using SecureAuthenticator.License;
using SecureAuthenticator.Totp;
using SecureAuthenticator.Vault;
using SecureAuthenticator_WinUI.ViewModels;

namespace SecureAuthenticator_WinUI;

public partial class App : Application
{
    private Window? _window;
    
    public static IServiceProvider Services { get; private set; } = null!;
    public static MainWindow? MainWindow { get; private set; }

    public App()
    {
        Services = ConfigureServices();
        InitializeComponent();
    }

    private static IServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        // Core Services
        services.AddSingleton<ICryptoService, CryptoService>();
        services.AddSingleton<IVaultService, VaultService>();
        services.AddSingleton<ITotpGenerator, TotpGenerator>();
        services.AddSingleton<ILicenseClient, MockLicenseClient>();

        // ViewModels
        services.AddTransient<SecureAuthenticator_WinUI.ViewModels.LockScreenViewModel>();
        services.AddTransient<SecureAuthenticator_WinUI.ViewModels.TotpListViewModel>();
        services.AddTransient<SecureAuthenticator_WinUI.ViewModels.ShellViewModel>();
        services.AddTransient<SecureAuthenticator_WinUI.ViewModels.SettingsViewModel>();

        return services.BuildServiceProvider();
    }

    public static T GetService<T>() where T : class
    {
        if (Services.GetService(typeof(T)) is not T service)
        {
            throw new ArgumentException($"{typeof(T)} needs to be registered in ConfigureServices.");
        }
        return service;
    }

    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        MainWindow = _window as MainWindow;
        _window.Activate();
    }
}
