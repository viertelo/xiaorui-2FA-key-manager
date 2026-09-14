using System.Text.Json;
using SecureAuthenticator.Core.Interfaces;
using SecureAuthenticator.Core.Models;
using SecureAuthenticator.Totp;
namespace SecureAuthenticator.Backup;

public sealed class BackupService(ICryptoService crypto)
{
    public async Task<string> ExportAsync(IEnumerable<AuthenticatorEntry> entries, string password)
    {
        if (password.Length < 12) throw new ArgumentException("备份密码至少需要 12 个字符。");
        var (key, salt) = await crypto.DeriveKeyAsync(password);
        try
        {
            return JsonSerializer.Serialize(new BackupEnvelope
            {
                Salt = Convert.ToBase64String(salt),
                Payload = crypto.Encrypt(JsonSerializer.Serialize(entries), key)
            }, new JsonSerializerOptions { WriteIndented = true });
        }
        finally { crypto.SecureClear(key); }
    }
    public async Task<IReadOnlyList<AuthenticatorEntry>> ImportAsync(string content, string password)
    {
        if (content.Length > 16 * 1024 * 1024) throw new FormatException("备份文件超过 16 MiB。");
        var data = JsonSerializer.Deserialize<BackupEnvelope>(content) ?? throw new FormatException("备份无效。");
        if (data.Format != "SecureAuthenticator.Backup" || data.Version != 1 || data.Kdf != "Argon2id" ||
            data.MemoryKiB != 65536 || data.Iterations != 3 || data.Parallelism != 4 ||
            Convert.FromBase64String(data.Salt).Length != 32) throw new FormatException("不支持的备份格式或 KDF 参数。");
        var (key, _) = await crypto.DeriveKeyAsync(password, Convert.FromBase64String(data.Salt));
        try
        {
            var entries = JsonSerializer.Deserialize<List<AuthenticatorEntry>>(crypto.Decrypt(data.Payload, key)) ?? throw new FormatException("备份内容无效。");
            if (entries.Count > 10000) throw new FormatException("备份账号过多。");
            foreach (var entry in entries)
            {
                if (entry == null) throw new FormatException("备份包含无效账号。");
                OtpAuthParser.Validate(entry);
            }
            return entries;
        }
        finally { crypto.SecureClear(key); }
    }
}
public sealed class BackupEnvelope
{
    public string Format { get; set; } = "SecureAuthenticator.Backup";
    public int Version { get; set; } = 1;
    public string Kdf { get; set; } = "Argon2id";
    public int MemoryKiB { get; set; } = 65536;
    public int Iterations { get; set; } = 3;
    public int Parallelism { get; set; } = 4;
    public string Salt { get; set; } = "";
    public string Payload { get; set; } = "";
}
