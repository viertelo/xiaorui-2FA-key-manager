namespace SecureAuthenticator.Core.Interfaces;

public interface ITotpGenerator
{
    /// <summary>
    /// Generates a TOTP code for the given secret at the current time.
    /// </summary>
    /// <param name="secretBase32">The base32 encoded TOTP secret.</param>
    /// <returns>The 6-digit (or configured length) TOTP code.</returns>
    string GenerateCode(string secretBase32);

    /// <summary>
    /// Calculates the remaining seconds until the current TOTP code expires.
    /// </summary>
    /// <returns>Seconds remaining (0-30 typically).</returns>
    int GetRemainingSeconds();
}
