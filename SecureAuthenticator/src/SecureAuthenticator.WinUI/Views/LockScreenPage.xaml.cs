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
        this.InitializeComponent();
        ViewModel = App.Services.GetRequiredService<LockScreenViewModel>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.InitializeAsync();
    }
}
