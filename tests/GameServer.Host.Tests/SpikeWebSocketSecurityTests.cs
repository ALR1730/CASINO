using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using Core.Contracts.V1;
using Core.Gaming.Contracts;
using Xunit;

namespace GameServer.Host.Tests;

public sealed class SpikeWebSocketSecurityTests
{
    [Fact]
    public async Task HealthAndTicketGuards_RejectMissingInvalidNonWsAndReplayedTickets()
    {
        await using RunningGameServerHost host = await RunningGameServerHost.StartAsync();
        using var http = new HttpClient { BaseAddress = host.HttpBaseUri };

        HttpResponseMessage live = await http.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);

        HttpResponseMessage missingTicket = await http.GetAsync("/ws/game");
        Assert.Equal(HttpStatusCode.Unauthorized, missingTicket.StatusCode);
        ApiErrorResponse? missingErr = await missingTicket.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal(GameSessionErrorCodes.TicketInvalid, missingErr?.Code);

        string validTicket = host.IssueTicket();
        HttpResponseMessage nonWs = await http.GetAsync($"/ws/game?playerSessionId={Uri.EscapeDataString(validTicket)}");
        Assert.Equal(HttpStatusCode.BadRequest, nonWs.StatusCode);

        using var ws1 = new ClientWebSocket();
        await ws1.ConnectAsync(new Uri($"{host.WebSocketUri}?playerSessionId={Uri.EscapeDataString(validTicket)}"), CancellationToken.None);
        Assert.Equal(WebSocketState.Open, ws1.State);

        using var wsReplay = new ClientWebSocket();
        await Assert.ThrowsAsync<WebSocketException>(() =>
            wsReplay.ConnectAsync(new Uri($"{host.WebSocketUri}?playerSessionId={Uri.EscapeDataString(validTicket)}"), CancellationToken.None));

        await ws1.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
    }

    [Fact]
    public async Task OversizedInboundFrame_ClosesSocketWithMessageTooBig()
    {
        await using RunningGameServerHost host = await RunningGameServerHost.StartAsync();
        string ticket = host.IssueTicket();
        using var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader(SpikeWebSocketEndpoints.TicketHeaderName, ticket);
        await ws.ConnectAsync(host.WebSocketUri, CancellationToken.None);

        byte[] oversized = Encoding.UTF8.GetBytes(new string('A', SpikeWebSocketHandler.MaxInboundFrameBytes + 128));
        await ws.SendAsync(oversized, WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None);

        byte[] rx = new byte[256];
        WebSocketReceiveResult closeResult = await ws.ReceiveAsync(rx, CancellationToken.None);
        Assert.Equal(WebSocketMessageType.Close, closeResult.MessageType);
        Assert.Equal(WebSocketCloseStatus.MessageTooBig, closeResult.CloseStatus);
    }
}
