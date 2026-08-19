using Microsoft.UI.Xaml;
using System;

namespace SecureAuthenticator_WinUI;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        this.InitializeComponent();
        this.Closed += MainWindow_Closed;
        NavigateTo(typeof(Views.LockScreenPage));
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        Application.Current.Exit();
    }

    public void NavigateTo(Type pageType)
    {
        rootFrame.Navigate(pageType);
    }

}
