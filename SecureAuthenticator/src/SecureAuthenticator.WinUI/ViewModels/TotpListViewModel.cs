using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using SecureAuthenticator.Core.Interfaces;
using SecureAuthenticator.Core.Models;
using SecureAuthenticator.Totp;
using SecureAuthenticator.WinUI.Helpers;

namespace SecureAuthenticator_WinUI.ViewModels;

public partial class TotpEntryViewModel : ObservableObject
{
    private readonly ITotpGenerator _totpGenerator;
    private readonly ICryptoService _cryptoService;
    private readonly AuthenticatorEntry _model;
    private readonly IVaultService _vaultService;
    private readonly byte[] _key;

    [ObservableProperty]
    public partial string Issuer { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string AccountName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CurrentCode { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsEditing { get; set; }

    public bool IsNotEditing => !IsEditing;

    public string CreatedAt => _model.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    public TotpEntryViewModel(AuthenticatorEntry model, ITotpGenerator totpGenerator, ICryptoService cryptoService, byte[] key, IVaultService vaultService)
    {
        _model = model;
        _totpGenerator = totpGenerator;
        _cryptoService = cryptoService;
        _key = key;
        _vaultService = vaultService;

        Issuer = model.Issuer;
        AccountName = model.AccountName;
        
        UpdateCode();
    }

    [RelayCommand]
    private void Edit()
    {
        IsEditing = true;
        OnPropertyChanged(nameof(IsNotEditing));
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        IsEditing = false;
        OnPropertyChanged(nameof(IsNotEditing));
        _model.Issuer = Issuer;
        _model.AccountName = AccountName;
        await _vaultService.UpdateEntryAsync(_model);
    }

    public void UpdateCode()
    {
        try
        {
            var secretBase32 = _cryptoService.Decrypt(_model.EncryptedSecret, _key);
            CurrentCode = _totpGenerator.GenerateCode(secretBase32);
            
            // Add space in middle for UI readability
            if (CurrentCode.Length == 6)
            {
                CurrentCode = CurrentCode.Substring(0, 3) + " " + CurrentCode.Substring(3, 3);
            }
        }
        catch
        {
            CurrentCode = Localizer.GetString("TotpEntry_Error");
        }
    }
}

public partial class TotpListViewModel : ObservableObject
{
    private readonly IVaultService _vaultService;
    private readonly ITotpGenerator _totpGenerator;
    private readonly ICryptoService _cryptoService;
    private readonly ILicenseClient _licenseClient;
    
    private DispatcherTimer? _timer;

    public ObservableCollection<TotpEntryViewModel> Entries { get; } = new();

    [ObservableProperty]
    public partial int RemainingSeconds { get; set; }

    [ObservableProperty]
    public partial string NewUri { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ErrorMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Microsoft.UI.Xaml.Media.SolidColorBrush ProgressColor { get; set; }

    public TotpListViewModel(IVaultService vaultService, ITotpGenerator totpGenerator, ICryptoService cryptoService, ILicenseClient licenseClient)
    {
        _vaultService = vaultService;
        _totpGenerator = totpGenerator;
        _cryptoService = cryptoService;
        _licenseClient = licenseClient;
    }

    public async Task InitializeAsync()
    {
        await LoadEntriesAsync();
        
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (s, e) => UpdateTimer();
        _timer.Start();
        
        UpdateTimer();
    }

    public void Unload()
    {
        _timer?.Stop();
    }

    private void UpdateTimer()
    {
        RemainingSeconds = _totpGenerator.GetRemainingSeconds();
        if (RemainingSeconds >= 15)
        {
            ProgressColor = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Green);
        }
        else if (RemainingSeconds > 5)
        {
            ProgressColor = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Orange);
        }
        else
        {
            ProgressColor = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Red);
        }

        if (RemainingSeconds == 30)
        {
            foreach (var entry in Entries)
            {
                entry.UpdateCode();
            }
        }
    }

    private async Task LoadEntriesAsync()
    {
        Entries.Clear();
        var entries = await _vaultService.GetEntriesAsync();
        var key = _vaultService.GetEncryptionKey();
        if (key == null) return;

        foreach (var entry in entries)
        {
            Entries.Add(new TotpEntryViewModel(entry, _totpGenerator, _cryptoService, key, _vaultService));
        }
    }

    [RelayCommand]
    private async Task AddEntryAsync()
    {
        ErrorMessage = string.Empty;
        if (string.IsNullOrWhiteSpace(NewUri)) return;

        try
        {
            var isPro = await _licenseClient.IsProActiveAsync();
            if (!isPro && Entries.Count >= 10)
            {
                ErrorMessage = Localizer.GetString("TotpList_Error_FreeLimit");
                return;
            }

            var entry = OtpAuthParser.Parse(NewUri);
            var key = _vaultService.GetEncryptionKey();
            if (key == null) throw new InvalidOperationException("Vault is locked");

            var encrypted = _cryptoService.Encrypt(entry.EncryptedSecret, key);
            entry.EncryptedSecret = encrypted;

            await _vaultService.AddEntryAsync(entry);
            
            Entries.Add(new TotpEntryViewModel(entry, _totpGenerator, _cryptoService, key, _vaultService));
            NewUri = string.Empty;
        }
        catch (Exception ex)
        {
            ErrorMessage = string.Format(Localizer.GetString("TotpList_Error_Generic"), ex.Message);
        }
    }
}
