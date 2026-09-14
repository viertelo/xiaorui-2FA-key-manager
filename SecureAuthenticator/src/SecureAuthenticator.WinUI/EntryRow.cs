using CommunityToolkit.Mvvm.ComponentModel;
using SecureAuthenticator.Core.Models;
using SecureAuthenticator.Totp;
namespace SecureAuthenticator_WinUI;
public partial class EntryRow : ObservableObject
{
    public AuthenticatorEntry Model { get; }
    public string Issuer => string.IsNullOrEmpty(Model.Issuer) ? "未命名服务" : Model.Issuer;
    public string Account => Model.AccountName;
    public string Parameters => $"{Model.Algorithm} · {Model.Digits} 位 · {Model.Period} 秒";
    [ObservableProperty] public partial string Code { get; set; } = "";
    [ObservableProperty] public partial string Countdown { get; set; } = "";
    [ObservableProperty] public partial double Progress { get; set; }
    public EntryRow(AuthenticatorEntry model) { Model = model; Refresh(); }
    public void Refresh()
    {
        var generator = new TotpGenerator();
        var now = DateTimeOffset.UtcNow;
        var code = generator.GenerateCode(Model.Secret, Model.Algorithm, Model.Digits, Model.Period, now);
        Code = code.Insert(code.Length / 2, " ");
        int remaining = generator.GetRemainingSeconds(Model.Period, now);
        Countdown = $"{remaining} 秒"; Progress = remaining * 100.0 / Model.Period;
    }
    public void Clear() { Model.Secret = ""; Code = ""; Countdown = ""; }
}
