using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SecureAuthenticator.Core.Interfaces;
using SecureAuthenticator.WinUI.Helpers;
using System.Threading.Tasks;

namespace SecureAuthenticator_WinUI.ViewModels;

public partial class LockScreenViewModel : ObservableObject
{
    private readonly IVaultService _vaultService;

    [ObservableProperty]
    public partial string Password { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ErrorMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsFirstTimeSetup { get; set; }

    [ObservableProperty]
    public partial string HeaderMessage { get; set; } = Localizer.GetString("LockScreen_EnterMasterPassword");

    [ObservableProperty]
    public partial string ButtonText { get; set; } = Localizer.GetString("LockScreen_Unlock");

    [ObservableProperty]
    public partial string ConfirmPassword { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Microsoft.UI.Xaml.Visibility FirstTimeSetupVisibility { get; set; } = Microsoft.UI.Xaml.Visibility.Collapsed;

    [ObservableProperty]
    public partial string PasswordHeader { get; set; } = Localizer.GetString("LockScreen_Password");

    [ObservableProperty]
    public partial string ConfirmPasswordHeader { get; set; } = Localizer.GetString("LockScreen_ConfirmMasterPassword");

    [ObservableProperty]
    public partial string FirstTimeSetupTip { get; set; } = Localizer.GetString("LockScreen_FirstTimeSetupTip");

    [ObservableProperty]
    public partial string SecurityTip { get; set; } = Localizer.GetString("LockScreen_SecurityTip");

    public LockScreenViewModel(IVaultService vaultService)
    {
        _vaultService = vaultService;
    }

    public async Task InitializeAsync()
    {
        await _vaultService.InitializeAsync();
        IsFirstTimeSetup = !await _vaultService.HasVaultAsync();
        HeaderMessage = IsFirstTimeSetup ? Localizer.GetString("LockScreen_CreateMasterPassword") : Localizer.GetString("LockScreen_EnterMasterPassword");
        ButtonText = IsFirstTimeSetup ? Localizer.GetString("LockScreen_CreateVault") : Localizer.GetString("LockScreen_Unlock");
        FirstTimeSetupVisibility = IsFirstTimeSetup ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
    }

    [RelayCommand]
    private async Task UnlockAsync()
    {
        ErrorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = Localizer.GetString("LockScreen_Error_EmptyPassword");
            return;
        }

        if (IsFirstTimeSetup)
        {
            if (Password != ConfirmPassword)
            {
                ErrorMessage = Localizer.GetString("LockScreen_Error_PasswordMismatch");
                return;
            }

            await _vaultService.SetupVaultAsync(Password);
            App.MainWindow?.NavigateTo(typeof(Views.ShellPage));
        }
        else
        {
            bool success = await _vaultService.UnlockAsync(Password);
            if (success)
            {
                App.MainWindow?.NavigateTo(typeof(Views.ShellPage));
            }
            else
            {
                ErrorMessage = Localizer.GetString("LockScreen_Error_InvalidPassword");
            }
        }
        
        Password = string.Empty;
        ConfirmPassword = string.Empty;
    }
}
