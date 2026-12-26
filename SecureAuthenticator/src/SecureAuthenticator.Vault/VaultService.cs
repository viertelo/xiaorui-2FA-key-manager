using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using SecureAuthenticator.Core;
using SecureAuthenticator.Core.Interfaces;
using SecureAuthenticator.Core.Models;
using SecureAuthenticator.Totp;

namespace SecureAuthenticator.Vault;

public sealed class VaultService : IVaultService, IDisposable
{
    private const int BusyTimeoutSeconds = 5;
    private readonly ICryptoService _crypto;
    private readonly string _path;
    private readonly object _keyLock = new();
    private readonly SemaphoreSlim _dbGate = new(1, 1);
    private byte[]? _key;
    private int _generation;
    private CancellationTokenSource _sessionCts = new();

    public bool IsUnlocked { get { lock (_keyLock) return _key != null; } }

    public VaultService(ICryptoService crypto, string? path = null)
    {
        _crypto = crypto;
        _path = path ?? AppPaths.VaultPath;
    }

    private (int Generation, CancellationToken Token) CaptureSession(bool requireUnlocked)
    {
        lock (_keyLock)
        {
            if (requireUnlocked && _key == null) throw new InvalidOperationException("Vault 已锁定。");
            return (_generation, _sessionCts.Token);
        }
    }

    private byte[] CopyKey(int expectedGeneration)
    {
        lock (_keyLock)
        {
            if (_generation != expectedGeneration) throw new InvalidOperationException("操作已因锁定取消。");
            if (_key == null) throw new InvalidOperationException("Vault 已锁定。");
            return (byte[])_key.Clone();
        }
    }

    private bool TrySetKey(byte[] newKey, int expectedGeneration)
    {
        lock (_keyLock)
        {
            if (_generation != expectedGeneration)
            {
                _crypto.SecureClear(newKey);
                return false;
            }
            if (_key != null) _crypto.SecureClear(_key);
            _key = newKey;
            return true;
        }
    }

