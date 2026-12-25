using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Core.Gaming.Contracts;
using Xunit;

namespace GameServer.Host.Tests;

public sealed class PokerWebSocketTests
{
    [Fact]
    public async Task PokerTable_StartsHandsHidesOpponentCardsAndReportsFoldResult()
    {
        await using RunningGameServerHost host = await RunningGameServerHost.StartAsync();
        Guid tableId = Guid.CreateVersion7();
        Guid player1 = Guid.CreateVersion7();
        Guid player2 = Guid.CreateVersion7();
        string ticket1 = host.IssueTicket(tableId, player1, GameSessionModes.SocialCash);
        string ticket2 = host.IssueTicket(tableId, player2, GameSessionModes.SocialCash);

        using var ws1 = new ClientWebSocket();
        using var ws2 = new ClientWebSocket();
        await ws1.ConnectAsync(new Uri($"{host.WebSocketUri}?playerSessionId={Uri.EscapeDataString(ticket1)}"), CancellationToken.None);
        await ws2.ConnectAsync(new Uri($"{host.WebSocketUri}?playerSessionId={Uri.EscapeDataString(ticket2)}"), CancellationToken.None);

        using JsonDocument snapshot1 = await ReceiveUntilAsync(ws1, doc => HasProperty(doc, "phase") && PhaseIs(doc, "PRE_FLOP"));
        using JsonDocument snapshot2 = await ReceiveUntilAsync(ws2, doc => HasProperty(doc, "phase") && PhaseIs(doc, "PRE_FLOP"));

        string json1 = snapshot1.RootElement.GetRawText();
        string json2 = snapshot2.RootElement.GetRawText();
        string[] cards1 = ReadCards(snapshot1.RootElement, "localPlayerHoleCards");
        string[] cards2 = ReadCards(snapshot2.RootElement, "localPlayerHoleCards");
        Assert.Equal(2, cards1.Length);
        Assert.Equal(2, cards2.Length);
        Assert.NotEqual(cards1.Order(), cards2.Order());

        foreach (string card in cards1)
        {
            Assert.DoesNotContain($"\"{card}\"", json2, StringComparison.Ordinal);
        }

        JsonElement seats1 = snapshot1.RootElement.GetProperty("seats");
        Assert.Equal(9, seats1.GetArrayLength());
        foreach (JsonElement seat in seats1.EnumerateArray())
        {
            Assert.False(seat.TryGetProperty("holeCards", out _));
        }

        int activeSeat = snapshot1.RootElement.GetProperty("activeSeatIndex").GetInt32();
        Guid activePlayer = FindPlayerAtSeat(snapshot1.RootElement, activeSeat);
        ClientWebSocket activeSocket = activePlayer == player1 ? ws1 : ws2;
        ClientWebSocket waitingSocket = activePlayer == player1 ? ws2 : ws1;
        await SendJsonAsync(waitingSocket, new { actionType = "FOLD", amountChips = 0, idempotencyKey = Guid.NewGuid() });
        using JsonDocument error = await ReceiveUntilAsync(waitingSocket, doc => HasProperty(doc, "code"));
        Assert.Equal("NOT_YOUR_TURN", error.RootElement.GetProperty("code").GetString());

        await SendJsonAsync(activeSocket, new { actionType = "FOLD", amountChips = 0, idempotencyKey = Guid.NewGuid() });
        using JsonDocument finalSnapshot1 = await ReceiveUntilAsync(ws1, doc => HasProperty(doc, "phase") && PhaseIs(doc, "SHOWDOWN"));
        using JsonDocument finalSnapshot2 = await ReceiveUntilAsync(ws2, doc => HasProperty(doc, "phase") && PhaseIs(doc, "SHOWDOWN"));
        using JsonDocument handResult1 = await ReceiveUntilAsync(ws1, doc => HasProperty(doc, "endReason"));
        using JsonDocument handResult2 = await ReceiveUntilAsync(ws2, doc => HasProperty(doc, "endReason"));
        _ = finalSnapshot2;
        Assert.Equal("FOLD", handResult1.RootElement.GetProperty("endReason").GetString());
        Assert.Equal("FOLD", handResult2.RootElement.GetProperty("endReason").GetString());

        JsonElement awards = handResult1.RootElement.GetProperty("awards");
        Assert.Equal(1, awards.GetArrayLength());
        Guid winnerId = awards[0].GetProperty("playerId").GetGuid();
        Assert.Equal(activePlayer == player1 ? player2 : player1, winnerId);
        Assert.Equal(75L, awards[0].GetProperty("amountChips").GetInt64());

        long netTotal = 0;
        foreach (JsonElement delta in handResult1.RootElement.GetProperty("netDeltas").EnumerateArray())
        {
            netTotal += delta.GetProperty("deltaChips").GetInt64();
        }

        Assert.Equal(0L, netTotal);

        long stackTotal = 0;
        foreach (JsonElement seat in finalSnapshot1.RootElement.GetProperty("seats").EnumerateArray())
        {
            stackTotal += seat.GetProperty("stackChips").GetInt64();
        }

        Assert.Equal(2000L, stackTotal);
    }

