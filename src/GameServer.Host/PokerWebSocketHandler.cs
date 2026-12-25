using System.Buffers;
using System.Net.WebSockets;
using System.Text.Json;
using Core.Contracts.V1;
using Core.Domain;
using Core.Gaming.Contracts;
using Games.Poker.Application;
using Games.Poker.Domain;

namespace GameServer.Host;

internal static class PokerWebSocketHandler
{
    public const int MaxInboundFrameBytes = 4096;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task RunAsync(
        WebSocket socket,
        GameSessionTicketClaims claims,
        PokerRoomManager rooms,
        PokerConnectionRegistry connections,
        CancellationToken cancellationToken)
    {
        PokerTableRoom room = rooms.GetOrCreate(claims.TableId, claims.GameMode);
        string displayName = $"Player {claims.PlayerId.ToString("N")[..6]}";
        Result<PokerRoomJoinOutcome> joined = await room
            .JoinAsync(claims.PlayerId, displayName, claims.SessionId, cancellationToken)
            .ConfigureAwait(false);
        if (joined.IsFailure)
        {
            await SendDirectAsync(
                socket,
                new RealtimeErrorEvent(joined.Error.Code, joined.Error.Message),
                cancellationToken).ConfigureAwait(false);
            await CloseQuietlyAsync(socket, WebSocketCloseStatus.PolicyViolation, joined.Error.Code, cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        PokerConnection connection = connections.Register(claims.TableId, claims.PlayerId, claims.SessionId, socket);
        try
        {
            await connections.BroadcastSnapshotAsync(room, cancellationToken).ConfigureAwait(false);
            await ReceiveLoopAsync(socket, claims, room, connections, connection, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            bool wasCurrent = connections.Unregister(room.TableId, claims.PlayerId, connection);
            if (wasCurrent)
            {
                _ = await room.SetConnectedAsync(claims.PlayerId, false, CancellationToken.None).ConfigureAwait(false);
                await connections.BroadcastSnapshotAsync(room, CancellationToken.None).ConfigureAwait(false);
            }

            connection.Dispose();
            await CloseQuietlyAsync(socket, WebSocketCloseStatus.NormalClosure, "Session closed", cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static async Task ReceiveLoopAsync(
        WebSocket socket,
        GameSessionTicketClaims claims,
        PokerTableRoom room,
        PokerConnectionRegistry connections,
        PokerConnection connection,
        CancellationToken cancellationToken)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(MaxInboundFrameBytes + 1);
        try
        {
            while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                if (!connections.IsCurrent(room.TableId, claims.PlayerId, connection))
                {
                    return;
                }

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

                PokerActionRequest? request = TryDeserialize(buffer.AsSpan(0, received.Count));
                if (request is null)
                {
                    await SendErrorAsync(
                        connections,
                        room.TableId,
                        claims.PlayerId,
                        "INVALID_PAYLOAD",
                        "El mensaje no es un comando JSON válido.",
                        null,
                        cancellationToken).ConfigureAwait(false);
                    continue;
                }

                bool shouldClose = await HandleCommandAsync(socket, claims, room, connections, request, cancellationToken)
                    .ConfigureAwait(false);
                if (shouldClose)
                {
                    return;
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static async Task<bool> HandleCommandAsync(
        WebSocket socket,
        GameSessionTicketClaims claims,
        PokerTableRoom room,
        PokerConnectionRegistry connections,
        PokerActionRequest request,
        CancellationToken cancellationToken)
    {
        string? commandType = request.Type?.Trim().ToUpperInvariant();
        if (string.Equals(commandType, "LEAVE", StringComparison.Ordinal))
        {
            Result left = await room.LeaveAsync(claims.PlayerId, cancellationToken).ConfigureAwait(false);
            if (left.IsFailure)
            {
                await SendErrorAsync(
                    connections,
                    room.TableId,
                    claims.PlayerId,
                    left.Error.Code,
                    left.Error.Message,
                    request.IdempotencyKey,
                    cancellationToken).ConfigureAwait(false);
                return false;
            }

            await CloseQuietlyAsync(socket, WebSocketCloseStatus.NormalClosure, "Player left table", cancellationToken)
                .ConfigureAwait(false);
            return true;
        }

        if (string.Equals(commandType, "START_HAND", StringComparison.Ordinal)
            || string.Equals(commandType, "NEXT_HAND", StringComparison.Ordinal))
        {
            Result<bool> started = await room.StartNextHandAsync(cancellationToken).ConfigureAwait(false);
            if (started.IsFailure)
            {
                await SendErrorAsync(
                    connections,
                    room.TableId,
                    claims.PlayerId,
                    started.Error.Code,
                    started.Error.Message,
                    request.IdempotencyKey,
                    cancellationToken).ConfigureAwait(false);
                return false;
            }

            if (!started.Value)
            {
                await SendErrorAsync(
                    connections,
                    room.TableId,
                    claims.PlayerId,
                    PokerTableErrorCodes.HandAlreadyInProgress,
                    "Ya hay una mano activa en la mesa.",
                    request.IdempotencyKey,
                    cancellationToken).ConfigureAwait(false);
                return false;
            }

            await connections.BroadcastSnapshotAsync(room, cancellationToken).ConfigureAwait(false);
            return false;
        }

        if (string.IsNullOrWhiteSpace(request.ActionType))
        {
            await SendErrorAsync(
                connections,
                room.TableId,
                claims.PlayerId,
                PokerTableErrorCodes.InvalidAction,
                "Falta actionType en el comando.",
                request.IdempotencyKey,
                cancellationToken).ConfigureAwait(false);
            return false;
        }

        if (!Enum.TryParse(request.ActionType, ignoreCase: true, out PokerActionKind action)
            || !Enum.IsDefined(action))
        {
            await SendErrorAsync(
                connections,
                room.TableId,
                claims.PlayerId,
                PokerTableErrorCodes.InvalidAction,
                "La acción solicitada no es válida.",
                request.IdempotencyKey,
                cancellationToken).ConfigureAwait(false);
            return false;
        }

        Result<PokerRoomActionOutcome> acted = await room
            .ActAsync(claims.PlayerId, action, request.AmountChips, request.IdempotencyKey ?? Guid.Empty, cancellationToken)
            .ConfigureAwait(false);
        if (acted.IsFailure)
        {
            await SendErrorAsync(
                connections,
                room.TableId,
                claims.PlayerId,
                acted.Error.Code,
                acted.Error.Message,
                request.IdempotencyKey,
                cancellationToken).ConfigureAwait(false);
            return false;
        }

        await connections.BroadcastSnapshotAsync(room, cancellationToken).ConfigureAwait(false);
        if (acted.Value.HandResult is not null)
        {
            PokerHandResult result = acted.Value.HandResult;
            var handResultEvent = new PokerHandResultEvent(
                room.TableId,
                result.HandNumber,
                result.EndReason == PokerHandEndReason.Fold ? "FOLD" : "SHOWDOWN",
                result.Awards.Select(award => new PokerPotAwardDto(award.PlayerId, award.AmountChips, award.PotIndex)).ToArray(),
                result.NetDeltas.Select(delta => new PokerNetDeltaDto(delta.PlayerId, delta.DeltaChips)).ToArray());
            await connections.BroadcastAsync(room.TableId, handResultEvent, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    private static PokerActionRequest? TryDeserialize(ReadOnlySpan<byte> utf8Json)
    {
        try
        {
            return JsonSerializer.Deserialize<PokerActionRequest>(utf8Json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task SendErrorAsync(
        PokerConnectionRegistry connections,
        Guid tableId,
        Guid playerId,
        string code,
        string message,
        Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        await connections
            .SendToPlayerAsync(tableId, playerId, new RealtimeErrorEvent(code, message, idempotencyKey), cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task SendDirectAsync(WebSocket socket, object payload, CancellationToken cancellationToken)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
        try
        {
            if (socket.State == WebSocketState.Open)
            {
                await socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
        {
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
