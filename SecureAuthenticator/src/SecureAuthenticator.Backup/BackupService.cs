using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SecureAuthenticator.Core;
using SecureAuthenticator.Core.Interfaces;
using SecureAuthenticator.Core.Models;
using SecureAuthenticator.Totp;
namespace SecureAuthenticator.Backup;

public sealed class BackupService(ICryptoService crypto)
{
    public async Task<string> ExportAsync(IEnumerable<AuthenticatorEntry> entries, string password)
    {
        if (password.Length < 12 || password.Length > 1024) throw new ArgumentException("备份密码需要 12 至 1024 个字符。");
        var list = entries.ToList();
        if (list.Count > CapacityLimits.MaximumEntries) throw new FormatException("导出账号过多。");
        string json = JsonSerializer.Serialize(list);
        if (json.Length > CapacityLimits.MaximumJsonCharacters) throw new FormatException("导出数据超过容量上限。");
        var (key, salt) = await crypto.DeriveKeyAsync(password);
        try
        {
            string payload = crypto.Encrypt(json, key);
            string exported = JsonSerializer.Serialize(new BackupEnvelope
            {
                Salt = Convert.ToBase64String(salt),
                Payload = payload
            }, new JsonSerializerOptions { WriteIndented = true });
            if (Encoding.UTF8.GetByteCount(exported) > CapacityLimits.MaximumFileBytes)
                throw new FormatException("导出备份超过文件大小上限。");
            return exported;
        }
        finally { crypto.SecureClear(key); }
    }
    public async Task<IReadOnlyList<AuthenticatorEntry>> ImportAsync(string content, string password)
    {
        if (content.Length > CapacityLimits.MaximumFileBytes) throw new FormatException("备份文件超过容量上限。");
        using var document = StrictJson.Parse(content);
        if (document.RootElement.ValueKind == JsonValueKind.Object &&
            document.RootElement.TryGetProperty("format", out var format) && format.GetString() == "SECURE_AUTHENTICATOR_BACKUP")
            return await XiaoruiBackup.ImportAsync(document.RootElement, password);
        var data = document.RootElement.Deserialize<BackupEnvelope>() ?? throw new FormatException("备份无效。");
        if (data.Format != "SecureAuthenticator.Backup" || data.Version != 1 || data.Kdf != "Argon2id" ||
            data.MemoryKiB != 65536 || data.Iterations != 3 || data.Parallelism != 4 ||
            Convert.FromBase64String(data.Salt).Length != 32) throw new FormatException("不支持的备份格式或 KDF 参数。");
        var (key, _) = await crypto.DeriveKeyAsync(password, Convert.FromBase64String(data.Salt));
        try
        {
            using var payload = StrictJson.Parse(crypto.Decrypt(data.Payload, key));
            var entries = payload.RootElement.Deserialize<List<AuthenticatorEntry>>() ?? throw new FormatException("备份内容无效。");
            try
            {
                if (entries.Count > CapacityLimits.MaximumEntries) throw new FormatException("备份账号过多。");
                foreach (var entry in entries)
                {
                    if (entry == null) throw new FormatException("备份包含无效账号。");
                    OtpAuthParser.Validate(entry);
                }
                return entries;
                }
            catch { foreach (var entry in entries) if (entry != null) entry.Secret = ""; throw; }
        }
        finally { crypto.SecureClear(key); }
    }
}
public sealed class BackupEnvelope
{
    [JsonRequired] public string Format { get; set; } = "SecureAuthenticator.Backup";
    [JsonRequired] public int Version { get; set; } = 1;
    [JsonRequired] public string Kdf { get; set; } = "Argon2id";
    [JsonRequired] public int MemoryKiB { get; set; } = 65536;
    [JsonRequired] public int Iterations { get; set; } = 3;
    [JsonRequired] public int Parallelism { get; set; } = 4;
    [JsonRequired] public string Salt { get; set; } = "";
    [JsonRequired] public string Payload { get; set; } = "";
}
