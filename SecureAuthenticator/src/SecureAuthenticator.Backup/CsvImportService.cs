using Microsoft.VisualBasic.FileIO;
using SecureAuthenticator.Core;
using SecureAuthenticator.Core.Models;
using SecureAuthenticator.Totp;

namespace SecureAuthenticator.Backup;

public sealed record CsvImportResult(IReadOnlyList<AuthenticatorEntry> Entries, int SkippedRows);

/// <summary>CSV is parsed as data; values are never evaluated or included in error messages.</summary>
public static class CsvImportService
{
    private const int MaximumRows = CapacityLimits.MaximumEntries;
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["issuer"]="issuer", ["service"]="issuer", ["provider"]="issuer", ["name"]="issuer", ["服务"]="issuer", ["服务名称"]="issuer",
        ["account"]="account", ["accountname"]="account", ["username"]="account", ["email"]="account", ["loginusername"]="account", ["账号"]="account", ["账户"]="account",
        ["secret"]="secret", ["secretkey"]="secret", ["sharedsecret"]="secret", ["密钥"]="secret",
        ["uri"]="uri", ["otpauth"]="uri", ["otpauthuri"]="uri", ["totp"]="uri", ["logintotp"]="uri",
        ["algorithm"]="algorithm", ["算法"]="algorithm", ["digits"]="digits", ["位数"]="digits",
        ["period"]="period", ["周期"]="period", ["favorite"]="favorite"
    };

    public static CsvImportResult Parse(string content, CancellationToken cancellationToken = default)
    {
        if (content.Length > ImportFile.MaximumBytes) throw new FormatException("导入文件超过容量上限。");
        content = content.TrimStart('\uFEFF');
        if (string.IsNullOrWhiteSpace(content)) throw new FormatException("CSV 文件为空。");
        string delimiter = DetectDelimiter(content);
        using var parser = CreateParser(content, delimiter);
        string[] headers = ReadFields(parser, 1) ?? throw new FormatException("CSV 缺少表头。");
        if (headers.Length > 128) throw new FormatException("CSV 列数过多。");
        var columns = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < headers.Length; i++)
        {
            if (Aliases.TryGetValue(Normalize(headers[i]), out var key) && !columns.TryAdd(key, i))
                throw new FormatException("CSV 存在含义重复的列，请只保留一组账号、密钥和参数列。");
        }
        if (!columns.ContainsKey("secret") && !columns.ContainsKey("uri"))
            throw new FormatException("CSV 需要 secret（密钥）或 otpauth/uri/totp/login_totp 列。支持 issuer、account、algorithm、digits、period。");
        bool bitwarden = headers.Any(h => Normalize(h) == "logintotp");
        var entries = new List<AuthenticatorEntry>();
        int skipped = 0, row = 1;
        try
        {
            while (!parser.EndOfData)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (++row > MaximumRows + 1) throw new FormatException($"CSV 超过 {MaximumRows} 行。");
                var fields = ReadFields(parser, row);
                if (fields == null) break;
                if (fields.All(string.IsNullOrWhiteSpace)) continue;
                if (fields.Length != headers.Length) throw new FormatException($"CSV 第 {row} 条记录的列数与表头不一致。");
                string Get(string name, string fallback = "") => columns.TryGetValue(name, out int i) ? fields[i].Trim() : fallback;
                string uri = Get("uri"), secret = Get("secret");
                if (bitwarden && uri.Length == 0 && secret.Length == 0) { skipped++; continue; }
                AuthenticatorEntry entry;
                try
                {
                    if (uri.StartsWith("otpauth://", StringComparison.OrdinalIgnoreCase))
                    {
                        if (secret.Length > 0) throw new FormatException();
                        entry = OtpAuthParser.Parse(uri);
                        // Explicit parameter columns must agree with the URI.
                        if (Get("algorithm").Length > 0 && Algorithm(Get("algorithm")) != entry.Algorithm ||
                            Get("digits").Length > 0 && Integer(Get("digits"), 6) != entry.Digits ||
                            Get("period").Length > 0 && Integer(Get("period"), 30) != entry.Period)
                            throw new FormatException();
                    }
                    else
                    {
                        if (secret.Length > 0 && uri.Length > 0) throw new FormatException();
                        entry = new()
                        {
                            Issuer = Get("issuer"), AccountName = Get("account"),
                            Secret = secret.Length > 0 ? secret : uri,
                            Algorithm = Algorithm(Get("algorithm", "SHA1")),
                            Digits = Integer(Get("digits"), 6), Period = Integer(Get("period"), 30)
                        };
                    }
                    entry.Favorite = Get("favorite").Equals("true", StringComparison.OrdinalIgnoreCase) || Get("favorite") == "1";
                    OtpAuthParser.Validate(entry);
                }
                catch (Exception ex) when (ex is ArgumentException or FormatException)
                { throw new FormatException($"CSV 第 {row} 条记录无效：请检查账号、Base32 密钥、URI 与验证码参数。"); }
                entries.Add(entry);
            }
            if (entries.Count == 0) throw new FormatException("CSV 中没有可导入的 TOTP 账号；没有 TOTP 的密码记录会跳过。");
            return new(entries, skipped);
        }
        catch { foreach (var e in entries) e.Secret = ""; throw; }
    }
    private static int Integer(string value, int fallback) => value.Length == 0 ? fallback :
        int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n) ? n : throw new FormatException();
    private static string Algorithm(string value) => value.Length == 0 ? "SHA1" : value.Replace("-", "").ToUpperInvariant();
    private static string Normalize(string value) => value.Trim().Replace("_", "").Replace(" ", "").Replace("-", "").ToLowerInvariant();
    private static TextFieldParser CreateParser(string text, string delimiter)
    {
        var parser = new TextFieldParser(new StringReader(text)) { HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = false };
        parser.SetDelimiters(delimiter); return parser;
    }
    private static string[]? ReadFields(TextFieldParser parser, int row)
    {
        try { return parser.ReadFields(); }
        catch (MalformedLineException) { throw new FormatException($"CSV 第 {row} 条记录的引号或分隔符无效。"); }
    }
    private static string DetectDelimiter(string text)
    {
        string? best = null; int score = 0;
        foreach (string candidate in new[] { ",", ";", "\t" })
        {
            using var parser = CreateParser(text, candidate);
            string[]? headers;
            try { headers = parser.ReadFields(); } catch (MalformedLineException) { continue; }
            int found = headers?.Count(h => Aliases.ContainsKey(Normalize(h))) ?? 0;
            if (found > score) { best = candidate; score = found; }
        }
        return best ?? throw new FormatException("无法识别 CSV 表头；请使用 UTF-8 编码和逗号、分号或制表符分隔。");
    }
}
