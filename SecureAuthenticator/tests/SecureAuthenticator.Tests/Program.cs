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
    byte[] capturedKey;
    using (var capture = new SqliteConnection("Data Source=" + db))
    {
        capture.Open(); using var cmd = capture.CreateCommand();
        cmd.CommandText = "SELECT Header FROM SecureVault WHERE Id=1";
        var oldHeader = JsonSerializer.Deserialize<VaultHeader>((string)cmd.ExecuteScalar()!)!;
        var (oldKek, _) = await crypto.DeriveKeyAsync(password, Convert.FromBase64String(oldHeader.Salt));
        try { capturedKey = Convert.FromBase64String(crypto.Decrypt(oldHeader.WrappedKey, oldKek)); }
        finally { crypto.SecureClear(oldKek); }
    }
    Check(await vault.ChangeMasterPasswordAsync(password, newPassword), "password change rotates data key");
    using (var capture = new SqliteConnection("Data Source=" + db))
    {
        capture.Open(); using var cmd = capture.CreateCommand();
        cmd.CommandText = "SELECT Payload FROM SecureVault WHERE Id=1";
        string nextPayload = (string)cmd.ExecuteScalar()!;
        await Reject(() => { crypto.Decrypt(nextPayload, capturedKey); return Task.CompletedTask; }, "captured old data key cannot decrypt new payload");
    }
    crypto.SecureClear(capturedKey);
    vault.Lock();
    Check(!await vault.UnlockAsync(password) && await vault.UnlockAsync(newPassword), "only new password unlocks");
    Check((await vault.GetEntriesAsync()).Single().Secret == row.Secret, "password change preserves entries");
    await vault.ImportEntriesAsync(Enumerable.Range(2, 11).Select(Entry));
    Check((await vault.GetEntriesAsync()).Count() == 12, "unlimited free tier allows more than ten accounts");
    await vault.DeleteEntryAsync(row.Id);
    await vault.DeleteEntryAsync((await vault.GetEntriesAsync()).First(e => e.Issuer == "Service12").Id);
    Check((await vault.GetEntriesAsync()).Count() == 10, "delete reduces count accurately");
    await Reject(() => vault.ImportEntriesAsync([Entry(20), Entry(2)]), "duplicate import rejected atomically");
    Check(!(await vault.GetEntriesAsync()).Any(e => e.Issuer == "Service20"), "no partial import");
    await Reject(() => vault.ImportEntriesAsync(Enumerable.Range(100, CapacityLimits.MaximumEntries).Select(Entry)), "over-capacity import (>10000) rejected atomically");
    Check((await vault.GetEntriesAsync()).Count() == 10, "over-capacity failed import unchanged");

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

    var csv = CsvImportService.Parse("issuer,account,secret,algorithm,digits,period\r\nExample,test@example.test,JBSWY3DPEHPK3PXP,SHA-512,8,60");
    Check(csv.Entries.Single() is { Algorithm: "SHA512", Digits: 8, Period: 60 }, "generic CSV parameters preserved");
    var quoted = CsvImportService.Parse("issuer,account,secret\n\"Service, \"\"Quoted\"\"\",\"line1\nline2\",JBSWY3DPEHPK3PXP");
    Check(quoted.Entries[0].Issuer == "Service, \"Quoted\"" && quoted.Entries[0].AccountName == "line1\nline2", "CSV quoted comma, newline and escaped quote");
    Check(CsvImportService.Parse("\uFEFF服务;账号;密钥\n测试;user;JBSWY3DPEHPK3PXP").Entries.Count == 1, "Chinese headers and semicolon");
    Check(CsvImportService.Parse("issuer\taccount\tsecret\nTest\tuser\tJBSWY3DPEHPK3PXP").Entries.Count == 1, "TSV import");
    var bw = CsvImportService.Parse("name,login_username,login_password,login_totp\nExample,user,not-imported,JBSWY3DPEHPK3PXP\nNoOTP,user,not-imported,");
    Check(bw.Entries.Count == 1 && bw.SkippedRows == 1, "Bitwarden columns skip records without TOTP");
    var uriCsv = CsvImportService.Parse("otpauth\notpauth://totp/Test:user?secret=JBSWY3DPEHPK3PXP&issuer=Test&algorithm=SHA256&digits=8&period=60");
    Check(uriCsv.Entries[0] is { Algorithm: "SHA256", Digits: 8, Period: 60 }, "URI column retained");
    foreach (string bad in new[] {
        "issuer,account,secret\nTest,user,INVALID!-PRIVATE",
        "issuer,account,secret\nTest,user,JBSWY3DPEHPK3PXP,extra",
        "issuer,account,secret\nTest,user,\"unterminated",
        "issuer,account,secret,secret_key\nTest,user,JBSWY3DPEHPK3PXP,JBSWY3DPEHPK3PXP",
        "issuer,account,secret,period\nTest,user,JBSWY3DPEHPK3PXP,15",
        "issuer,account,secret\nTest,,JBSWY3DPEHPK3PXP",
        "uri,digits\notpauth://totp/user?secret=JBSWY3DPEHPK3PXP,8",
        "name,login_totp\nTest," })
        await Reject(() => { CsvImportService.Parse(bad); return Task.CompletedTask; }, "malformed or ambiguous CSV rejected");
    try { CsvImportService.Parse("issuer,account,secret\nTest,user,INVALID!-PRIVATE"); }
    catch (FormatException ex) { Check(!ex.Message.Contains("INVALID!-PRIVATE"), "CSV errors redact source values"); }
    byte[] utf16 = [0xff, 0xfe, .. Encoding.Unicode.GetBytes("服务,账号,密钥")];
    Check(await ImportFile.ReadAsync(new MemoryStream(utf16)) == "服务,账号,密钥", "UTF16 BOM import");
    await Reject(() => ImportFile.ReadAsync(new MemoryStream([0xff, 0x00])), "invalid UTF8 rejected");
    await Reject(() => ImportFile.ReadAsync(new MemoryStream(new byte[ImportFile.MaximumBytes + 1])), "bounded import stream");
    await Reject(() => backup.ImportAsync(exported.Replace("\"Version\": 1", "\"Version\": 1, \"version\": 9"), password), "duplicate JSON fields rejected");
    await Reject(() => backup.ImportAsync(exported.Replace("\"Version\": 1,", ""), password), "missing backup version rejected");
    var legacyFixture = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "xiaorui-v1.json"));
    var interop = await backup.ImportAsync(legacyFixture, "测试-interop-password-2026");
    Check(interop.Count == 1 && interop[0] is { Issuer: "Interop Test", AccountName: "synthetic@example.test", Secret: "JBSWY3DPEHPK3PXP", Algorithm: "SHA512", Digits: 8, Period: 60, Favorite: true }, "original TypeScript backup decrypted by C# with Unicode password");
    await Reject(() => backup.ImportAsync(legacyFixture, "wrong-password"), "old backup wrong password rejected");
    await Reject(() => backup.ImportAsync(legacyFixture.Replace("\"memory\": 16384", "\"memory\": 2147483647"), password), "hostile old KDF rejected before allocation");
    await Reject(() => backup.ImportAsync(legacyFixture.Replace("\"version\": 1", "\"version\": 2"), password), "unknown old version rejected");
    var oldCorrupt = System.Text.Json.Nodes.JsonNode.Parse(legacyFixture)!;
    byte[] oldCipher = Convert.FromBase64String(oldCorrupt["encrypted"]!["ciphertext"]!.GetValue<string>());
    oldCipher[0] ^= 1; oldCorrupt["encrypted"]!["ciphertext"] = Convert.ToBase64String(oldCipher);
    await Reject(() => backup.ImportAsync(oldCorrupt.ToJsonString(), "测试-interop-password-2026"), "old backup tamper rejected");
    using var interopVault = new VaultService(crypto, Path.Combine(root, "interop.db"));
    await interopVault.InitializeAsync(); await interopVault.SetupVaultAsync(password); await interopVault.ImportEntriesAsync(interop);
    interopVault.Lock(); Check(await interopVault.UnlockAsync(password) && (await interopVault.GetEntriesAsync()).Single().Period == 60, "old backup migrated into new encrypted vault");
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

    // A01: Large backup roundtrip through ImportFile (> 4 MiB) and CapacityLimits checks
    var largeEntries = Enumerable.Range(1, 2000).Select(i => new AuthenticatorEntry { Id = i, Issuer = "Large" + i, AccountName = "user@test.local", Secret = new string('A', 2048) }).ToList();
    string largeBackup = await backup.ExportAsync(largeEntries, password);
    Check(Encoding.UTF8.GetByteCount(largeBackup) > 4 * 1024 * 1024, "large backup exceeds old 4 MiB limit");
    string readBackup = await ImportFile.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(largeBackup)));
    var importedLarge = await backup.ImportAsync(readBackup, password);
    Check(importedLarge.Count == 2000, "large backup imported through file stream");
    await Reject(() => backup.ExportAsync(Enumerable.Range(1, CapacityLimits.MaximumEntries + 1).Select(Entry), password), "over-capacity backup export rejected");

    // A01: Legacy migration failure atomic rollback preserves tables
    string brokenLegacyPath = Path.Combine(root, "broken_legacy.db");
    var (brokenKey, brokenSalt) = await crypto.DeriveKeyAsync(password, RandomNumberGenerator.GetBytes(16));
    using (var c = new SqliteConnection("Data Source=" + brokenLegacyPath))
    {
        c.Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "CREATE TABLE Configs(Key TEXT PRIMARY KEY,Value TEXT); CREATE TABLE Entries(Id INTEGER PRIMARY KEY,Issuer TEXT,AccountName TEXT,EncryptedSecret TEXT,CreatedAt TEXT,UpdatedAt TEXT); INSERT INTO Configs VALUES('VaultCanary',$canary),('MasterSalt',$salt); INSERT INTO Entries VALUES(1,'Broken','account',$secret,$date,$date);";
        cmd.Parameters.AddWithValue("$canary", crypto.Encrypt("SECURE_AUTHENTICATOR_CANARY", brokenKey));
        cmd.Parameters.AddWithValue("$salt", Convert.ToBase64String(brokenSalt));
        cmd.Parameters.AddWithValue("$secret", crypto.Encrypt("INVALID_SECRET_NOT_BASE32!", brokenKey));
        cmd.Parameters.AddWithValue("$date", DateTime.UtcNow.ToString("O")); cmd.ExecuteNonQuery();
    }
    crypto.SecureClear(brokenKey);
    using (var brokenLegacy = new VaultService(crypto, brokenLegacyPath))
    {
        await brokenLegacy.InitializeAsync();
        await Reject(() => brokenLegacy.UnlockAsync(password), "invalid legacy entry aborts migration");
    }
    using (var c = new SqliteConnection("Data Source=" + brokenLegacyPath))
    {
        c.Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Entries"; Check(Convert.ToInt32(cmd.ExecuteScalar()) == 1, "failed migration preserves legacy entries");
        cmd.CommandText = "SELECT COUNT(*) FROM Configs"; Check(Convert.ToInt32(cmd.ExecuteScalar()) == 2, "failed migration preserves legacy configs");
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='SecureVault'";
        if (Convert.ToInt32(cmd.ExecuteScalar()) != 0)
        {
            cmd.CommandText = "SELECT COUNT(*) FROM SecureVault"; Check(Convert.ToInt32(cmd.ExecuteScalar()) == 0, "failed migration does not commit SecureVault");
        }
    }

    // A01: 6000 synthetic records legacy migration, decryption and reopening
    string largeLegacyPath = Path.Combine(root, "large_legacy.db");
    var (largeLegacyKey, largeLegacySalt) = await crypto.DeriveKeyAsync(password, RandomNumberGenerator.GetBytes(16));
    using (var c = new SqliteConnection("Data Source=" + largeLegacyPath))
    {
        c.Open(); using var tx = c.BeginTransaction(); using var cmd = c.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "CREATE TABLE Configs(Key TEXT PRIMARY KEY,Value TEXT); CREATE TABLE Entries(Id INTEGER PRIMARY KEY,Issuer TEXT,AccountName TEXT,EncryptedSecret TEXT,CreatedAt TEXT,UpdatedAt TEXT); INSERT INTO Configs VALUES('VaultCanary',$canary),('MasterSalt',$salt);";
        cmd.Parameters.AddWithValue("$canary", crypto.Encrypt("SECURE_AUTHENTICATOR_CANARY", largeLegacyKey));
        cmd.Parameters.AddWithValue("$salt", Convert.ToBase64String(largeLegacySalt));
        cmd.ExecuteNonQuery(); cmd.Parameters.Clear();
        cmd.CommandText = "INSERT INTO Entries VALUES($id,$issuer,'audit@example.test',$secret,$date,$date)";
        var idParam = cmd.Parameters.Add("$id", SqliteType.Integer);
        var issuerParam = cmd.Parameters.Add("$issuer", SqliteType.Text);
        var secretParam = cmd.Parameters.Add("$secret", SqliteType.Text);
        cmd.Parameters.AddWithValue("$date", "2026-09-15T00:00:00Z");
        string largeSecretEncrypted = crypto.Encrypt(new string('A', 2048), largeLegacyKey);
        for (int i = 1; i <= 6000; i++)
        {
            idParam.Value = i; issuerParam.Value = "Synthetic" + i; secretParam.Value = largeSecretEncrypted;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }
    crypto.SecureClear(largeLegacyKey);
    using (var largeLegacy = new VaultService(crypto, largeLegacyPath))
    {
        await largeLegacy.InitializeAsync();
        Check(await largeLegacy.UnlockAsync(password), "6000-entry legacy vault migrated");
        Check((await largeLegacy.GetEntriesAsync()).Count() == 6000, "6000-entry migrated vault read back");
        largeLegacy.Lock();
        Check(await largeLegacy.UnlockAsync(password), "6000-entry migrated vault reopens");
        Check((await largeLegacy.GetEntriesAsync()).Count() == 6000, "6000-entry reopened vault read back");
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
    // M0 TASK-005: Concurrency, non-blocking Lock() under external SQLite write lock (ADR-001 / GF-001, GF-005)
    string lockDbPath = Path.Combine(root, "lock_contention.db");
    using (var lockVault = new VaultService(crypto, lockDbPath))
    {
        await lockVault.InitializeAsync();
        await lockVault.SetupVaultAsync(password);
        await lockVault.AddEntryAsync(Entry(99));
        var addedId = (await lockVault.GetEntriesAsync()).Single().Id;
        using (var blocker = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = lockDbPath, Pooling = false }.ToString()))
        {
            blocker.Open();
            using var beginCmd = blocker.CreateCommand();
            beginCmd.CommandText = "BEGIN EXCLUSIVE";
            beginCmd.ExecuteNonQuery();

            var swCall = System.Diagnostics.Stopwatch.StartNew();
            Task queuedDelete = lockVault.DeleteEntryAsync(addedId);
            swCall.Stop();
            Check(swCall.ElapsedMilliseconds < 250 && !queuedDelete.IsCompleted, "Vault write offloaded off caller thread during SQLite lock");

            await Task.Delay(50);
            var swLock = System.Diagnostics.Stopwatch.StartNew();
            lockVault.Lock();
            swLock.Stop();
            Check(swLock.ElapsedMilliseconds < 100 && !lockVault.IsUnlocked, "Lock() is non-blocking (<100ms) under SQLite contention");

            using var rbCmd = blocker.CreateCommand();
            rbCmd.CommandText = "ROLLBACK";
            rbCmd.ExecuteNonQuery();
            await Reject(() => queuedDelete, "queued write aborts after Lock()");
        }
        Check(await lockVault.UnlockAsync(password), "vault unlocks cleanly after cancelled write");
        Check((await lockVault.GetEntriesAsync()).Count() == 1, "cancelled write did not delete entry");
        var fetched = await lockVault.GetEntryAsync(addedId);
        Check(fetched.Id == addedId && fetched.Secret == Entry(99).Secret, "GetEntryAsync returns target entry");
        await Reject(() => lockVault.GetEntryAsync(99999), "GetEntryAsync rejects missing id");
    }

    // M0 TASK-005: Strict DTO rejection (missing, null, unmapped) & StrictJson maxLength (ADR-002 / GF-004, GF-008)
    var backupSvc = new BackupService(crypto);
    {
        var (bkKey, bkSalt) = await crypto.DeriveKeyAsync(password);
        try
        {
            string WrapBackup(string innerJson) => JsonSerializer.Serialize(new BackupEnvelope
            {
                Salt = Convert.ToBase64String(bkSalt),
                Payload = crypto.Encrypt(innerJson, bkKey)
            });
            await Reject(() => backupSvc.ImportAsync(WrapBackup("[{\"Issuer\":\"S\",\"AccountName\":\"a@b\",\"Secret\":\"JBSWY3DPEHPK3PXP\"}]"), password),
                "strict BackupEntryDto rejects missing Algorithm/Digits/Period");
            await Reject(() => backupSvc.ImportAsync(WrapBackup("[{\"Issuer\":\"S\",\"AccountName\":\"a@b\",\"Secret\":\"JBSWY3DPEHPK3PXP\",\"Algorithm\":null,\"Digits\":6,\"Period\":30,\"Favorite\":false,\"CreatedAt\":\"2026-01-01T00:00:00Z\",\"UpdatedAt\":\"2026-01-01T00:00:00Z\"}]"), password),
                "strict BackupEntryDto rejects null Algorithm");
            await Reject(() => backupSvc.ImportAsync(WrapBackup("[{\"Issuer\":\"S\",\"AccountName\":\"a@b\",\"Secret\":\"JBSWY3DPEHPK3PXP\",\"Algorithm\":\"SHA1\",\"Digits\":6,\"Period\":30,\"Favorite\":false,\"CreatedAt\":\"2026-01-01T00:00:00Z\",\"UpdatedAt\":\"2026-01-01T00:00:00Z\",\"Unknown\":1}]"), password),
                "strict BackupEntryDto rejects unmapped property");
            await Reject(() => backupSvc.ImportAsync("{\"Format\":\"SecureAuthenticator.Backup\",\"Version\":1,\"Kdf\":\"Argon2id\",\"MemoryKiB\":65536,\"Iterations\":3,\"Parallelism\":4,\"Salt\":null,\"Payload\":\"abc\"}", password),
                "strict BackupEnvelope rejects null Salt");
            await Reject(() => backupSvc.ImportAsync("{\"format\":123}", password),
                "BackupService rejects non-string format property");
        }
        finally { crypto.SecureClear(bkKey); }
        await Reject(() => { StrictJson.Parse("{\"a\":1}", maxLength: 3); return Task.CompletedTask; }, "StrictJson enforces custom maxLength");
        using (var okDoc = StrictJson.Parse("{\"a\":1}", maxLength: 100))
            Check(okDoc.RootElement.GetProperty("a").GetInt32() == 1, "StrictJson accepts payload within custom maxLength");
    }

    // CQ-006: Vault v2 EntryRecordDto & VaultHeader strict negative tests
    {
        string badVaultPath = Path.Combine(root, "strict_v2.db");
        using (var sv = new VaultService(crypto, badVaultPath))
        {
            await sv.InitializeAsync();
            await sv.SetupVaultAsync(password);
        }
        byte[] vaultDataKey;
        string origHeaderJson;
        using (var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = badVaultPath, Pooling = false }.ToString()))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "SELECT Header FROM SecureVault WHERE Id=1";
            origHeaderJson = (string)cmd.ExecuteScalar()!;
            var hdr = JsonSerializer.Deserialize<VaultHeader>(origHeaderJson)!;
            var (k, _) = await crypto.DeriveKeyAsync(password, Convert.FromBase64String(hdr.Salt));
            try { vaultDataKey = Convert.FromBase64String(crypto.Decrypt(hdr.WrappedKey, k)); }
            finally { crypto.SecureClear(k); }
        }
        try
        {
            foreach (string badPayloadJson in new[] {
                "[{\"Id\":1,\"Issuer\":\"S\",\"AccountName\":\"a@b\",\"Secret\":\"JBSWY3DPEHPK3PXP\"}]",
                "[{\"Id\":1,\"Issuer\":\"S\",\"AccountName\":\"a@b\",\"Secret\":\"JBSWY3DPEHPK3PXP\",\"Algorithm\":null,\"Digits\":6,\"Period\":30,\"Favorite\":false,\"CreatedAt\":\"2026-01-01T00:00:00Z\",\"UpdatedAt\":\"2026-01-01T00:00:00Z\"}]",
                "[{\"Id\":1,\"Issuer\":\"S\",\"AccountName\":\"a@b\",\"Secret\":\"JBSWY3DPEHPK3PXP\",\"Algorithm\":\"SHA1\",\"Digits\":6,\"Period\":30,\"Favorite\":false,\"CreatedAt\":\"2026-01-01T00:00:00Z\",\"UpdatedAt\":\"2026-01-01T00:00:00Z\",\"Extra\":1}]" })
            {
                using (var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = badVaultPath, Pooling = false }.ToString()))
                {
                    c.Open();
                    using var cmd = c.CreateCommand();
                    cmd.CommandText = "UPDATE SecureVault SET Header=$h, Payload=$p WHERE Id=1";
                    cmd.Parameters.AddWithValue("$h", origHeaderJson);
                    cmd.Parameters.AddWithValue("$p", crypto.Encrypt(badPayloadJson, vaultDataKey));
                    cmd.ExecuteNonQuery();
                }
                using var sv = new VaultService(crypto, badVaultPath);
                await Reject(() => sv.UnlockAsync(password), "strict Vault v2 EntryRecordDto rejects missing/null/unmapped field");
            }
            using (var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = badVaultPath, Pooling = false }.ToString()))
            {
                c.Open();
                using var cmd = c.CreateCommand();
                cmd.CommandText = "UPDATE SecureVault SET Header=$h WHERE Id=1";
                cmd.Parameters.AddWithValue("$h", "{\"Version\":2,\"Kdf\":\"Argon2id\",\"MemoryKiB\":65536,\"Iterations\":3,\"Parallelism\":4,\"Salt\":null,\"WrappedKey\":\"abc\"}");
                cmd.ExecuteNonQuery();
            }
            using (var sv = new VaultService(crypto, badVaultPath))
                await Reject(() => sv.UnlockAsync(password), "strict VaultHeader rejects null Salt");
        }
        finally { crypto.SecureClear(vaultDataKey); }
    }

    // M0 TASK-005: Monotonic ClipboardGuard (ADR-003 / GF-006)
    {
        long tick = 1000;
        uint seq = 10;
        int clearCalls = 0;
        int failRemaining = 0;
        int sleeps = 0;
        var guard = new ClipboardGuard(
            () => tick,
            () => seq,
            () => { clearCalls++; if (failRemaining > 0) { failRemaining--; throw new IOException("clipboard busy"); } },
            _ => sleeps++);
        guard.RecordCopy(30_000);
        tick = 30_999; guard.ClearIfExpired();
        Check(clearCalls == 0 && guard.IsOwned, "ClipboardGuard stays armed before 30s");
        tick = 31_000; guard.ClearIfExpired();
        Check(clearCalls == 1 && !guard.IsOwned, "ClipboardGuard clears at 30s monotonic tick");

        guard.RecordCopy(30_000);
        seq = 11;
        tick += 30_000; guard.ClearIfExpired();
        Check(clearCalls == 1 && !guard.IsOwned, "ClipboardGuard does not clobber newer clipboard content");

        failRemaining = 1;
        guard.RecordCopy(30_000);
        guard.ClearOnLock();
        Check(guard.IsOwned && clearCalls == 2, "ClearOnLock retains ownership on transient contention");
        tick += 1000; guard.ClearIfExpired();
        Check(!guard.IsOwned && clearCalls == 3, "Tick retries on very next second after lock contention");

        failRemaining = 2;
        guard.RecordCopy(30_000);
        Check(guard.ClearOnClose(3, 50) && !guard.IsOwned && sleeps == 2, "ClearOnClose retries synchronously up to 3 times");

        var midChangeGuard = new ClipboardGuard(
            () => tick,
            () => seq,
            () => { seq++; throw new IOException("busy"); },
            _ => sleeps++);
        midChangeGuard.RecordCopy(30_000);
        Check(midChangeGuard.ClearOnClose(3, 50) && !midChangeGuard.IsOwned, "ClearOnClose aborts retry when sequence changes mid-retry");
    }

    // M0 TASK-005: AppPreferences atomic save & fault injection (ADR-003 / GF-003, GF-007)
    {
        string prefDir = Path.Combine(root, "prefs");
        string prefFile = Path.Combine(prefDir, "settings.json");
        var prefs = new AppPreferences { Theme = 2, AutoLockMinutes = 15 };
        prefs.Save(prefFile);
        var loaded = AppPreferences.Load(prefFile);
        Check(loaded.Theme == 2 && loaded.AutoLockMinutes == 15, "AppPreferences atomic save/load roundtrip");

        string badTarget = Path.Combine(prefDir, "blocked_dir");
        Directory.CreateDirectory(badTarget);
        bool saveFailed = false;
        try { prefs.Save(badTarget); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { saveFailed = true; }
        Check(saveFailed, "AppPreferences.Save throws when target is directory");
        Check(Directory.GetFiles(prefDir, "*.tmp").Length == 0, "AppPreferences.Save leaves zero .tmp files after failure");
    }

    // M0 TASK-005: CsvImportService cooperative cancellation (GF-012)
    {
        using var cancelledCts = new CancellationTokenSource();
        cancelledCts.Cancel();
        bool cancelled = false;
        try { CsvImportService.Parse("issuer,account,secret\nSvc,user@test,JBSWY3DPEHPK3PXP\n", cancelledCts.Token); }
        catch (OperationCanceledException) { cancelled = true; }
        Check(cancelled, "CsvImportService.Parse honors CancellationToken");
    }

    // NEXT-BUG-004: Edge-case coverage (TotpGenerator, CryptoService, ImportFile BOM, AppPreferences fallback)
    {
        await Reject(() => { totp.GetRemainingSeconds(30, DateTimeOffset.FromUnixTimeSeconds(-1)); return Task.CompletedTask; }, "GetRemainingSeconds rejects negative timestamp");
        await Reject(() => { totp.GetRemainingSeconds(45); return Task.CompletedTask; }, "GetRemainingSeconds rejects invalid period");
        await Reject(() => crypto.DeriveKeyAsync(new string('x', 1025)), "DeriveKeyAsync rejects password > 1024 chars");
        await Reject(() => crypto.DeriveKeyAsync(password, new byte[8]), "DeriveKeyAsync rejects invalid salt length");
        await Reject(() => { crypto.Decrypt(Convert.ToBase64String(new byte[10]), new byte[32]); return Task.CompletedTask; }, "Decrypt rejects envelope < 28 bytes");

        using (var utf8Bom = new MemoryStream([0xEF, 0xBB, 0xBF, (byte)'a', (byte)'b']))
            Check(await ImportFile.ReadAsync(utf8Bom) == "ab", "ImportFile strips UTF-8 BOM");
        using (var utf16Be = new MemoryStream([0xFE, 0xFF, 0x00, (byte)'A', 0x00, (byte)'B']))
            Check(await ImportFile.ReadAsync(utf16Be) == "AB", "ImportFile decodes UTF-16 BE BOM");

        string badPref = Path.Combine(root, "corrupt_settings.json");
        await File.WriteAllTextAsync(badPref, "{invalid-json");
        var fallback1 = AppPreferences.Load(badPref);
        Check(fallback1.Theme == 0 && fallback1.AutoLockMinutes == 5, "AppPreferences.Load falls back on corrupt JSON");
        await File.WriteAllTextAsync(badPref, "{\"Theme\":99,\"AutoLockMinutes\":7}");
        var fallback2 = AppPreferences.Load(badPref);
        Check(fallback2.Theme == 0 && fallback2.AutoLockMinutes == 5, "AppPreferences.Load falls back on out-of-range values");
        await File.WriteAllTextAsync(badPref, "{\"Theme\":1,\"AutoLockMinutes\":15,\"Language\":\"invalid-lang\"}");
        var fallback3 = AppPreferences.Load(badPref);
        Check(fallback3.Language == "" && fallback3.Theme == 1, "AppPreferences.Load sanitizes invalid language to system default");
        foreach (string langCode in new[] { "zh-CN", "zh-TW", "en-US", "ja-JP" })
        {
            var lp = new AppPreferences { Theme = 1, AutoLockMinutes = 30, Language = langCode };
            lp.Save(badPref);
            var loadedLang = AppPreferences.Load(badPref);
            Check(loadedLang.Language == langCode && lp.Clone().Language == langCode, $"AppPreferences preserves language {langCode}");
        }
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
