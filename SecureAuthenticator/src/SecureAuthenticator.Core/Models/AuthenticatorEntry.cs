using System;

namespace SecureAuthenticator.Core.Models;

public class AuthenticatorEntry
{
    public int Id { get; set; }
    public string Issuer { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    
    /// <summary>
    /// The encrypted TOTP secret. The payload format is handled by ICryptoService.
    /// Typically includes the nonce, ciphertext, and authentication tag.
    /// </summary>
    public string EncryptedSecret { get; set; } = string.Empty;
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
