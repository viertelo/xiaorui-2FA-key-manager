using System.Globalization;

namespace SecureAuthenticator_WinUI;

internal enum AppLang { ZhCn, ZhTw, EnUs, JaJp }

internal static class AppText
{
    public static AppLang Current { get; private set; } = DetectSystemLanguage();

    public static void ApplyLanguage(string? preference)
    {
        Current = preference switch
        {
            "zh-CN" => AppLang.ZhCn,
            "zh-TW" => AppLang.ZhTw,
            "en-US" => AppLang.EnUs,
            "ja-JP" => AppLang.JaJp,
            _ => DetectSystemLanguage()
        };
    }

    private static AppLang DetectSystemLanguage()
    {
        var culture = CultureInfo.CurrentUICulture;
        string name = culture.Name;
        if (culture.TwoLetterISOLanguageName.Equals("ja", StringComparison.OrdinalIgnoreCase))
            return AppLang.JaJp;
        if (culture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase))
        {
            if (name.Contains("Hant", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith("-TW", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith("-HK", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith("-MO", StringComparison.OrdinalIgnoreCase))
                return AppLang.ZhTw;
            return AppLang.ZhCn;
        }
        return AppLang.EnUs;
    }

    public static string Pick(string zhCn, string zhTw, string enUs, string jaJp) => Current switch
    {
        AppLang.ZhCn => zhCn,
        AppLang.ZhTw => zhTw,
        AppLang.JaJp => jaJp,
        _ => enUs
    };

    public static string AppTitle => Pick("小瑞2FAS保险小工具", "小瑞2FAS保險小工具", "Xiaorui 2FAS Vault", "Xiaorui 2FAS ボールト");
    public static string AppSubtitle => Pick("本地离线 · 免费开源", "本機離線 · 免費開源", "Offline · Free & Open Source", "オフライン・完全無料");
}
