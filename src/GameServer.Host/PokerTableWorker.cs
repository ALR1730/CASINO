using Core.Contracts.V1;
using Core.Domain;
using Games.Poker.Application;
using Games.Poker.Domain;

namespace GameServer.Host;

internal sealed partial class PokerTableWorker : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromMilliseconds(500);
    private readonly PokerRoomManager _rooms;
    private readonly PokerConnectionRegistry _connections;
    private readonly ILogger<PokerTableWorker> _logger;
    private readonly TimeProvider _timeProvider;

    public PokerTableWorker(
        PokerRoomManager rooms,
        PokerConnectionRegistry connections,
        ILogger<PokerTableWorker> logger,
        TimeProvider timeProvider)
    {
        _rooms = rooms;
        _connections = connections;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SweepInterval, _timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            foreach (PokerTableRoom room in _rooms.Rooms)
            {
                Result<bool> timeoutResult = await room
                    .AdjustTimedOutTurnAsync(stoppingToken)
                    .ConfigureAwait(false);
                if (timeoutResult.IsFailure)
                {
                    LogRoomSweepFailure(_logger, room.TableId, timeoutResult.Error.Code, timeoutResult.Error.Message);
                    continue;
                }

                if (timeoutResult.Value)
                {
                    await _connections.BroadcastSnapshotAsync(room, stoppingToken).ConfigureAwait(false);
                    if (room.LastTimedOutHandResult is PokerHandResult result)
                    {
                        var handResultEvent = new PokerHandResultEvent(
                            room.TableId,
                            result.HandNumber,
                            result.EndReason == PokerHandEndReason.Fold ? "FOLD" : "SHOWDOWN",
                            result.Awards.Select(award => new PokerPotAwardDto(award.PlayerId, award.AmountChips, award.PotIndex)).ToArray(),
                            result.NetDeltas.Select(delta => new PokerNetDeltaDto(delta.PlayerId, delta.DeltaChips)).ToArray());
                        await _connections.BroadcastAsync(room.TableId, handResultEvent, stoppingToken).ConfigureAwait(false);
                    }
                }
                else
                {
                    _ = await room.FlushPendingSettlementAsync(stoppingToken).ConfigureAwait(false);
                }
            }
        }
    }

    [LoggerMessage(
        EventId = 2001,
        Level = LogLevel.Warning,
        Message = "No se pudo procesar el turno de la mesa {TableId}: {ErrorCode} - {ErrorMessage}.")]
    private static partial void LogRoomSweepFailure(
        ILogger logger,
        Guid tableId,
        string errorCode,
        string errorMessage);
}
