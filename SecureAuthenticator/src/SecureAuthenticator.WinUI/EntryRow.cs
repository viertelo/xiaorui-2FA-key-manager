using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media;
using SecureAuthenticator.Core.Models;
using SecureAuthenticator.Totp;
using Windows.UI;

namespace SecureAuthenticator_WinUI;

public partial class EntryRow : ObservableObject
{
    private static readonly TotpGenerator Generator = new();
    private static readonly SolidColorBrush[] AvatarPalette =
    [
        new(Color.FromArgb(255, 0, 120, 212)),   // Sapphire
        new(Color.FromArgb(255, 0, 153, 188)),   // Cyan Teal
        new(Color.FromArgb(255, 16, 137, 62)),   // Emerald
        new(Color.FromArgb(255, 107, 105, 214)), // Indigo
        new(Color.FromArgb(255, 177, 70, 194)),  // Orchid
        new(Color.FromArgb(255, 202, 80, 16))    // Warm Amber
    ];
    private static readonly SolidColorBrush UrgentBrush = new(Color.FromArgb(255, 209, 52, 56));
    private static readonly SolidColorBrush NormalBrush = new(Color.FromArgb(255, 0, 120, 212));

    private long? _cachedStep;

    public AuthenticatorEntry Model { get; }
    public string Issuer => string.IsNullOrEmpty(Model.Issuer)
        ? AppText.Pick("未命名服务", "未命名服務", "Unnamed Service", "名称未設定のサービス")
        : Model.Issuer;
    public string Account => Model.AccountName;
    public string Initials
    {
        get
        {
            string source = string.IsNullOrWhiteSpace(Model.Issuer) ? Model.AccountName : Model.Issuer;
            source = source.Trim();
            if (source.Length == 0) return "?";
            return source.Length >= 2 && char.IsAsciiLetterOrDigit(source[0]) && char.IsAsciiLetterOrDigit(source[1])
                ? source[..2].ToUpperInvariant()
                : source[..1].ToUpperInvariant();
        }
    }
    public SolidColorBrush AvatarBrush
    {
        get
        {
            string key = string.IsNullOrWhiteSpace(Model.Issuer) ? Model.AccountName : Model.Issuer;
            uint hash = 2166136261;
            foreach (char c in key.ToUpperInvariant()) { hash ^= c; hash *= 16777619; }
            return AvatarPalette[hash % (uint)AvatarPalette.Length];
        }
    }
    public string Parameters => AppText.Pick(
        $"{Model.Algorithm} · {Model.Digits}位 · {Model.Period}s",
        $"{Model.Algorithm} · {Model.Digits}位 · {Model.Period}s",
        $"{Model.Algorithm} · {Model.Digits}d · {Model.Period}s",
        $"{Model.Algorithm} · {Model.Digits}桁 · {Model.Period}秒");
    public string FavoriteGlyph => Model.Favorite ? "\uE735" : "\uE734";
    public string FavoriteTooltip => Model.Favorite
        ? AppText.Pick("取消置顶", "取消釘選", "Unpin account", "ピン留め解除")
        : AppText.Pick("置顶账号", "釘選帳號", "Pin account", "ピン留め");
    public string CopyTooltip => AppText.Pick(
        "点击复制验证码（30 秒后自动清除）",
        "點擊複製驗證碼（30 秒後自動清除）",
        "Click to copy code (auto-clears in 30s)",
        "クリックしてコードをコピー（30秒後に自動消去）");
    public string MoreTooltip => AppText.Pick("更多操作", "更多操作", "More actions", "その他の操作");
    public string CopyMenuText => AppText.Pick("复制验证码", "複製驗證碼", "Copy code", "コードをコピー");
    public string EditMenuText => AppText.Pick("编辑账号", "編輯帳號", "Edit account", "アカウントを編集");
    public string DeleteMenuText => AppText.Pick("删除账号", "刪除帳號", "Delete account", "アカウントを削除");

    [ObservableProperty] public partial string Code { get; set; } = "";
    [ObservableProperty] public partial string Countdown { get; set; } = "";
    [ObservableProperty] public partial double Progress { get; set; }
    [ObservableProperty] public partial SolidColorBrush CountdownBrush { get; set; } = NormalBrush;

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
        Countdown = $"{remaining}s";
        Progress = remaining * 100.0 / Model.Period;
        CountdownBrush = remaining <= 5 ? UrgentBrush : NormalBrush;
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
