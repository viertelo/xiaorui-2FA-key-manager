using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
namespace SecureAuthenticator.Core;
public sealed record BrowserRequest(string? Id, string? Method, string? Uri = null);
public sealed record BrowserResponse(string? Id, bool Success, string? Status = null, string? Error = null);
public static class BrowserProtocol
{
    public const int MaximumMessageBytes = 65536;
    public static string PipeName => "SecureAuthenticator-" + Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(Environment.UserDomainName + "\\" + Environment.UserName)))[..24];
    public static JsonSerializerOptions JsonOptions { get; } = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };
    public static async Task<byte[]?> ReadAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        byte[] header = new byte[4];
        if (await stream.ReadAsync(header.AsMemory(0, 1), cancellationToken) == 0) return null;
        await stream.ReadExactlyAsync(header.AsMemory(1), cancellationToken);
        int length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length <= 0 || length > MaximumMessageBytes) throw new InvalidDataException("Invalid message length.");
        byte[] body = new byte[length];
        await stream.ReadExactlyAsync(body, cancellationToken); return body;
    }
    public static async Task WriteAsync<T>(Stream stream, T response, CancellationToken cancellationToken = default)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(response, JsonOptions);
        if (body.Length > MaximumMessageBytes) throw new InvalidDataException("Message too large.");
        byte[] header = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(header, body.Length);
        await stream.WriteAsync(header, cancellationToken); await stream.WriteAsync(body, cancellationToken); await stream.FlushAsync(cancellationToken);
    }
}