    private bool IsGenerationCurrent(int expectedGeneration)
    {
        lock (_keyLock) return _generation == expectedGeneration;
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _path, Pooling = false }.ToString())
        {
            DefaultTimeout = BusyTimeoutSeconds
        };
        c.Open();
        return c;
    }

    private static void Execute(SqliteConnection c, string sql, params object[] values)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        for (int i = 0; i < values.Length; i++) cmd.Parameters.AddWithValue("$p" + i, values[i]);
        cmd.ExecuteNonQuery();
    }

    private async Task<T> RunDbAsync<T>(Func<T> work, CancellationToken cancellationToken = default, bool cancelAsLockError = false)
    {
        return await Task.Run(async () =>
        {
            try
            {
                await _dbGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancelAsLockError)
            {
                throw new InvalidOperationException("操作已因锁定取消。");
            }
            try
            {
                return work();
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode is 5 or 6)
            {
                throw new InvalidOperationException("数据库正忙，请稍后重试。");
            }
            finally
            {
                _dbGate.Release();
            }
        }).ConfigureAwait(false);
    }

    public Task InitializeAsync() => RunDbAsync(() =>
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        using var c = Open();
        Execute(c, "CREATE TABLE IF NOT EXISTS SecureVault (Id INTEGER PRIMARY KEY CHECK(Id=1), Header TEXT NOT NULL, Payload TEXT NOT NULL)");
        return true;
    });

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
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT Header, Payload FROM SecureVault WHERE Id=1";
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        using var document = StrictJson.Parse(r.GetString(0));
        VaultHeader header;
        try
        {
            header = document.RootElement.Deserialize<VaultHeader>() ?? throw new FormatException("Vault 格式无效。");
        }
        catch (JsonException) { throw new FormatException("Vault 格式无效。"); }
        header.Validate();
        return (header, r.GetString(1));
    }

    public Task<bool> HasVaultAsync() => RunDbAsync(() =>
    {
        using var c = Open();
        return Read(c) != null || HasLegacy(c);
    });

    private static void PasswordPolicy(string password)
    {
        if (password.Length < 12 || password.Length > 1024) throw new ArgumentException("新密码需要 12 至 1024 个字符。");
    }

    public async Task SetupVaultAsync(string masterPassword)
    {
        PasswordPolicy(masterPassword);
        var (generation, token) = CaptureSession(requireUnlocked: false);
        var (kek, salt) = await _crypto.DeriveKeyAsync(masterPassword).ConfigureAwait(false);
        byte[] key = RandomNumberGenerator.GetBytes(32);
        try
        {
            await RunDbAsync(() =>
            {
                if (!IsGenerationCurrent(generation)) throw new InvalidOperationException("操作已因锁定取消。");
                using var c = Open();
                using var tx = new WriteTransaction(c);
                if (Read(c) != null || HasLegacy(c)) throw new InvalidOperationException("Vault 已存在。");
                var header = Header(kek, salt, key);
                Execute(c, "INSERT INTO SecureVault VALUES(1,$p0,$p1)", JsonSerializer.Serialize(header), _crypto.Encrypt("[]", key));
                if (!IsGenerationCurrent(generation)) throw new InvalidOperationException("操作已因锁定取消。");
                tx.Commit();
                if (!TrySetKey(key, generation))
                {
                    key = [];
                    throw new InvalidOperationException("操作已因锁定取消。");
                }
                key = [];
                return true;
            }, token, cancelAsLockError: true).ConfigureAwait(false);
        }
        finally
        {
            _crypto.SecureClear(kek);
            _crypto.SecureClear(key);
        }
    }

    private VaultHeader Header(byte[] kek, byte[] salt, byte[] key) => new()
    {
        Salt = Convert.ToBase64String(salt),
        WrappedKey = _crypto.Encrypt(Convert.ToBase64String(key), kek)
    };

    public async Task<bool> UnlockAsync(string masterPassword)
    {
        var (generation, token) = CaptureSession(requireUnlocked: false);
        VaultHeader? header;
        string? legacySalt = null;
        try
        {
            (header, legacySalt) = await RunDbAsync(() =>
            {
                if (!IsGenerationCurrent(generation)) throw new OperationCanceledException();
                using var c = Open();
                var h = Read(c)?.Header;
                if (h == null)
                {
                    if (!HasLegacy(c)) return ((VaultHeader?)null, (string?)null);
                    return ((VaultHeader?)null, LegacyConfig(c, "MasterSalt"));
                }
                return (h, (string?)null);
            }, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { return false; }

        if (header == null && legacySalt == null) return false;
        if (!IsGenerationCurrent(generation)) return false;

        var (kek, _) = await _crypto.DeriveKeyAsync(masterPassword, Convert.FromBase64String(header?.Salt ?? legacySalt!)).ConfigureAwait(false);
        byte[] candidate = [];
        try
        {
            if (!IsGenerationCurrent(generation)) return false;
            return await RunDbAsync(() =>
            {
                if (!IsGenerationCurrent(generation)) return false;
                using var c = Open();
                if (header == null)
                {
                    if (_crypto.Decrypt(LegacyConfig(c, "VaultCanary"), kek) != "SECURE_AUTHENTICATOR_CANARY") return false;
                    candidate = RandomNumberGenerator.GetBytes(32);
                    Migrate(c, kek, candidate, Convert.FromBase64String(legacySalt!), generation);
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
                if (!TrySetKey(candidate, generation))
                {
                    candidate = [];
                    return false;
                }
                candidate = [];
                return true;
            }, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { return false; }
        catch (CryptographicException) { return false; }
        finally
        {
            _crypto.SecureClear(kek);
            _crypto.SecureClear(candidate);
        }
    }

    private static string LegacyConfig(SqliteConnection c, string key)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT Value FROM Configs WHERE Key=$key";
        cmd.Parameters.AddWithValue("$key", key);
        return cmd.ExecuteScalar() as string ?? throw new FormatException("旧 Vault 配置缺失。");
    }

    private void Migrate(SqliteConnection c, byte[] oldKey, byte[] key, byte[] salt, int generation)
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
                    Id = r.GetInt32(0),
                    Issuer = r.GetString(1),
                    AccountName = r.GetString(2),
                    Secret = _crypto.Decrypt(r.GetString(3), oldKey),
                    CreatedAt = DateTime.Parse(r.GetString(4)).ToUniversalTime(),
                    UpdatedAt = DateTime.Parse(r.GetString(5)).ToUniversalTime()
                });
            }
            ValidateEntries(entries);
            string json = SerializeEntries(entries);
            if (json.Length > CapacityLimits.MaximumJsonCharacters) throw new FormatException("旧库迁移数据超过容量上限。");
            string payload = _crypto.Encrypt(json, key);
            if (payload.Length > CapacityLimits.MaximumEncryptedEnvelopeCharacters) throw new FormatException("旧库迁移密文超过容量上限。");

            // Pre-commit self-read verification: verify decrypted roundtrip before writing DB
            var testEntries = Deserialize(_crypto.Decrypt(payload, key));
            foreach (var e in testEntries) e.Secret = "";

            if (!IsGenerationCurrent(generation)) throw new OperationCanceledException();
            Execute(c, "PRAGMA secure_delete=ON");
            using var tx = new WriteTransaction(c);
            Execute(c, "INSERT INTO SecureVault VALUES(1,$p0,$p1)",
                JsonSerializer.Serialize(Header(oldKey, salt, key)), payload);
            Execute(c, "DELETE FROM Entries; DELETE FROM Configs");
            if (!IsGenerationCurrent(generation)) throw new OperationCanceledException();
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
        var (generation, token) = CaptureSession(requireUnlocked: true);
        VaultHeader header = await RunDbAsync(() =>
        {
            byte[] checkKey = CopyKey(generation);
            _crypto.SecureClear(checkKey);
            using var c = Open();
            return Read(c)!.Value.Header;
        }, token, cancelAsLockError: true).ConfigureAwait(false);

        var (oldKek, _) = await _crypto.DeriveKeyAsync(currentPassword, Convert.FromBase64String(header.Salt)).ConfigureAwait(false);
        byte[] candidate = [];
        try
        {
            try { candidate = Convert.FromBase64String(_crypto.Decrypt(header.WrappedKey, oldKek)); }
            catch (CryptographicException) { return false; }
            var (newKek, salt) = await _crypto.DeriveKeyAsync(newPassword).ConfigureAwait(false);
            try
            {
                return await RunDbAsync(() =>
                {
                    byte[] opKey = CopyKey(generation);
                    try
                    {
                        using var c = Open();
                        using var tx = new WriteTransaction(c);
                        if (JsonSerializer.Serialize(Read(c)!.Value.Header) != JsonSerializer.Serialize(header))
                            throw new InvalidOperationException("Vault 已被修改，请重新解锁。");
                        if (!CryptographicOperations.FixedTimeEquals(candidate, opKey))
                            throw new InvalidOperationException("Vault 已被修改，请重新解锁。");
                        byte[] nextKey = RandomNumberGenerator.GetBytes(32);
                        try
                        {
                            var entries = Load(c, opKey);
                            try
                            {
                                string json = SerializeEntries(entries);
                                if (json.Length > CapacityLimits.MaximumJsonCharacters) throw new InvalidOperationException("Vault 数据超过容量上限。");
                                string payload = _crypto.Encrypt(json, nextKey);
                                if (payload.Length > CapacityLimits.MaximumEncryptedEnvelopeCharacters) throw new InvalidOperationException("Vault 数据超过容量上限。");
                                Execute(c, "UPDATE SecureVault SET Header=$p0,Payload=$p1 WHERE Id=1",
                                    JsonSerializer.Serialize(Header(newKek, salt, nextKey)),
                                    payload);
                                if (!IsGenerationCurrent(generation)) throw new InvalidOperationException("操作已因锁定取消。");
                                tx.Commit();
                                if (!TrySetKey(nextKey, generation))
                                {
                                    nextKey = [];
                                    return true;
                                }
                                nextKey = [];
                            }
                            finally { foreach (var entry in entries) entry.Secret = ""; }
                        }
                        finally { _crypto.SecureClear(nextKey); }
                        return true;
                    }
                    finally { _crypto.SecureClear(opKey); }
                }, token, cancelAsLockError: true).ConfigureAwait(false);
            }
            finally { _crypto.SecureClear(newKek); }
        }
        finally
        {
            _crypto.SecureClear(oldKek);
            _crypto.SecureClear(candidate);
        }
    }

    public void Lock()
    {
        CancellationTokenSource oldCts;
        lock (_keyLock)
        {
            _generation++;
            if (_key != null) _crypto.SecureClear(_key);
            _key = null;
            oldCts = _sessionCts;
            _sessionCts = new CancellationTokenSource();
        }
        try { oldCts.Cancel(); }
        catch (ObjectDisposedException) { }
        finally { oldCts.Dispose(); }
    }

    private static string SerializeEntries(List<AuthenticatorEntry> entries)
    {
        var dtos = entries.Select(EntryRecordDto.FromModel).ToList();
        try { return JsonSerializer.Serialize(dtos); }
        finally { foreach (var dto in dtos) dto.ClearSecret(); }
    }

    private static List<AuthenticatorEntry> Deserialize(string json)
    {
        using var document = StrictJson.Parse(json);
        List<EntryRecordDto> dtos;
        try
        {
            dtos = document.RootElement.Deserialize<List<EntryRecordDto>>() ?? throw new FormatException("账号数据无效。");
        }
        catch (JsonException) { throw new FormatException("账号数据缺少必需字段或包含未定义字段。"); }

        var entries = new List<AuthenticatorEntry>(dtos.Count);
        try
        {
            foreach (var dto in dtos)
            {
                if (dto == null) throw new FormatException("账号数据无效。");
                entries.Add(dto.ToModel());
            }
            ValidateEntries(entries);
            return entries;
        }
        catch
        {
            foreach (var entry in entries) entry.Secret = "";
            throw;
        }
        finally
        {
            foreach (var dto in dtos) dto?.ClearSecret();
        }
    }

    private static void ValidateEntries(List<AuthenticatorEntry> entries)
    {
        if (entries.Count > CapacityLimits.MaximumEntries || entries.Any(e => e == null || e.Id <= 0) || entries.Select(e => e.Id).Distinct().Count() != entries.Count)
            throw new FormatException("账号数据无效。");
        foreach (var entry in entries) OtpAuthParser.Validate(entry);
    }

    private List<AuthenticatorEntry> Load(SqliteConnection c, byte[] opKey) =>
        Deserialize(_crypto.Decrypt(Read(c)!.Value.Payload, opKey));

    public Task<IEnumerable<AuthenticatorEntry>> GetEntriesAsync()
    {
        var (generation, token) = CaptureSession(requireUnlocked: true);
        return RunDbAsync<IEnumerable<AuthenticatorEntry>>(() =>
        {
            byte[] opKey = CopyKey(generation);
            try
            {
                using var c = Open();
                var entries = Load(c, opKey);
                if (!IsGenerationCurrent(generation))
                {
                    foreach (var entry in entries) entry.Secret = "";
                    throw new InvalidOperationException("操作已因锁定取消。");
                }
                return entries;
            }
            finally { _crypto.SecureClear(opKey); }
        }, token, cancelAsLockError: true);
    }

    public async Task<AuthenticatorEntry> GetEntryAsync(int id)
    {
        var entries = (await GetEntriesAsync().ConfigureAwait(false)).ToList();
        AuthenticatorEntry? found = null;
        try
        {
            found = entries.Single(e => e.Id == id);
            return found;
        }
        finally
        {
            foreach (var entry in entries)
            {
                if (!ReferenceEquals(entry, found)) entry.Secret = "";
            }
        }
    }

    private Task ModifyAsync(Action<List<AuthenticatorEntry>> change)
    {
        var (generation, token) = CaptureSession(requireUnlocked: true);
        return RunDbAsync(() =>
        {
            byte[] opKey = CopyKey(generation);
            try
            {
                using var c = Open();
                using var tx = new WriteTransaction(c);
                var entries = Load(c, opKey);
                try
                {
                    change(entries);
                    ValidateEntries(entries);
                    string json = SerializeEntries(entries);
                    if (json.Length > CapacityLimits.MaximumJsonCharacters) throw new InvalidOperationException("Vault 数据超过容量上限。");
                    string payload = _crypto.Encrypt(json, opKey);
                    if (payload.Length > CapacityLimits.MaximumEncryptedEnvelopeCharacters) throw new InvalidOperationException("Vault 数据超过容量上限。");
                    Execute(c, "UPDATE SecureVault SET Payload=$p0 WHERE Id=1", payload);
                    if (!IsGenerationCurrent(generation)) throw new InvalidOperationException("操作已因锁定取消。");
                    tx.Commit();
                    return true;
                }
                finally { foreach (var entry in entries) entry.Secret = ""; }
            }
            finally { _crypto.SecureClear(opKey); }
        }, token, cancelAsLockError: true);
    }

    public Task AddEntryAsync(AuthenticatorEntry entry) => ImportEntriesAsync([entry]);

    public async Task ImportEntriesAsync(IEnumerable<AuthenticatorEntry> entries)
    {
        var incoming = entries.Select(e => e.Copy()).ToList();
        try
        {
            foreach (var entry in incoming) OtpAuthParser.Validate(entry);
            await ModifyAsync(all =>
            {
                if (all.Count + incoming.Count > CapacityLimits.MaximumEntries) throw new InvalidOperationException($"单保险库最多保存 {CapacityLimits.MaximumEntries} 个账号。");
                foreach (var entry in incoming)
                {
                    if (all.Any(e => string.Equals(e.Issuer, entry.Issuer, StringComparison.OrdinalIgnoreCase) &&
                                     string.Equals(e.AccountName, entry.AccountName, StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("存在同名服务与账号。导入已取消，现有数据未改变。");
                    entry.Id = all.Count == 0 ? 1 : all.Max(e => e.Id) + 1;
                    all.Add(entry.Copy());
                }
            }).ConfigureAwait(false);
        }
        finally
        {
            foreach (var entry in incoming) entry.Secret = "";
        }
    }

    public async Task UpdateEntryAsync(AuthenticatorEntry entry)
    {
        var item = entry.Copy();
        try
        {
            OtpAuthParser.Validate(item);
            await ModifyAsync(all =>
            {
                int index = all.FindIndex(e => e.Id == item.Id);
                if (index < 0) throw new InvalidOperationException("账号不存在。");
                if (all.Any(e => e.Id != item.Id && string.Equals(e.Issuer, item.Issuer, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(e.AccountName, item.AccountName, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("同名账号已存在。");
                var updated = item.Copy();
                updated.CreatedAt = all[index].CreatedAt;
                updated.UpdatedAt = DateTime.UtcNow;
                all[index] = updated;
            }).ConfigureAwait(false);
        }
        finally { item.Secret = ""; }
    }

    public Task DeleteEntryAsync(int id) => ModifyAsync(all =>
    {
        if (all.RemoveAll(e => e.Id == id) == 0) throw new InvalidOperationException("账号不存在。");
    });

    private sealed class WriteTransaction : IDisposable
    {
        private readonly SqliteConnection _connection;
        private bool _committed;
        public WriteTransaction(SqliteConnection connection) { _connection = connection; Execute(connection, "BEGIN IMMEDIATE"); }
        public void Commit() { Execute(_connection, "COMMIT"); _committed = true; }
        public void Dispose()
        {
            if (!_committed)
            {
                try { Execute(_connection, "ROLLBACK"); }
                catch (SqliteException) { /* Transaction may already be auto-aborted on busy/full/IO error. */ }
            }
        }
    }

    public void Dispose() => Lock();
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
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
            string.IsNullOrEmpty(Salt) || string.IsNullOrEmpty(WrappedKey))
            throw new FormatException("不支持的 Vault 版本或 KDF 参数。");
        byte[] saltBytes;
        try { saltBytes = Convert.FromBase64String(Salt); }
        catch (FormatException) { throw new FormatException("不支持的 Vault 版本或 KDF 参数。"); }
        if (saltBytes.Length is not (16 or 32))
            throw new FormatException("不支持的 Vault 版本或 KDF 参数。");
    }
}
