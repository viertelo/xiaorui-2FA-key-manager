namespace SecureAuthenticator.Core.Models;

// Plaintext exists only while the vault is unlocked. Never log or persist this model directly.
public sealed class AuthenticatorEntry
{
    public int Id { get; set; }
    public string Issuer { get; set; } = "";
    public string AccountName { get; set; } = "";
    public string Secret { get; set; } = "";
    public string Algorithm { get; set; } = "SHA1";
    public int Digits { get; set; } = 6;
    public int Period { get; set; } = 30;
    public bool Favorite { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public AuthenticatorEntry Copy() => (AuthenticatorEntry)MemberwiseClone();
}
