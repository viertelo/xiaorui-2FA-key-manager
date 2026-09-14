using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SecureAuthenticator_WinUI.ViewModels;
using System;
using System.Linq;

namespace SecureAuthenticator_WinUI.Views;

public sealed partial class ShellPage : Page
{
    public ShellViewModel ViewModel { get; }

    public ShellPage()
    {
        ViewModel = App.GetService<ShellViewModel>();
        this.InitializeComponent();
    }

    private void NavView_Loaded(object sender, RoutedEventArgs e)
    {
        // Default to TotpListPage
        NavView.SelectedItem = NavView.MenuItems.OfType<NavigationViewItem>().First();
        ContentFrame.Navigate(typeof(TotpListPage));
    }

    private void NavView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.IsSettingsInvoked)
        {
            ContentFrame.Navigate(typeof(SettingsPage));
        }
        else if (args.InvokedItemContainer is NavigationViewItem item && item.Tag is string tag)
        {
            if (tag == "TotpList")
            {
                ContentFrame.Navigate(typeof(TotpListPage));
            }
        }
    }
}
