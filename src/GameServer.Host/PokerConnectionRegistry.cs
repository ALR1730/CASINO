using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;
using Games.Poker.Application;

namespace GameServer.Host;

internal sealed class PokerConnection : IDisposable
{
    public PokerConnection(Guid playerId, Guid sessionId, WebSocket socket)
    {
        PlayerId = playerId;
        SessionId = sessionId;
        Socket = socket;
    }

    public Guid PlayerId { get; }

    public Guid SessionId { get; }

    public WebSocket Socket { get; }

    public SemaphoreSlim SendLock { get; } = new(1, 1);

    public void Dispose() => SendLock.Dispose();
}

internal sealed class PokerConnectionRegistry
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, PokerConnection>> _connectionsByTable = new();

    public PokerConnection Register(Guid tableId, Guid playerId, Guid sessionId, WebSocket socket)
    {
        var connection = new PokerConnection(playerId, sessionId, socket);
        ConcurrentDictionary<Guid, PokerConnection> table = _connectionsByTable.GetOrAdd(
            tableId,
            static _ => new ConcurrentDictionary<Guid, PokerConnection>());
        table[playerId] = connection;
        return connection;
    }

    public bool IsCurrent(Guid tableId, Guid playerId, PokerConnection connection) =>
        _connectionsByTable.TryGetValue(tableId, out ConcurrentDictionary<Guid, PokerConnection>? table)
        && table.TryGetValue(playerId, out PokerConnection? current)
        && ReferenceEquals(current, connection);

    public bool Unregister(Guid tableId, Guid playerId, PokerConnection connection)
    {
        if (!_connectionsByTable.TryGetValue(tableId, out ConcurrentDictionary<Guid, PokerConnection>? table))
        {
            return false;
        }

        bool removed = table.TryRemove(new KeyValuePair<Guid, PokerConnection>(playerId, connection));
        if (table.IsEmpty)
        {
            _connectionsByTable.TryRemove(new KeyValuePair<Guid, ConcurrentDictionary<Guid, PokerConnection>>(tableId, table));
        }

        return removed;
    }

    private static async Task SendAsync(PokerConnection connection, object payload, CancellationToken cancellationToken)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
        try
        {
            await connection.SendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        try
        {
            if (connection.Socket.State == WebSocketState.Open)
            {
                await connection.Socket
                    .SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
        }
        finally
        {
            try
            {
                connection.SendLock.Release();
            }
            catch (ObjectDisposedException)
            {
            }
        }
    }

    public async Task BroadcastSnapshotAsync(PokerTableRoom room, CancellationToken cancellationToken)
    {
        if (!_connectionsByTable.TryGetValue(room.TableId, out ConcurrentDictionary<Guid, PokerConnection>? table))
        {
            return;
        }

        foreach (PokerConnection connection in table.Values.ToArray())
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            var snapshot = await room.GetSnapshotAsync(connection.PlayerId, cancellationToken).ConfigureAwait(false);
            await SendAsync(connection, snapshot, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task BroadcastAsync(Guid tableId, object payload, CancellationToken cancellationToken)
    {
        if (!_connectionsByTable.TryGetValue(tableId, out ConcurrentDictionary<Guid, PokerConnection>? table))
        {
            return;
        }

        foreach (PokerConnection connection in table.Values.ToArray())
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            await SendAsync(connection, payload, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task SendToPlayerAsync(Guid tableId, Guid playerId, object payload, CancellationToken cancellationToken)
    {
        if (!_connectionsByTable.TryGetValue(tableId, out ConcurrentDictionary<Guid, PokerConnection>? table)
            || !table.TryGetValue(playerId, out PokerConnection? connection))
        {
            return;
        }

        await SendAsync(connection, payload, cancellationToken).ConfigureAwait(false);
    }
}
