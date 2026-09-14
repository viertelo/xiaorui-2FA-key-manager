using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using SecureAuthenticator.Core.Interfaces;
using System;
using System.Threading.Tasks;

namespace SecureAuthenticator_WinUI.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly IVaultService _vaultService;

    [ObservableProperty]
    public partial string CurrentPassword { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NewPassword { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ConfirmNewPassword { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ErrorMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SuccessMessage { get; set; } = string.Empty;

    public SettingsViewModel(IVaultService vaultService)
    {
        _vaultService = vaultService;
    }

    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        if (string.IsNullOrEmpty(CurrentPassword))
        {
            ErrorMessage = "请输入当前密码。";
            return;
        }

        if (string.IsNullOrEmpty(NewPassword))
        {
            ErrorMessage = "新密码不能为空。";
            return;
        }

        if (NewPassword != ConfirmNewPassword)
        {
            ErrorMessage = "两次输入的新密码不一致。";
            return;
        }

        if (CurrentPassword == NewPassword)
        {
            ErrorMessage = "新密码不能与当前密码相同。";
            return;
        }

        try
        {
            var result = await _vaultService.ChangeMasterPasswordAsync(CurrentPassword, NewPassword);
            if (result)
            {
                SuccessMessage = "密码修改成功！";
                CurrentPassword = string.Empty;
                NewPassword = string.Empty;
                ConfirmNewPassword = string.Empty;
            }
            else
            {
                ErrorMessage = "当前密码不正确，修改失败。";
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"修改密码时发生错误: {ex.Message}";
        }
    }
}
