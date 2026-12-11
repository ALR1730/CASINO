using System.Buffers;
using System.Net.WebSockets;
using System.Text.Json;
using Core.Contracts.V1;

namespace GameServer.Host;

internal static class SpikeWebSocketHandler
{
    public const int MaxInboundFrameBytes = 4096;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task RunEchoLoopAsync(
        WebSocket socket,
        GameServerWorker worker,
        SpikeTableRegistry registry,
        CancellationToken cancellationToken)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(MaxInboundFrameBytes + 1);
        try
        {
            while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                ValueWebSocketReceiveResult received = await socket
                    .ReceiveAsync(buffer.AsMemory(0, MaxInboundFrameBytes + 1), cancellationToken)
                    .ConfigureAwait(false);

                if (received.MessageType == WebSocketMessageType.Close)
                {
                    await CloseQuietlyAsync(socket, WebSocketCloseStatus.NormalClosure, "Client closed", cancellationToken)
                        .ConfigureAwait(false);
                    return;
                }

                if (!received.EndOfMessage || received.Count > MaxInboundFrameBytes)
                {
                    await CloseQuietlyAsync(socket, WebSocketCloseStatus.MessageTooBig, "Frame exceeds 4096 bytes", cancellationToken)
                        .ConfigureAwait(false);
                    return;
                }

                if (received.MessageType != WebSocketMessageType.Text)
                {
                    await CloseQuietlyAsync(socket, WebSocketCloseStatus.InvalidMessageType, "Text JSON required", cancellationToken)
                        .ConfigureAwait(false);
                    return;
                }

                SpikePingCommand? ping = TryDeserializePing(buffer.AsSpan(0, received.Count));
                if (ping is null)
                {
                    await CloseQuietlyAsync(socket, WebSocketCloseStatus.InvalidPayloadData, "Invalid SpikePingCommand", cancellationToken)
                        .ConfigureAwait(false);
                    return;
                }

                SpikePongEvent pong = worker.HandleSpikePing(ping, registry.ActiveTablesCount);
                byte[] outbound = JsonSerializer.SerializeToUtf8Bytes(pong, JsonOptions);
                await socket
                    .SendAsync(outbound, WebSocketMessageType.Text, endOfMessage: true, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static SpikePingCommand? TryDeserializePing(ReadOnlySpan<byte> utf8Json)
    {
        try
        {
            return JsonSerializer.Deserialize<SpikePingCommand>(utf8Json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task CloseQuietlyAsync(
        WebSocket socket,
        WebSocketCloseStatus status,
        string description,
        CancellationToken cancellationToken)
    {
        try
        {
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                await socket.CloseOutputAsync(status, description, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
        {
        }
    }
}
