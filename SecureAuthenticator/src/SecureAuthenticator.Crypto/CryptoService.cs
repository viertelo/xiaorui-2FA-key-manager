using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Konscious.Security.Cryptography;
using SecureAuthenticator.Core.Interfaces;

namespace SecureAuthenticator.Crypto;

public class CryptoService : ICryptoService
{
    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    
    // Argon2id parameters
    private const int Argon2DegreeOfParallelism = 4; // 4 threads
    private const int Argon2Iterations = 3; 
    private const int Argon2MemorySize = 65536; // 64 MB

    public async Task<(byte[] Key, byte[] Salt)> DeriveKeyAsync(string password, byte[]? salt = null)
    {
        if (salt == null)
        {
            salt = new byte[SaltSize];
            RandomNumberGenerator.Fill(salt);
        }

        var passwordBytes = Encoding.UTF8.GetBytes(password);
        
        using var argon2 = new Argon2id(passwordBytes)
        {
            DegreeOfParallelism = Argon2DegreeOfParallelism,
            Iterations = Argon2Iterations,
            MemorySize = Argon2MemorySize,
            Salt = salt
        };

        var key = await argon2.GetBytesAsync(32); // 256 bits

        SecureClear(passwordBytes); // Best effort clear

        return (key, salt);
    }

    public string Encrypt(string plaintext, byte[] key)
    {
        if (key.Length != 32) throw new ArgumentException("Key must be 32 bytes for AES-256");

        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        
        byte[] nonce = new byte[NonceSize];
        RandomNumberGenerator.Fill(nonce);

        byte[] ciphertext = new byte[plaintextBytes.Length];
        byte[] tag = new byte[TagSize];

#pragma warning disable SYSLIB0053 // AesGcm taking key only is preferred, but for compatibility if it warns
        using (var aesGcm = new AesGcm(key))
#pragma warning restore SYSLIB0053
        {
            aesGcm.Encrypt(nonce, plaintextBytes, ciphertext, tag);
        }

        // Combine into a single envelope: [Nonce (12)] + [Tag (16)] + [Ciphertext (...)]
        byte[] envelope = new byte[NonceSize + TagSize + ciphertext.Length];
        Buffer.BlockCopy(nonce, 0, envelope, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, envelope, NonceSize, TagSize);
        Buffer.BlockCopy(ciphertext, 0, envelope, NonceSize + TagSize, ciphertext.Length);

        return Convert.ToBase64String(envelope);
    }

    public string Decrypt(string encryptedEnvelope, byte[] key)
    {
        if (key.Length != 32) throw new ArgumentException("Key must be 32 bytes for AES-256");

        byte[] envelope = Convert.FromBase64String(encryptedEnvelope);
        if (envelope.Length < NonceSize + TagSize)
        {
            throw new CryptographicException("Invalid encrypted payload size.");
        }

        byte[] nonce = new byte[NonceSize];
        byte[] tag = new byte[TagSize];
        byte[] ciphertext = new byte[envelope.Length - NonceSize - TagSize];

        Buffer.BlockCopy(envelope, 0, nonce, 0, NonceSize);
        Buffer.BlockCopy(envelope, NonceSize, tag, 0, TagSize);
        Buffer.BlockCopy(envelope, NonceSize + TagSize, ciphertext, 0, ciphertext.Length);

        byte[] plaintextBytes = new byte[ciphertext.Length];

#pragma warning disable SYSLIB0053
        using (var aesGcm = new AesGcm(key))
#pragma warning restore SYSLIB0053
        {
            aesGcm.Decrypt(nonce, ciphertext, tag, plaintextBytes);
        }

        return Encoding.UTF8.GetString(plaintextBytes);
    }

    public void SecureClear(byte[] data)
    {
        if (data != null)
        {
            Array.Clear(data, 0, data.Length);
        }
    }
}