    [Fact]
    public async Task PokerTable_ReconnectRestoresSeatWithoutBuyingInAgain()
    {
        await using RunningGameServerHost host = await RunningGameServerHost.StartAsync();
        Guid tableId = Guid.CreateVersion7();
        Guid player1 = Guid.CreateVersion7();
        Guid player2 = Guid.CreateVersion7();
        string ticket1 = host.IssueTicket(tableId, player1, GameSessionModes.SocialCash);
        string ticket2 = host.IssueTicket(tableId, player2, GameSessionModes.SocialCash);

        using var ws1 = new ClientWebSocket();
        using var ws2 = new ClientWebSocket();
        await ws1.ConnectAsync(new Uri($"{host.WebSocketUri}?playerSessionId={Uri.EscapeDataString(ticket1)}"), CancellationToken.None);
        await ws2.ConnectAsync(new Uri($"{host.WebSocketUri}?playerSessionId={Uri.EscapeDataString(ticket2)}"), CancellationToken.None);
        using JsonDocument preFlop1 = await ReceiveUntilAsync(ws1, doc => HasProperty(doc, "phase") && PhaseIs(doc, "PRE_FLOP"));
        using JsonDocument preFlop2 = await ReceiveUntilAsync(ws2, doc => HasProperty(doc, "phase") && PhaseIs(doc, "PRE_FLOP"));

        int activeSeat = preFlop1.RootElement.GetProperty("activeSeatIndex").GetInt32();
        Guid activePlayer = FindPlayerAtSeat(preFlop1.RootElement, activeSeat);
        ClientWebSocket activeSocket = activePlayer == player1 ? ws1 : ws2;
        await SendJsonAsync(activeSocket, new { actionType = "FOLD", amountChips = 0, idempotencyKey = Guid.NewGuid() });
        using JsonDocument handResult1 = await ReceiveUntilAsync(ws1, doc => HasProperty(doc, "endReason"));
        using JsonDocument handResult2 = await ReceiveUntilAsync(ws2, doc => HasProperty(doc, "endReason"));
        Assert.Equal("FOLD", handResult1.RootElement.GetProperty("endReason").GetString());
        _ = handResult2;

        ws1.Abort();
        using var ws1Reconnected = new ClientWebSocket();
        string reconnectTicket = host.IssueTicket(tableId, player1, GameSessionModes.SocialCash);
        await ws1Reconnected.ConnectAsync(
            new Uri($"{host.WebSocketUri}?playerSessionId={Uri.EscapeDataString(reconnectTicket)}"),
            CancellationToken.None);

        using JsonDocument reconnectSnapshot = await ReceiveUntilAsync(ws1Reconnected, doc => HasProperty(doc, "seats"));
        JsonElement seats = reconnectSnapshot.RootElement.GetProperty("seats");
        JsonElement seat1 = seats.EnumerateArray().Single(seat => seat.GetProperty("playerId").GetGuid() == player1);
        Assert.Equal(975L, seat1.GetProperty("stackChips").GetInt64());
        Assert.NotEqual("EMPTY", seat1.GetProperty("status").GetString());
        Assert.Equal(tableId, reconnectSnapshot.RootElement.GetProperty("tableId").GetGuid());
    }

    private static async Task SendJsonAsync(ClientWebSocket socket, object payload)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
        await socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None);
    }

    private static async Task<JsonDocument> ReceiveUntilAsync(ClientWebSocket socket, Func<JsonDocument, bool> predicate)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var seen = new List<string>();
        for (int attempt = 0; attempt < 30; attempt++)
        {
            using var stream = new MemoryStream();
            byte[] buffer = new byte[4096];
            ValueWebSocketReceiveResult result;
            try
            {
                do
                {
                    result = await socket.ReceiveAsync(buffer.AsMemory(), timeout.Token);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        throw new InvalidOperationException("El socket se cerró antes de recibir el mensaje esperado.");
                    }

                    stream.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                throw new InvalidOperationException($"No se recibió el mensaje esperado. Recibidos: {string.Join(" | ", seen)}");
            }

            JsonDocument document = JsonDocument.Parse(stream.ToArray());
            if (predicate(document))
            {
                return document;
            }

            seen.Add(document.RootElement.GetRawText());
            document.Dispose();
        }

        throw new InvalidOperationException($"No se recibió el mensaje esperado. Recibidos: {string.Join(" | ", seen)}");
    }

    private static bool HasProperty(JsonDocument document, string propertyName) =>
        document.RootElement.TryGetProperty(propertyName, out _);

    private static bool PhaseIs(JsonDocument document, string phase) =>
        string.Equals(document.RootElement.GetProperty("phase").GetString(), phase, StringComparison.Ordinal);

    private static string[] ReadCards(JsonElement element, string propertyName) =>
        element.GetProperty(propertyName).EnumerateArray().Select(card => card.GetString() ?? string.Empty).ToArray();

    private static Guid FindPlayerAtSeat(JsonElement snapshot, int seatIndex)
    {
        foreach (JsonElement seat in snapshot.GetProperty("seats").EnumerateArray())
        {
            if (seat.GetProperty("seatIndex").GetInt32() == seatIndex)
            {
                return seat.GetProperty("playerId").GetGuid();
            }
        }

        throw new InvalidOperationException("No se encontró el asiento activo en el snapshot.");
    }
}
