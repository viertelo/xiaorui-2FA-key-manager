using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using SecureAuthenticator.Core;
using Microsoft.Data.Sqlite;
using SecureAuthenticator.Core.Interfaces;
using SecureAuthenticator.Core.Models;
using SecureAuthenticator.Totp;

namespace SecureAuthenticator.Vault;

public sealed class VaultService : IVaultService, IDisposable
{
    private readonly ICryptoService _crypto;
    private readonly string _path;
    private readonly object _sync = new();
    private byte[]? _key;
    private int _generation;
    public bool IsUnlocked { get { lock (_sync) return _key != null; } }
    public VaultService(ICryptoService crypto, string? path = null)
    {
        _crypto = crypto;
        _path = path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SecureAuthenticator", "vault.db");
    }
    private SqliteConnection Open()
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _path, Pooling = false }.ToString());
        c.Open();
        return c;
    }
    private static void Execute(SqliteConnection c, string sql, params object[] values)
    {
        using var cmd = c.CreateCommand(); cmd.CommandText = sql;
        for (int i = 0; i < values.Length; i++) cmd.Parameters.AddWithValue("$p" + i, values[i]);
        cmd.ExecuteNonQuery();
    }
    public Task InitializeAsync()
    {
        lock (_sync)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
            using var c = Open();
            Execute(c, "CREATE TABLE IF NOT EXISTS SecureVault (Id INTEGER PRIMARY KEY CHECK(Id=1), Header TEXT NOT NULL, Payload TEXT NOT NULL)");
        }
        return Task.CompletedTask;
    }
    private static bool HasLegacy(SqliteConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Configs'";
        if (Convert.ToInt32(cmd.ExecuteScalar()) == 0) return false;
        cmd.CommandText = "SELECT COUNT(*) FROM Configs WHERE Key='VaultCanary'";
        return Convert.ToInt32(cmd.ExecuteScalar()) != 0;
    }
    private static (VaultHeader Header, string Payload)? Read(SqliteConnection c)
    {
        using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT Header, Payload FROM SecureVault WHERE Id=1";
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        using var document = StrictJson.Parse(r.GetString(0));
        var header = document.RootElement.Deserialize<VaultHeader>() ?? throw new FormatException("Vault 格式无效。");
        header.Validate();
        return (header, r.GetString(1));
    }
    public Task<bool> HasVaultAsync()
    {
        lock (_sync) { using var c = Open(); return Task.FromResult(Read(c) != null || HasLegacy(c)); }
    }
    private static void PasswordPolicy(string password)
    {
        if (password.Length < 12 || password.Length > 1024) throw new ArgumentException("新密码需要 12 至 1024 个字符。");
    }
    public async Task SetupVaultAsync(string masterPassword)
    {
        PasswordPolicy(masterPassword);
        int generation; lock (_sync) generation = _generation;
        var (kek, salt) = await _crypto.DeriveKeyAsync(masterPassword);
        byte[] key = RandomNumberGenerator.GetBytes(32);
        try
        {
            lock (_sync)
            {
                if (generation != _generation) throw new InvalidOperationException("操作已因锁定取消。");
                using var c = Open();
                using var tx = new WriteTransaction(c);
                if (Read(c) != null || HasLegacy(c)) throw new InvalidOperationException("Vault 已存在。");
                var header = Header(kek, salt, key);
                Execute(c, "INSERT INTO SecureVault VALUES(1,$p0,$p1)", JsonSerializer.Serialize(header), _crypto.Encrypt("[]", key));
                tx.Commit();
                SetKey(key); key = [];
            }
        }
        finally { _crypto.SecureClear(kek); _crypto.SecureClear(key); }
    }
    private VaultHeader Header(byte[] kek, byte[] salt, byte[] key) => new()
    { Salt = Convert.ToBase64String(salt), WrappedKey = _crypto.Encrypt(Convert.ToBase64String(key), kek) };

    public async Task<bool> UnlockAsync(string masterPassword)
    {
        int generation; VaultHeader? header; string? legacySalt = null;
        lock (_sync)
        {
            generation = _generation;
            using var c = Open(); header = Read(c)?.Header;
            if (header == null)
            {
                if (!HasLegacy(c)) return false;
                legacySalt = LegacyConfig(c, "MasterSalt");
            }
        }
        var (kek, _) = await _crypto.DeriveKeyAsync(masterPassword, Convert.FromBase64String(header?.Salt ?? legacySalt!));
        byte[] candidate = [];
        try
        {
            lock (_sync)
            {
                if (generation != _generation) return false;
                using var c = Open();
                if (header == null)
                {
                    if (_crypto.Decrypt(LegacyConfig(c, "VaultCanary"), kek) != "SECURE_AUTHENTICATOR_CANARY") return false;
                    candidate = RandomNumberGenerator.GetBytes(32);
                    Migrate(c, kek, candidate, Convert.FromBase64String(legacySalt!));
                    var current = Read(c) ?? throw new FormatException("Vault 不存在。");
                    var checkedEntries = Deserialize(_crypto.Decrypt(current.Payload, candidate));
                    foreach (var entry in checkedEntries) entry.Secret = "";
                }
                else
                {
                    var current = Read(c) ?? throw new FormatException("Vault 不存在。");
                    if (JsonSerializer.Serialize(current.Header) != JsonSerializer.Serialize(header)) return false;
                    candidate = Convert.FromBase64String(_crypto.Decrypt(header.WrappedKey, kek));
                    if (candidate.Length != 32) throw new FormatException("Vault 密钥无效。");
                    var checkedEntries = Deserialize(_crypto.Decrypt(current.Payload, candidate));
                    foreach (var entry in checkedEntries) entry.Secret = "";
                }
                SetKey(candidate); candidate = [];
                return true;
            }
        }
        catch (CryptographicException) { return false; }
        finally { _crypto.SecureClear(kek); _crypto.SecureClear(candidate); }
    }
    private static string LegacyConfig(SqliteConnection c, string key)
    {
        using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT Value FROM Configs WHERE Key=$key";
        cmd.Parameters.AddWithValue("$key", key);
        return cmd.ExecuteScalar() as string ?? throw new FormatException("旧 Vault 配置缺失。");
    }
    private void Migrate(SqliteConnection c, byte[] oldKey, byte[] key, byte[] salt)
    {
        var entries = new List<AuthenticatorEntry>();
        try
        {
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = "SELECT Id,Issuer,AccountName,EncryptedSecret,CreatedAt,UpdatedAt FROM Entries";
                using var r = cmd.ExecuteReader();
                while (r.Read()) entries.Add(new()
                {
                    Id = r.GetInt32(0), Issuer = r.GetString(1), AccountName = r.GetString(2),
                    Secret = _crypto.Decrypt(r.GetString(3), oldKey),
                    CreatedAt = DateTime.Parse(r.GetString(4)).ToUniversalTime(), UpdatedAt = DateTime.Parse(r.GetString(5)).ToUniversalTime()
                });
            }
            ValidateEntries(entries);
            string json = JsonSerializer.Serialize(entries);
            if (json.Length > CapacityLimits.MaximumJsonCharacters) throw new FormatException("旧库迁移数据超过容量上限。");
            string payload = _crypto.Encrypt(json, key);
            if (payload.Length > CapacityLimits.MaximumEncryptedEnvelopeCharacters) throw new FormatException("旧库迁移密文超过容量上限。");

            // Pre-commit self-read verification: verify decrypted roundtrip before writing DB
            var testEntries = Deserialize(_crypto.Decrypt(payload, key));
            foreach (var e in testEntries) e.Secret = "";

            Execute(c, "PRAGMA secure_delete=ON");
            using var tx = new WriteTransaction(c);
            Execute(c, "INSERT INTO SecureVault VALUES(1,$p0,$p1)",
                JsonSerializer.Serialize(Header(oldKey, salt, key)), payload);
            Execute(c, "DELETE FROM Entries; DELETE FROM Configs");
            tx.Commit();
        }
        finally
        {
            foreach (var entry in entries) entry.Secret = "";
        }
    }
    public async Task<bool> ChangeMasterPasswordAsync(string currentPassword, string newPassword)
    {
        PasswordPolicy(newPassword);
        VaultHeader header; int generation;
        lock (_sync) { RequireKey(); generation = _generation; using var c = Open(); header = Read(c)!.Value.Header; }
        var (oldKek, _) = await _crypto.DeriveKeyAsync(currentPassword, Convert.FromBase64String(header.Salt));
        byte[] candidate = [];
        try
        {
            try { candidate = Convert.FromBase64String(_crypto.Decrypt(header.WrappedKey, oldKek)); }
            catch (CryptographicException) { return false; }
            var (newKek, salt) = await _crypto.DeriveKeyAsync(newPassword);
            try
            {
                lock (_sync)
                {
                    if (generation != _generation) throw new InvalidOperationException("Vault 已锁定。");
                    RequireKey();
                    using var c = Open();
                    using var tx = new WriteTransaction(c);
                    if (JsonSerializer.Serialize(Read(c)!.Value.Header) != JsonSerializer.Serialize(header))
                        throw new InvalidOperationException("Vault 已被修改，请重新解锁。");
                    if (!CryptographicOperations.FixedTimeEquals(candidate, RequireKey()))
                        throw new InvalidOperationException("Vault 已被修改，请重新解锁。");
                    byte[] nextKey = RandomNumberGenerator.GetBytes(32);
                    try
                    {
                        var entries = Load(c);
                        try
                        {
                            string json = JsonSerializer.Serialize(entries);
                            if (json.Length > CapacityLimits.MaximumJsonCharacters) throw new InvalidOperationException("Vault 数据超过容量上限。");
                            string payload = _crypto.Encrypt(json, nextKey);
                            if (payload.Length > CapacityLimits.MaximumEncryptedEnvelopeCharacters) throw new InvalidOperationException("Vault 数据超过容量上限。");
                            Execute(c, "UPDATE SecureVault SET Header=$p0,Payload=$p1 WHERE Id=1",
                                JsonSerializer.Serialize(Header(newKek, salt, nextKey)),
                                payload);
                            tx.Commit();
                            SetKey(nextKey); nextKey = [];
                        }
                        finally { foreach (var entry in entries) entry.Secret = ""; }
                    }
                    finally { _crypto.SecureClear(nextKey); }
                    return true;
                }
            }
            finally { _crypto.SecureClear(newKek); }
        }
        finally { _crypto.SecureClear(oldKek); _crypto.SecureClear(candidate); }
    }
    private void SetKey(byte[] key) { if (_key != null) _crypto.SecureClear(_key); _key = key; }
    public void Lock() { lock (_sync) { _generation++; if (_key != null) _crypto.SecureClear(_key); _key = null; } }
    private byte[] RequireKey() => _key ?? throw new InvalidOperationException("Vault 已锁定。");
    private static List<AuthenticatorEntry> Deserialize(string json)
    {
        using var document = StrictJson.Parse(json);
        var entries = document.RootElement.Deserialize<List<AuthenticatorEntry>>() ?? throw new FormatException("账号数据无效。");
        try { ValidateEntries(entries); return entries; }
        catch { foreach (var entry in entries) if (entry != null) entry.Secret = ""; throw; }
    }
    private static void ValidateEntries(List<AuthenticatorEntry> entries)
    {
        if (entries.Count > CapacityLimits.MaximumEntries || entries.Any(e => e == null || e.Id <= 0) || entries.Select(e => e.Id).Distinct().Count() != entries.Count)
            throw new FormatException("账号数据无效。");
        foreach (var entry in entries) OtpAuthParser.Validate(entry);
    }
    private List<AuthenticatorEntry> Load(SqliteConnection c) => Deserialize(_crypto.Decrypt(Read(c)!.Value.Payload, RequireKey()));
    public Task<IEnumerable<AuthenticatorEntry>> GetEntriesAsync()
    {
        lock (_sync) { RequireKey(); using var c = Open(); return Task.FromResult<IEnumerable<AuthenticatorEntry>>(Load(c)); }
    }
    public async Task<AuthenticatorEntry> GetEntryAsync(int id) => (await GetEntriesAsync()).Single(e => e.Id == id);
    private Task Modify(Action<List<AuthenticatorEntry>> change)
    {
        lock (_sync)
        {
            RequireKey();
            using var c = Open(); using var tx = new WriteTransaction(c);
            var entries = Load(c);
            try
            {
                change(entries); ValidateEntries(entries);
                string json = JsonSerializer.Serialize(entries);
                if (json.Length > CapacityLimits.MaximumJsonCharacters) throw new InvalidOperationException("Vault 数据超过容量上限。");
                string payload = _crypto.Encrypt(json, RequireKey());
                if (payload.Length > CapacityLimits.MaximumEncryptedEnvelopeCharacters) throw new InvalidOperationException("Vault 数据超过容量上限。");
                Execute(c, "UPDATE SecureVault SET Payload=$p0 WHERE Id=1", payload);
                tx.Commit();
            }
            finally { foreach (var entry in entries) entry.Secret = ""; }
        }
        return Task.CompletedTask;
    }
    public Task AddEntryAsync(AuthenticatorEntry entry) => ImportEntriesAsync([entry]);
    public Task ImportEntriesAsync(IEnumerable<AuthenticatorEntry> entries)
    {
        var incoming = entries.Select(e => e.Copy()).ToList();
        foreach (var entry in incoming) OtpAuthParser.Validate(entry);
        return Modify(all =>
        {
            if (all.Count + incoming.Count > 10) throw new InvalidOperationException("Free 版最多保存 10 个账号。请先整理账号后再导入。");
            foreach (var entry in incoming)
            {
                if (all.Any(e => string.Equals(e.Issuer, entry.Issuer, StringComparison.OrdinalIgnoreCase) &&
                                 string.Equals(e.AccountName, entry.AccountName, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("存在同名服务与账号。导入已取消，现有数据未改变。");
                entry.Id = all.Count == 0 ? 1 : all.Max(e => e.Id) + 1;
                all.Add(entry);
            }
        });
    }
    public Task UpdateEntryAsync(AuthenticatorEntry entry) => Modify(all =>
    {
        var item = entry.Copy(); OtpAuthParser.Validate(item);
        int index = all.FindIndex(e => e.Id == item.Id);
        if (index < 0) throw new InvalidOperationException("账号不存在。");
        if (all.Any(e => e.Id != item.Id && string.Equals(e.Issuer, item.Issuer, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(e.AccountName, item.AccountName, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("同名账号已存在。");
        item.CreatedAt = all[index].CreatedAt; item.UpdatedAt = DateTime.UtcNow; all[index] = item;
    });
    public Task DeleteEntryAsync(int id) => Modify(all => { if (all.RemoveAll(e => e.Id == id) == 0) throw new InvalidOperationException("账号不存在。"); });
    private sealed class WriteTransaction : IDisposable
    {
        private readonly SqliteConnection _connection;
        private bool _committed;
        public WriteTransaction(SqliteConnection connection) { _connection = connection; Execute(connection, "BEGIN IMMEDIATE"); }
        public void Commit() { Execute(_connection, "COMMIT"); _committed = true; }
        public void Dispose() { if (!_committed) Execute(_connection, "ROLLBACK"); }
    }
    public void Dispose() => Lock();
}
public sealed class VaultHeader
{
    [JsonRequired] public int Version { get; set; } = 2;
    [JsonRequired] public string Kdf { get; set; } = "Argon2id";
    [JsonRequired] public int MemoryKiB { get; set; } = 65536;
    [JsonRequired] public int Iterations { get; set; } = 3;
    [JsonRequired] public int Parallelism { get; set; } = 4;
    [JsonRequired] public string Salt { get; set; } = "";
    [JsonRequired] public string WrappedKey { get; set; } = "";
    public void Validate()
    {
        if (Version != 2 || Kdf != "Argon2id" || MemoryKiB != 65536 || Iterations != 3 || Parallelism != 4 ||
            Convert.FromBase64String(Salt).Length is not (16 or 32))
            throw new FormatException("不支持的 Vault 版本或 KDF 参数。");
    }
}
