using System.Text;
using SecureAuthenticator.Core;
namespace SecureAuthenticator.Backup;

public static class ImportFile
{
    public const int MaximumBytes = CapacityLimits.MaximumFileBytes;
    public static async Task<string> ReadAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[8192];
        try
        {
            int read;
            while ((read = await stream.ReadAsync(chunk, cancellationToken)) != 0)
            {
                if (buffer.Length + read > MaximumBytes) throw new FormatException("导入文件超过容量上限。");
                buffer.Write(chunk, 0, read);
            }
            var bytes = buffer.GetBuffer().AsSpan(0, (int)buffer.Length);
            try
            {
                if (bytes.StartsWith(new byte[] { 0xFF, 0xFE })) return new UnicodeEncoding(false, true, true).GetString(bytes[2..]);
                if (bytes.StartsWith(new byte[] { 0xFE, 0xFF })) return new UnicodeEncoding(true, true, true).GetString(bytes[2..]);
                if (bytes.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF })) bytes = bytes[3..];
                return new UTF8Encoding(false, true).GetString(bytes);
            }
            catch (DecoderFallbackException) { throw new FormatException("文件编码无效，请使用 UTF-8 或带 BOM 的 UTF-16。"); }
        }
        finally
        {
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(chunk);
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(buffer.GetBuffer());
        }
    }
}
