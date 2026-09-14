namespace SecureAuthenticator.Core.Interfaces;
public interface ITotpGenerator
{
    string GenerateCode(string secretBase32, string algorithm = "SHA1", int digits = 6, int period = 30, DateTimeOffset? timestamp = null);
    int GetRemainingSeconds(int period = 30, DateTimeOffset? timestamp = null);
}
