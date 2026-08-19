using System.Threading.Tasks;

namespace SecureAuthenticator.Core.Interfaces;

public interface ICryptoService
{
    /// <summary>
    /// Derives an encryption key from the given master password using Argon2id.
    /// </summary>
    /// <param name="password">The master password.</param>
    /// <param name="salt">The salt. If null, a new salt is generated (for initial setup).</param>
    /// <returns>A tuple containing the derived key and the salt used.</returns>
    Task<(byte[] Key, byte[] Salt)> DeriveKeyAsync(string password, byte[]? salt = null);

    /// <summary>
    /// Encrypts plaintext data using AES-256-GCM.
    /// </summary>
    /// <param name="plaintext">The data to encrypt.</param>
    /// <param name="key">The 256-bit AES key.</param>
    /// <returns>A Base64 encoded string containing the encryption envelope (nonce + ciphertext + tag).</returns>
    string Encrypt(string plaintext, byte[] key);

    /// <summary>
    /// Decrypts a Base64 encoded encryption envelope using AES-256-GCM.
    /// </summary>
    /// <param name="encryptedEnvelope">The Base64 encoded envelope.</param>
    /// <param name="key">The 256-bit AES key.</param>
    /// <returns>The decrypted plaintext string.</returns>
    string Decrypt(string encryptedEnvelope, byte[] key);
    
    /// <summary>
    /// Clears sensitive data from memory.
    /// </summary>
    void SecureClear(byte[] data);
}
