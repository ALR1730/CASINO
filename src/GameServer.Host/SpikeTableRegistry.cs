using System.Collections.Concurrent;
using Core.Gaming.Contracts;

namespace GameServer.Host;

public sealed class SpikeTableRegistry
{
    private readonly ConcurrentDictionary<Guid, byte> _redeemedSessionIds = new();
    private readonly ConcurrentDictionary<Guid, int> _activeConnectionsByTable = new();
    private readonly int _simulatedBackgroundTables;

    public SpikeTableRegistry(int simulatedBackgroundTables = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(simulatedBackgroundTables);
        _simulatedBackgroundTables = simulatedBackgroundTables;
    }

    public int ActiveTablesCount => _activeConnectionsByTable.Count + _simulatedBackgroundTables;

    public bool TryRedeemTicket(GameSessionTicketClaims claims)
    {
        ArgumentNullException.ThrowIfNull(claims);
        return _redeemedSessionIds.TryAdd(claims.SessionId, 0);
    }

    public IDisposable OpenSession(GameSessionTicketClaims claims)
    {
        ArgumentNullException.ThrowIfNull(claims);
        _activeConnectionsByTable.AddOrUpdate(claims.TableId, 1, static (_, current) => current + 1);
        return new SessionLease(this, claims.TableId);
    }

    private void ReleaseTable(Guid tableId)
    {
        while (_activeConnectionsByTable.TryGetValue(tableId, out int count))
        {
            if (count <= 1)
            {
                if (_activeConnectionsByTable.TryRemove(new KeyValuePair<Guid, int>(tableId, count)))
                {
                    return;
                }
            }
            else if (_activeConnectionsByTable.TryUpdate(tableId, count - 1, count))
            {
                return;
            }
        }
    }

    private sealed class SessionLease(SpikeTableRegistry registry, Guid tableId) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                registry.ReleaseTable(tableId);
            }
        }
    }
}
