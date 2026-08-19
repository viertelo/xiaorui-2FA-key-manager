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
        this.InitializeComponent();
        ViewModel = App.GetService<ShellViewModel>();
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
            // Settings could be implemented later, for now we will map Help to Settings
            ContentFrame.Navigate(typeof(HelpPage));
        }
        else if (args.InvokedItemContainer is NavigationViewItem item && item.Tag is string tag)
        {
            if (tag == "TotpList")
            {
                ContentFrame.Navigate(typeof(TotpListPage));
            }
        }
    }

    private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ThemeComboBox.SelectedItem is ComboBoxItem item && item.Tag is string tag)
        {
            RootGrid.RequestedTheme = tag switch
            {
                "Light" => ElementTheme.Light,
                "Dark" => ElementTheme.Dark,
                _ => ElementTheme.Default
            };
        }
    }
}
