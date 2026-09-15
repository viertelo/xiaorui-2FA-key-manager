using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;
using SecureAuthenticator.Core;
using SecureAuthenticator.Core.Interfaces;
namespace SecureAuthenticator.Crypto;
public sealed class CryptoService : ICryptoService
{
    // v1/v2 KDF contract: Argon2id, 64 MiB, 3 passes, 4 lanes, 32-byte key.
    public async Task<(byte[] Key, byte[] Salt)> DeriveKeyAsync(string password, byte[]? salt = null)
    {
        if (password.Length > 1024) throw new ArgumentException("密码过长。");
        salt ??= RandomNumberGenerator.GetBytes(32);
        if (salt.Length is not (16 or 32)) throw new FormatException("KDF Salt 无效。");
        return (await DeriveCompatibleKeyAsync(password, salt, 65536, 3, 4), salt);
    }
    // Bounded legacy parameters are accepted only for reading existing backups.
    public static async Task<byte[]> DeriveCompatibleKeyAsync(string password, byte[] salt, int memory, int iterations, int parallelism)
    {
        if (password.Length > 1024 || salt.Length is not (16 or 32) ||
            memory is < 8192 or > 262144 || iterations is < 1 or > 10 || parallelism is < 1 or > 8)
            throw new FormatException("不支持的备份密码或 KDF 参数。");
        var bytes = Encoding.UTF8.GetBytes(password);
        try
        {
            using var argon = new Argon2id(bytes) { Salt = salt, DegreeOfParallelism = parallelism, Iterations = iterations, MemorySize = memory };
            return await argon.GetBytesAsync(32);
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
    public string Encrypt(string plaintext, byte[] key)
    {
        byte[] plain = Encoding.UTF8.GetBytes(plaintext);
        try
        {
            long projectedEnvelopeChars = ((28L + plain.Length + 2) / 3) * 4;
            if (projectedEnvelopeChars > CapacityLimits.MaximumEncryptedEnvelopeCharacters)
                throw new FormatException("待加密数据超过容量上限。");
            byte[] envelope = new byte[28 + plain.Length];
            RandomNumberGenerator.Fill(envelope.AsSpan(0, 12));
            using var aes = new AesGcm(key, 16);
            aes.Encrypt(envelope.AsSpan(0, 12), plain, envelope.AsSpan(28), envelope.AsSpan(12, 16));
            return Convert.ToBase64String(envelope);
        }
        finally { SecureClear(plain); }
    }
    public string Decrypt(string encryptedEnvelope, byte[] key)
    {
        if (encryptedEnvelope.Length > CapacityLimits.MaximumEncryptedEnvelopeCharacters) throw new FormatException("加密数据过大。");
        byte[] envelope = Convert.FromBase64String(encryptedEnvelope);
        if (envelope.Length < 28) throw new CryptographicException("加密数据无效。");
        byte[] plain = new byte[envelope.Length - 28];
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(envelope.AsSpan(0, 12), envelope.AsSpan(28), envelope.AsSpan(12, 16), plain);
            return Encoding.UTF8.GetString(plain);
        }
        finally { SecureClear(plain); }
    }
    public void SecureClear(byte[] data) => CryptographicOperations.ZeroMemory(data);
}
