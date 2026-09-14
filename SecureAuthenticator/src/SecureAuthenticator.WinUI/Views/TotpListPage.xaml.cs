using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using SecureAuthenticator_WinUI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace SecureAuthenticator_WinUI.Views;

public sealed partial class TotpListPage : Page
{
    public TotpListViewModel ViewModel { get; }

    public TotpListPage()
    {
        ViewModel = App.Services.GetRequiredService<TotpListViewModel>();
        this.InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.InitializeAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        ViewModel.Unload();
    }
}
