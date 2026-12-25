using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using SecureAuthenticator.Core.Interfaces;
namespace SecureAuthenticator.Totp;
public sealed class TotpGenerator : ITotpGenerator
{
    public string GenerateCode(string secretBase32, string algorithm = "SHA1", int digits = 6, int period = 30, DateTimeOffset? timestamp = null)
    {
        if (digits is not (6 or 8) || period is not (30 or 60)) throw new ArgumentException("不支持的验证码参数。");
        long seconds = (timestamp ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        if (seconds < 0) throw new ArgumentOutOfRangeException(nameof(timestamp));
        var key = Base32Encoding.ToBytes(secretBase32);
        try
        {
            Span<byte> counter = stackalloc byte[8];
            BinaryPrimitives.WriteInt64BigEndian(counter, seconds / period);
            byte[] hash = algorithm.ToUpperInvariant() switch
            {
                "SHA1" => HMACSHA1.HashData(key, counter),
                "SHA256" => HMACSHA256.HashData(key, counter),
                "SHA512" => HMACSHA512.HashData(key, counter),
                _ => throw new ArgumentException("不支持的 HMAC 算法。")
            };
            int offset = hash[^1] & 15;
            int binary = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset, 4)) & int.MaxValue;
            return (binary % (digits == 6 ? 1000000 : 100000000)).ToString("D" + digits, CultureInfo.InvariantCulture);
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    public int GetRemainingSeconds(int period = 30, DateTimeOffset? timestamp = null)
    {
        if (period is not (30 or 60)) throw new ArgumentOutOfRangeException(nameof(period));
        long seconds = (timestamp ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        if (seconds < 0) throw new ArgumentOutOfRangeException(nameof(timestamp));
        return period - (int)(seconds % period);
    }
}
