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
    private string _password = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isFirstTimeSetup;

    [ObservableProperty]
    private string _headerMessage = Localizer.GetString("LockScreen_EnterMasterPassword");

    [ObservableProperty]
    private string _buttonText = Localizer.GetString("LockScreen_Unlock");

    [ObservableProperty]
    private string _confirmPassword = string.Empty;

    [ObservableProperty]
    private Microsoft.UI.Xaml.Visibility _firstTimeSetupVisibility = Microsoft.UI.Xaml.Visibility.Collapsed;

    [ObservableProperty]
    private string _passwordHeader = Localizer.GetString("LockScreen_Password");

    [ObservableProperty]
    private string _confirmPasswordHeader = Localizer.GetString("LockScreen_ConfirmMasterPassword");

    [ObservableProperty]
    private string _firstTimeSetupTip = Localizer.GetString("LockScreen_FirstTimeSetupTip");

    [ObservableProperty]
    private string _securityTip = Localizer.GetString("LockScreen_SecurityTip");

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
