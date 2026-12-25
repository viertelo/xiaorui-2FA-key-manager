using CommunityToolkit.Mvvm.ComponentModel;
using SecureAuthenticator.Core.Models;
using SecureAuthenticator.Totp;

namespace SecureAuthenticator_WinUI;

public partial class EntryRow : ObservableObject
{
    private static readonly TotpGenerator Generator = new();
    private long? _cachedStep;

    public AuthenticatorEntry Model { get; }
    public string Issuer => string.IsNullOrEmpty(Model.Issuer) ? "未命名服务" : Model.Issuer;
    public string Account => Model.AccountName;
    public string Parameters => $"{Model.Algorithm} · {Model.Digits} 位 · {Model.Period} 秒";
    [ObservableProperty] public partial string Code { get; set; } = "";
    [ObservableProperty] public partial string Countdown { get; set; } = "";
    [ObservableProperty] public partial double Progress { get; set; }

    public EntryRow(AuthenticatorEntry model)
    {
        Model = model;
        Refresh(force: true);
    }

    public void Refresh(bool force = false)
    {
        var now = DateTimeOffset.UtcNow;
        long step = now.ToUnixTimeSeconds() / Model.Period;
        if (force || _cachedStep != step)
        {
            var code = Generator.GenerateCode(Model.Secret, Model.Algorithm, Model.Digits, Model.Period, now);
            Code = code.Insert(code.Length / 2, " ");
            _cachedStep = step;
        }
        int remaining = Generator.GetRemainingSeconds(Model.Period, now);
        Countdown = $"{remaining} 秒";
        Progress = remaining * 100.0 / Model.Period;
    }

    public void Clear()
    {
        Model.Secret = "";
        Code = "";
        Countdown = "";
        Progress = 0;
        _cachedStep = null;
    }
}
