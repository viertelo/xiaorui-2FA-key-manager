using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SecureAuthenticator.Backup;
using SecureAuthenticator.Core.Models;
using SecureAuthenticator.Crypto;
using SecureAuthenticator.Vault;

// Standalone audit probes: never accepts a user database or password.
const string password = "synthetic-audit-password-2026";
string root = Path.Combine(Path.GetTempPath(), "SecureAuthenticator-audit-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var crypto = new CryptoService();
var backup = new BackupService(crypto);
var findings = new List<object>();
void Record(string id, object evidence) { findings.Add(new { id, evidence }); Console.WriteLine(JsonSerializer.Serialize(new { id, evidence })); }
AuthenticatorEntry Entry(int id) => new() { Id = id, Issuer = "Synthetic" + id, AccountName = "audit@example.test", Secret = new string('A', 2048) };
try
{
    // A valid service-level export exceeds the UI stream limit.
    string exported = await backup.ExportAsync(Enumerable.Range(1, 2000).Select(Entry), password);
    bool streamRejected = false;
    try { await ImportFile.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(exported))); }
    catch (FormatException) { streamRejected = true; }
    int directCount = (await backup.ImportAsync(exported, password)).Count;
    Record("A01-backup-size", new { bytes = Encoding.UTF8.GetByteCount(exported), streamRejected, directCount });

    // Current-format payload silently defaults missing OTP parameters.
    var (key, salt) = await crypto.DeriveKeyAsync(password);
    try
    {
        string payload = "[{\"Issuer\":\"Synthetic\",\"AccountName\":\"audit@example.test\",\"Secret\":\"JBSWY3DPEHPK3PXP\"}]";
        string envelope = JsonSerializer.Serialize(new BackupEnvelope { Salt = Convert.ToBase64String(salt), Payload = crypto.Encrypt(payload, key) });
        var e = (await backup.ImportAsync(envelope, password)).Single();
        Record("A03-missing-parameters", new { accepted = true, e.Algorithm, e.Digits, e.Period });
    }
    finally { crypto.SecureClear(key); }

    // Only synthetic legacy rows are inserted; never open a user's actual vault.
    string legacyPath = Path.Combine(root, "legacy.db");
    var (legacyKey, legacySalt) = await crypto.DeriveKeyAsync(password, new byte[16]);
    try
    {
        using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = legacyPath, Pooling = false }.ToString());
        c.Open();
        using var tx = c.BeginTransaction();
        using var cmd = c.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "CREATE TABLE Configs(Key TEXT PRIMARY KEY,Value TEXT); CREATE TABLE Entries(Id INTEGER PRIMARY KEY,Issuer TEXT,AccountName TEXT,EncryptedSecret TEXT,CreatedAt TEXT,UpdatedAt TEXT); INSERT INTO Configs VALUES('VaultCanary',$canary),('MasterSalt',$salt)";
        cmd.Parameters.AddWithValue("$canary", crypto.Encrypt("SECURE_AUTHENTICATOR_CANARY", legacyKey));
        cmd.Parameters.AddWithValue("$salt", Convert.ToBase64String(legacySalt));
        cmd.ExecuteNonQuery(); cmd.Parameters.Clear();
        cmd.CommandText = "INSERT INTO Entries VALUES($id,$issuer,'audit@example.test',$secret,$date,$date)";
        var id = cmd.Parameters.Add("$id", SqliteType.Integer);
        var issuer = cmd.Parameters.Add("$issuer", SqliteType.Text);
        var secret = cmd.Parameters.Add("$secret", SqliteType.Text);
        cmd.Parameters.AddWithValue("$date", "2026-09-15T00:00:00Z");
        for (int i = 1; i <= 6000; i++)
        {
            id.Value = i; issuer.Value = "Synthetic" + i;
            secret.Value = crypto.Encrypt(new string('A', 2048), legacyKey);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }
    finally { crypto.SecureClear(legacyKey); }
    using (var vault = new VaultService(crypto, legacyPath))
    {
        await vault.InitializeAsync();
        bool firstUnlock = await vault.UnlockAsync(password);
        bool readRejected = false, reopenRejected = false;
        try { await vault.GetEntriesAsync(); } catch (FormatException) { readRejected = true; }
        vault.Lock();
        try { await vault.UnlockAsync(password); } catch (FormatException) { reopenRejected = true; }
        using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = legacyPath, Pooling = false }.ToString());
        c.Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT COUNT(*) FROM Entries";
        long oldRows = (long)cmd.ExecuteScalar()!; cmd.CommandText = "SELECT length(Payload) FROM SecureVault";
        long payloadChars = (long)cmd.ExecuteScalar()!;
        Record("A01-legacy-migration", new { firstUnlock, readRejected, reopenRejected, oldRows, payloadChars });
    }

    // A second connection holds a write lock for two seconds.
    string path = Path.Combine(root, "busy.db");
    using (var vault = new VaultService(crypto, path))
    {
        await vault.InitializeAsync(); await vault.SetupVaultAsync(password);
        await vault.AddEntryAsync(Entry(1));
        using var acquired = new ManualResetEventSlim();
        var blocker = Task.Run(async () =>
        {
            using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
            c.Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "BEGIN IMMEDIATE"; cmd.ExecuteNonQuery();
            acquired.Set(); await Task.Delay(2000);
            cmd.CommandText = "ROLLBACK"; cmd.ExecuteNonQuery();
        });
        acquired.Wait();
        var watch = Stopwatch.StartNew();
        Task pending = vault.DeleteEntryAsync(1);
        long beforeAwaitMs = watch.ElapsedMilliseconds; bool alreadyComplete = pending.IsCompleted;
        await pending; await blocker;
        Record("A02-sync-database", new { beforeAwaitMs, alreadyComplete });
    }
    await File.WriteAllTextAsync(Path.Combine(AppContext.BaseDirectory, "results.json"), JsonSerializer.Serialize(findings, new JsonSerializerOptions { WriteIndented = true }));
}
finally
{
    SqliteConnection.ClearAllPools();
    // Exact unique directory created above, restricted to temp root.
    string full = Path.GetFullPath(root), parent = Path.GetFullPath(Path.GetTempPath());
    if (!full.StartsWith(parent, StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(full).StartsWith("SecureAuthenticator-audit-"))
        throw new InvalidOperationException("Unsafe cleanup target");
    Directory.Delete(full, true);
}
