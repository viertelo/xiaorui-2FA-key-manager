using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Buffers.Binary;
using Microsoft.Data.Sqlite;
using SecureAuthenticator.Core;
using SecureAuthenticator.Core.Models;
using SecureAuthenticator.Crypto;
using SecureAuthenticator.Totp;
using SecureAuthenticator.Vault;
using SecureAuthenticator.Backup;

int passed = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception("FAIL: " + name); passed++; Console.WriteLine("PASS: " + name); }
async Task Reject(Func<Task> action, string name)
{
    try { await action(); } catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException or CryptographicException or IOException or InvalidDataException or JsonException)
    { Check(true, name); return; }
    throw new Exception("FAIL (accepted): " + name);
}
var crypto = new CryptoService();
var totp = new TotpGenerator();
const string password = "test-password-12345";
const string newPassword = "changed-password-12345";
AuthenticatorEntry Entry(int i = 1) => new() { Issuer = "Service" + i, AccountName = "user@example.test", Secret = "JBSWY3DPEHPK3PXP" };
var root = Path.Combine(Path.GetTempPath(), "SecureAuthenticator-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    string appDirectory = Path.Combine(root, "portable-app");
    string userDirectory = Path.Combine(root, "profile");
    Directory.CreateDirectory(appDirectory);
    Check(AppPaths.ResolveDataDirectory(appDirectory, userDirectory) == Path.Combine(userDirectory, "SecureAuthenticator"), "standard data directory");
    await File.WriteAllTextAsync(Path.Combine(appDirectory, "portable.mode"), "portable");
    Check(AppPaths.ResolveDataDirectory(appDirectory, userDirectory) == Path.Combine(appDirectory, "Data"), "portable data stays beside application");
    string movedDirectory = Path.Combine(root, "moved-app");
    Directory.CreateDirectory(movedDirectory);
    await File.WriteAllTextAsync(Path.Combine(movedDirectory, "portable.mode"), "portable");
    Check(AppPaths.ResolveDataDirectory(movedDirectory, userDirectory) == Path.Combine(movedDirectory, "Data"), "portable relocation recalculates data directory");
    long[] times = [59, 1111111109, 1111111111, 1234567890, 2000000000, 20000000000];
    string[][] expected = [
        ["94287082","07081804","14050471","89005924","69279037","65353130"],
        ["46119246","68084774","67062674","91819424","90698825","77737706"],
        ["90693936","25091201","99943326","93441116","38618901","47863826"]];
    string[] algorithms = ["SHA1", "SHA256", "SHA512"];
    int[] lengths = [20, 32, 64];
    for (int a = 0; a < 3; a++)
    {
        string seed = new string(Enumerable.Range(0, lengths[a]).Select(i => "1234567890"[i % 10]).ToArray());
        string secret = Base32Encoding.FromBytes(Encoding.ASCII.GetBytes(seed));
        for (int i = 0; i < times.Length; i++)
            Check(totp.GenerateCode(secret, algorithms[a], 8, 30, DateTimeOffset.FromUnixTimeSeconds(times[i])) == expected[a][i], $"RFC6238 {algorithms[a]} {times[i]}");
    }
    Check(totp.GetRemainingSeconds(60, DateTimeOffset.FromUnixTimeSeconds(59)) == 1, "60-second countdown");
    Check(totp.GetRemainingSeconds(30, DateTimeOffset.FromUnixTimeSeconds(60)) == 30, "period boundary");
    Check(totp.GenerateCode(Entry().Secret, timestamp: DateTimeOffset.FromUnixTimeSeconds(59)).Length == 6, "six digits");
    var parsed = OtpAuthParser.Parse("otpauth://totp/Test:me%40example.test?secret=JBSWY3DPEHPK3PXP&issuer=Test&algorithm=SHA512&digits=8&period=60");
    Check(parsed.Algorithm == "SHA512" && parsed.Digits == 8 && parsed.Period == 60 && parsed.AccountName == "me@example.test", "URI parameters retained");
    foreach (string bad in new[] {
        "otpauth://hotp/x?secret=JBSWY3DPEHPK3PXP", "otpauth://totp/x?secret=INVALID!",
        "otpauth://totp/x?secret=JBSWY3DPEHPK3PXP&digits=7",
        "otpauth://totp/x?secret=JBSWY3DPEHPK3PXP&period=0",
        "otpauth://totp/A:x?secret=JBSWY3DPEHPK3PXP&issuer=B",
        "otpauth://totp/x?secret=JBSWY3DPEHPK3PXP&secret=JBSWY3DPEHPK3PXP" })
        await Reject(() => { OtpAuthParser.Parse(bad); return Task.CompletedTask; }, "reject malformed URI");
    foreach (string bad in new[] { "A", "ABC", "ABCDEF", "MZ", "MY=", "MY========" })
        await Reject(() => { Base32Encoding.ToBytes(bad); return Task.CompletedTask; }, "reject noncanonical Base32");
    var (key, salt) = await crypto.DeriveKeyAsync(password);
    var (same, _) = await crypto.DeriveKeyAsync(password, salt);
    Check(key.SequenceEqual(same), "Argon2 deterministic with same salt");
    string encrypted = crypto.Encrypt("private-value", key);
    Check(crypto.Decrypt(encrypted, key) == "private-value", "AES-GCM roundtrip");
    Check(encrypted != crypto.Encrypt("private-value", key), "fresh nonce");
    foreach (int offset in new[] { 0, 12, 28 })
    {
        byte[] corrupt = Convert.FromBase64String(encrypted); corrupt[offset] ^= 1;
        await Reject(() => { crypto.Decrypt(Convert.ToBase64String(corrupt), key); return Task.CompletedTask; }, "reject modified nonce/tag/ciphertext");
    }
    crypto.SecureClear(key); crypto.SecureClear(same);
    Check(key.All(b => b == 0), "clear key memory");

    var db = Path.Combine(root, "vault.db");
    using var vault = new VaultService(crypto, db);
    await vault.InitializeAsync();
    Check(!await vault.HasVaultAsync(), "new vault absent");
    await Reject(() => vault.AddEntryAsync(Entry()), "locked add rejected");
    await Reject(() => vault.SetupVaultAsync("short"), "weak new password rejected");
    await vault.SetupVaultAsync(password);
    await vault.AddEntryAsync(Entry());
    Check((await vault.GetEntriesAsync()).Count() == 1, "add persisted");
    string disk = Encoding.UTF8.GetString(await File.ReadAllBytesAsync(db));
    Check(!disk.Contains(Entry().Secret) && !disk.Contains("Service1") && !disk.Contains("user@example.test"), "no plaintext secret or account on disk");
    await Reject(() => vault.AddEntryAsync(Entry()), "duplicate rejected");
    var row = (await vault.GetEntriesAsync()).Single();
    row.Algorithm = "SHA512"; row.Period = 60; row.Digits = 8; row.Favorite = true;
    await vault.UpdateEntryAsync(row);
    Check((await vault.GetEntryAsync(row.Id)).Period == 60, "edit parameters persisted");
    vault.Lock();
    await Reject(() => vault.GetEntriesAsync(), "locked read rejected");
    await Reject(() => vault.DeleteEntryAsync(row.Id), "locked delete rejected");
    Check(!await vault.UnlockAsync("wrong-password"), "wrong master password rejected");
    Check(await vault.UnlockAsync(password), "unlock succeeds");
    Check(!await vault.ChangeMasterPasswordAsync("wrong-password", newPassword), "password change authenticates old password");
    Check(await vault.ChangeMasterPasswordAsync(password, newPassword), "password rewrap succeeds");
    vault.Lock();
    Check(!await vault.UnlockAsync(password) && await vault.UnlockAsync(newPassword), "only new password unlocks");
    Check((await vault.GetEntriesAsync()).Single().Secret == row.Secret, "password change preserves entries");
    await vault.ImportEntriesAsync(Enumerable.Range(2, 9).Select(Entry));
    Check((await vault.GetEntriesAsync()).Count() == 10, "Free allows ten");
    await Reject(() => vault.AddEntryAsync(Entry(11)), "Free rejects eleven");
    await vault.DeleteEntryAsync(row.Id);
    await Reject(() => vault.ImportEntriesAsync([Entry(11), Entry(12)]), "over-limit import rejected atomically");
    Check((await vault.GetEntriesAsync()).Count() == 9, "failed import unchanged");
    await Reject(() => vault.ImportEntriesAsync([Entry(11), Entry(2)]), "duplicate import rejected atomically");
    Check(!(await vault.GetEntriesAsync()).Any(e => e.Issuer == "Service11"), "no partial import");
    await vault.AddEntryAsync(Entry(11));

    var backup = new BackupService(crypto);
    var exported = await backup.ExportAsync(await vault.GetEntriesAsync(), password);
    Check(!exported.Contains("Service2") && !exported.Contains(Entry().Secret), "backup encrypted");
    var restored = await backup.ImportAsync(exported, password);
    Check(restored.Count == 10, "backup roundtrip");
    await Reject(() => backup.ImportAsync(exported, "incorrect"), "wrong backup password rejected");
    await Reject(() => backup.ImportAsync(exported.Replace("\"Version\": 1", "\"Version\": 9"), password), "unknown backup version rejected");
    var envelope = JsonSerializer.Deserialize<BackupEnvelope>(exported)!;
    var payload = Convert.FromBase64String(envelope.Payload); payload[^1] ^= 1;
    envelope.Payload = Convert.ToBase64String(payload);
    await Reject(() => backup.ImportAsync(JsonSerializer.Serialize(envelope), password), "corrupt backup rejected");
    using var target = new VaultService(crypto, Path.Combine(root, "restore.db"));
    await target.InitializeAsync(); await target.SetupVaultAsync(newPassword); await target.ImportEntriesAsync(restored);
    Check((await target.GetEntriesAsync()).Count() == 10, "backup restored into separate vault");

    // Legacy migration fixture matches the original Configs/Entries schema.
    string legacyPath = Path.Combine(root, "legacy.db");
    var (legacyKey, legacySalt) = await crypto.DeriveKeyAsync(password, RandomNumberGenerator.GetBytes(16));
    using (var c = new SqliteConnection("Data Source=" + legacyPath))
    {
        c.Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "CREATE TABLE Configs(Key TEXT PRIMARY KEY,Value TEXT); CREATE TABLE Entries(Id INTEGER PRIMARY KEY,Issuer TEXT,AccountName TEXT,EncryptedSecret TEXT,CreatedAt TEXT,UpdatedAt TEXT); INSERT INTO Configs VALUES('VaultCanary',$canary),('MasterSalt',$salt); INSERT INTO Entries VALUES(1,'Legacy','account',$secret,$date,$date);";
        cmd.Parameters.AddWithValue("$canary", crypto.Encrypt("SECURE_AUTHENTICATOR_CANARY", legacyKey));
        cmd.Parameters.AddWithValue("$salt", Convert.ToBase64String(legacySalt));
        cmd.Parameters.AddWithValue("$secret", crypto.Encrypt(Entry().Secret, legacyKey));
        cmd.Parameters.AddWithValue("$date", DateTime.UtcNow.ToString("O")); cmd.ExecuteNonQuery();
    }
    crypto.SecureClear(legacyKey);
    using var legacy = new VaultService(crypto, legacyPath);
    await legacy.InitializeAsync();
    Check(!await legacy.UnlockAsync("incorrect"), "legacy wrong password leaves data untouched");
    Check(await legacy.UnlockAsync(password), "legacy vault migrated");
    Check((await legacy.GetEntriesAsync()).Single().Secret == Entry().Secret, "migration preserves secret");
    legacy.Lock(); Check(await legacy.UnlockAsync(password), "migrated vault reopens");
    using (var c = new SqliteConnection("Data Source=" + legacyPath))
    {
        c.Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT COUNT(*) FROM Entries";
        Check(Convert.ToInt32(cmd.ExecuteScalar()) == 0, "legacy plaintext metadata removed");
    }
    // Lock during an asynchronous KDF must never reopen a vault.
    vault.Lock(); Task<bool> pending = vault.UnlockAsync(newPassword); vault.Lock();
    Check(!await pending && !vault.IsUnlocked, "lock cancels pending unlock");

    using var memory = new MemoryStream();
    await BrowserProtocol.WriteAsync(memory, new BrowserRequest("1", "ping")); memory.Position = 0;
    var frame = await BrowserProtocol.ReadAsync(memory);
    Check(JsonSerializer.Deserialize<BrowserRequest>(frame!, BrowserProtocol.JsonOptions)!.Method == "ping", "native framing roundtrip");
    using var fragmented = new FragmentStream(memory.ToArray());
    Check(await BrowserProtocol.ReadAsync(fragmented) != null, "fragmented native input handled");
    using var truncated = new MemoryStream([1, 0]);
    await Reject(() => BrowserProtocol.ReadAsync(truncated), "truncated header rejected");
    byte[] huge = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(huge, int.MaxValue);
    await Reject(() => BrowserProtocol.ReadAsync(new MemoryStream(huge)), "oversized native frame rejected");
    const string qrUri = "otpauth://totp/Smoke:test?secret=JBSWY3DPEHPK3PXP&issuer=Smoke";
    var writer = new ZXing.BarcodeWriterPixelData { Format = ZXing.BarcodeFormat.QR_CODE, Options = new ZXing.Common.EncodingOptions { Width = 300, Height = 300, Margin = 4 } };
    var qr = writer.Write(qrUri);
    var decoded = new ZXing.BarcodeReaderGeneric().Decode(qr.Pixels, qr.Width, qr.Height, ZXing.RGBLuminanceSource.BitmapFormat.BGRA32);
    Check(decoded?.Text == qrUri, "QR image roundtrip through production decoder");
    if (args.Length == 2 && args[0] == "--qr-fixture")
    {
        await File.WriteAllTextAsync(args[1], JsonSerializer.Serialize(new { uri = qrUri, width = qr.Width, height = qr.Height, pixels = Convert.ToBase64String(qr.Pixels) }));
    }
    Console.WriteLine($"SUCCESS: {passed} checks passed.");
}
finally
{
    SqliteConnection.ClearAllPools();
    // Only the exact random test directory created above is removed.
    if (Directory.Exists(root)) Directory.Delete(root, true);
}
sealed class FragmentStream(byte[] data) : MemoryStream(data)
{
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        base.ReadAsync(buffer[..Math.Min(1, buffer.Length)], cancellationToken);
}
