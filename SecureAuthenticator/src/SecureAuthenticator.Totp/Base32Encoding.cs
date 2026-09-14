using System.Security.Cryptography;
namespace SecureAuthenticator.Totp;
public static class Base32Encoding
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    public static byte[] ToBytes(string input)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(input);
        var text = input.Trim().ToUpperInvariant();
        var value = text.TrimEnd('=');
        int remainder = value.Length % 8;
        if (value.Length == 0 || remainder is 1 or 3 or 6 ||
            (value.Length != text.Length && (text.Length % 8 != 0 || text.Length - value.Length != (8 - remainder) % 8)))
            throw new FormatException("Base32 长度或填充无效。");
        byte[] bytes = new byte[value.Length * 5 / 8];
        int buffer = 0, bits = 0, index = 0;
        foreach (char c in value)
        {
            int n = Alphabet.IndexOf(c);
            if (n < 0) throw new FormatException("密钥必须是 Base32（A-Z、2-7）。");
            buffer = (buffer << 5) | n;
            bits += 5;
            if (bits >= 8) { bits -= 8; bytes[index++] = (byte)(buffer >> bits); }
        }
        if (bits > 0 && (buffer & ((1 << bits) - 1)) != 0)
        { CryptographicOperations.ZeroMemory(bytes); throw new FormatException("Base32 尾部位无效。"); }
        return bytes;
    }
    public static string FromBytes(byte[] bytes)
    {
        var output = new System.Text.StringBuilder();
        int buffer = 0, bits = 0;
        foreach (byte b in bytes)
        {
            buffer = (buffer << 8) | b; bits += 8;
            while (bits >= 5) { bits -= 5; output.Append(Alphabet[(buffer >> bits) & 31]); }
        }
        if (bits > 0) output.Append(Alphabet[(buffer << (5 - bits)) & 31]);
        return output.ToString();
    }
}
