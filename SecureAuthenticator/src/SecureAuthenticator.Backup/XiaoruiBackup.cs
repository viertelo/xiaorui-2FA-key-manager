using System.Security.Cryptography;
using System.Text.Json;
using SecureAuthenticator.Core;
using SecureAuthenticator.Core.Models;
using SecureAuthenticator.Crypto;
using SecureAuthenticator.Totp;

namespace SecureAuthenticator.Backup;

/// <summary>Read-only compatibility with xiaorui-2FA-key-managerv2 BackupService v1.</summary>
internal static class XiaoruiBackup
{
    internal static async Task<IReadOnlyList<AuthenticatorEntry>> ImportAsync(JsonElement root, string password)
    {
        byte[] key = [];
        var entries = new List<AuthenticatorEntry>();
        try
        {
            if (root.GetProperty("version").GetInt32() != 1) throw new FormatException();
            var kdf = root.GetProperty("kdf");
            int memory = kdf.GetProperty("memory").GetInt32(), iterations = kdf.GetProperty("iterations").GetInt32(),
                parallelism = kdf.GetProperty("parallelism").GetInt32();
            if (kdf.GetProperty("hashLength").GetInt32() != 32) throw new FormatException();
            byte[] salt = Convert.FromBase64String(kdf.GetProperty("salt").GetString()!);
            var encrypted = root.GetProperty("encrypted");
            byte[] nonce = Convert.FromBase64String(encrypted.GetProperty("nonce").GetString()!),
                tag = Convert.FromBase64String(encrypted.GetProperty("authTag").GetString()!),
                ciphertext = Convert.FromBase64String(encrypted.GetProperty("ciphertext").GetString()!);
            if (nonce.Length != 12 || tag.Length != 16 || ciphertext.Length == 0) throw new FormatException();
            key = await CryptoService.DeriveCompatibleKeyAsync(password, salt, memory, iterations, parallelism);
            byte[] envelope = new byte[28 + ciphertext.Length];
            nonce.CopyTo(envelope, 0); tag.CopyTo(envelope, 12); ciphertext.CopyTo(envelope, 28);
            using var payload = StrictJson.Parse(new CryptoService().Decrypt(Convert.ToBase64String(envelope), key));
            var items = payload.RootElement.GetProperty("entries");
            if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() > CapacityLimits.MaximumEntries) throw new FormatException();
            foreach (var item in items.EnumerateArray())
            {
                var entry = new AuthenticatorEntry
                {
                    Issuer = item.GetProperty("issuer").GetString()!,
                    AccountName = item.GetProperty("account").GetString()!,
                    Secret = item.GetProperty("secret").GetString()!,
                    Algorithm = item.GetProperty("algorithm").GetString()!,
                    Digits = item.GetProperty("digits").GetInt32(),
                    Period = item.GetProperty("period").GetInt32(),
                    Favorite = item.TryGetProperty("favorite", out var favorite) && favorite.GetBoolean()
                };
                entries.Add(entry);
                OtpAuthParser.Validate(entry);
            }
            return entries;
        }
        catch (CryptographicException) { foreach (var e in entries) e.Secret = ""; throw; }
        catch (Exception ex) when (ex is FormatException or JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException or OverflowException)
        { foreach (var e in entries) e.Secret = ""; throw new FormatException("旧版备份结构、加密参数或账号数据无效。"); }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
}
