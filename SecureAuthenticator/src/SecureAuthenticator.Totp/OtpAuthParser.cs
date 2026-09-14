using SecureAuthenticator.Core.Models;
using System.Security.Cryptography;
namespace SecureAuthenticator.Totp;
public static class OtpAuthParser
{
    public static AuthenticatorEntry Parse(string input)
    {
        if (input.Length > 8192 || !Uri.TryCreate(input.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != "otpauth" || uri.Host != "totp" || uri.UserInfo.Length != 0 ||
            uri.Fragment.Length != 0 || !uri.IsDefaultPort)
            throw new FormatException("请输入有效的 otpauth://totp/ 地址。");
        var query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length != 2 || !query.TryAdd(Uri.UnescapeDataString(parts[0]), Uri.UnescapeDataString(parts[1])))
                throw new FormatException("URI 参数重复或格式无效。");
        }
        var label = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')).Split(':', 2);
        string issuer = query.GetValueOrDefault("issuer", label.Length == 2 ? label[0].Trim() : "");
        if (label.Length == 2 && !string.Equals(label[0].Trim(), issuer, StringComparison.Ordinal))
            throw new FormatException("URI 中的服务名称不一致。");
        var entry = new AuthenticatorEntry
        {
            Issuer = issuer, AccountName = label[^1].Trim(),
            Secret = query.GetValueOrDefault("secret", ""),
            Algorithm = query.GetValueOrDefault("algorithm", "SHA1").ToUpperInvariant(),
            Digits = ReadInt(query, "digits", 6), Period = ReadInt(query, "period", 30)
        };
        Validate(entry);
        return entry;
    }
    private static int ReadInt(Dictionary<string,string> q, string name, int fallback) =>
        !q.TryGetValue(name, out var s) ? fallback : int.TryParse(s, out int n) ? n : throw new FormatException("验证码参数无效。");
    public static void Validate(AuthenticatorEntry entry)
    {
        if (entry == null || entry.Issuer == null || entry.Secret == null || string.IsNullOrWhiteSpace(entry.AccountName) || entry.AccountName.Length > 256 || entry.Issuer.Length > 256 ||
            entry.Secret.Length > 2048 || entry.Algorithm is not ("SHA1" or "SHA256" or "SHA512") ||
            entry.Digits is not (6 or 8) || entry.Period is not (30 or 60))
            throw new FormatException("请检查账号、算法、位数和周期。");
        var bytes = Base32Encoding.ToBytes(entry.Secret);
        try
        {
            if (bytes.Length < 10) throw new FormatException("密钥至少需要 80 位（16 个 Base32 字符）。");
            entry.Secret = Base32Encoding.FromBytes(bytes);
            entry.Issuer = entry.Issuer.Trim(); entry.AccountName = entry.AccountName.Trim();
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
}
