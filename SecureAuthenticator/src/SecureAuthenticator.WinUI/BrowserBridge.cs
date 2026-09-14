using System.IO.Pipes;
using System.Text.Json;
using SecureAuthenticator.Core;
namespace SecureAuthenticator_WinUI;
internal sealed class BrowserBridge : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly Func<BrowserRequest, CancellationToken, Task<BrowserResponse>> _handler;
    private readonly Task _loop;
    public BrowserBridge(Func<BrowserRequest,CancellationToken,Task<BrowserResponse>> handler)
    { _handler = handler; _loop = Task.Run(Listen); }
    private async Task Listen()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(BrowserProtocol.PipeName, PipeDirection.InOut, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(_stop.Token);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                timeout.CancelAfter(TimeSpan.FromMinutes(2));
                var body = await BrowserProtocol.ReadAsync(pipe, timeout.Token);
                if (body == null) continue;
                var request = JsonSerializer.Deserialize<BrowserRequest>(body, BrowserProtocol.JsonOptions);
                var response = request == null ? new BrowserResponse(null, false, Error: "INVALID_REQUEST")
                    : await _handler(request, timeout.Token).WaitAsync(timeout.Token);
                await BrowserProtocol.WriteAsync(pipe, response, timeout.Token);
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or JsonException or OperationCanceledException)
            {
                if (_stop.IsCancellationRequested) break;
                try { await Task.Delay(250, _stop.Token); }
                catch (OperationCanceledException) { break; }
            }
        }
    }
    public void Dispose() { _stop.Cancel(); }
}
