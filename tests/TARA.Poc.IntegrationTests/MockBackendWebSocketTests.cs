using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TARA.Poc.IntegrationTests;

public class MockBackendWebSocketTests : IAsyncDisposable
{
    private readonly WebApplicationFactory<TARA.Poc.MockBackend.Program> _factory =
        PocTestHost.CreateMockFactory();

    [Fact]
    public async Task WebSocket_EchoesPayload()
    {
        var wsClient = _factory.Server.CreateWebSocketClient();
        using var socket = await wsClient.ConnectAsync(new Uri("ws://localhost/ws"), CancellationToken.None);

        var send = Encoding.UTF8.GetBytes("tara-p0-02");
        await socket.SendAsync(send, WebSocketMessageType.Text, true, CancellationToken.None);

        var buffer = new byte[256];
        var result = await socket.ReceiveAsync(buffer, CancellationToken.None);
        var text = Encoding.UTF8.GetString(buffer.AsSpan(0, result.Count));

        Assert.StartsWith("echo:", text, StringComparison.Ordinal);
        Assert.Contains("tara-p0-02", text, StringComparison.Ordinal);

        if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        }
    }

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();
}