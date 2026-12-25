using Core.Domain;
using Games.Poker.Application;

namespace GameServer.Host;

internal sealed class NoopPokerLedgerBridge : IPokerLedgerBridge
{
    public Task<Result> BuyInAsync(
        Guid tableId,
        Guid playerId,
        long amountChips,
        string idempotencyKey,
        CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());

    public Task<Result> SettleHandAsync(
        Guid tableId,
        long handNumber,
        IReadOnlyDictionary<Guid, long> netDeltas,
        string idempotencyKey,
        CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());

    public Task<Result> CashOutAsync(
        Guid tableId,
        Guid playerId,
        long amountChips,
        string idempotencyKey,
        CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
}
