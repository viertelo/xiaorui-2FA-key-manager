using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using SecureAuthenticator_WinUI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace SecureAuthenticator_WinUI.Views;

public sealed partial class LockScreenPage : Page
{
    public LockScreenViewModel ViewModel { get; }

    public LockScreenPage()
    {
        ViewModel = App.Services.GetRequiredService<LockScreenViewModel>();
        this.InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        try
        {
            await ViewModel.InitializeAsync();
        }
        catch (System.Exception ex)
        {
            ViewModel.ErrorMessage = "Init Error: " + ex.Message;
        }
    }

    private void MasterPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        ViewModel.Password = MasterPasswordBox.Password;
    }

    private void ConfirmPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        ViewModel.ConfirmPassword = ConfirmPasswordBox.Password;
    }
}
