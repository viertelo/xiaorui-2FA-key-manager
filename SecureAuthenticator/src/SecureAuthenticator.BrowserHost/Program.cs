using System.IO.Pipes;
using System.Text.Json;
using SecureAuthenticator.Core;

using var input = Console.OpenStandardInput();
using var output = Console.OpenStandardOutput();
while (true)
{
    byte[]? body;
    try { body = await BrowserProtocol.ReadAsync(input); }
    catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException) { break; }
    if (body == null) break;
    BrowserResponse response;
    BrowserRequest? request = null;
    try
    {
        request = JsonSerializer.Deserialize<BrowserRequest>(body, BrowserProtocol.JsonOptions);
        if (request?.Method is not ("ping" or "get_status" or "add_otp"))
            response = new(request?.Id, false, Error: "UNSUPPORTED_METHOD");
        else
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            using var pipe = new NamedPipeClientStream(".", BrowserProtocol.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(3000, timeout.Token);
            await BrowserProtocol.WriteAsync(pipe, request, timeout.Token);
            byte[] reply = await BrowserProtocol.ReadAsync(pipe, timeout.Token) ?? throw new IOException();
            response = JsonSerializer.Deserialize<BrowserResponse>(reply, BrowserProtocol.JsonOptions) ?? throw new JsonException();
        }
    }
    catch (JsonException) { response = new(request?.Id, false, Error: "INVALID_REQUEST"); }
    catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException)
    { response = new(request?.Id, false, Error: "DESKTOP_UNAVAILABLE"); }
    await BrowserProtocol.WriteAsync(output, response);
}
