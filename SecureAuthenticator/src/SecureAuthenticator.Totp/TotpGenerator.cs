using System;
using System.Security.Cryptography;
using SecureAuthenticator.Core.Interfaces;

namespace SecureAuthenticator.Totp;

public class TotpGenerator : ITotpGenerator
{
    private const int Period = 30;

    public string GenerateCode(string secretBase32)
    {
        byte[] secret = Base32Encoding.ToBytes(secretBase32);
        
        long unixTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long counter = unixTimestamp / Period;
        
        byte[] counterBytes = BitConverter.GetBytes(counter);
        
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(counterBytes);
        }
        
        using (var hmac = new HMACSHA1(secret))
        {
            byte[] hash = hmac.ComputeHash(counterBytes);
            int offset = hash[hash.Length - 1] & 0x0F;
            
            int binary =
                ((hash[offset] & 0x7f) << 24) |
                ((hash[offset + 1] & 0xff) << 16) |
                ((hash[offset + 2] & 0xff) << 8) |
                (hash[offset + 3] & 0xff);
                
            int otp = binary % 1000000;
            return otp.ToString("D6");
        }
    }

    public int GetRemainingSeconds()
    {
        long unixTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return Period - (int)(unixTimestamp % Period);
    }
}
