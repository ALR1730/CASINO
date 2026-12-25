using Core.Domain;
using Core.Gaming.Contracts;
using Games.Poker.Domain;

namespace Games.Poker.Application;

public interface IPokerTableSession : IGameSession
{
    int MaxSeats { get; }
}

public interface IPokerDeckFactory
{
    Deck CreateShuffled();
}

public interface IPokerLedgerBridge
{
    Task<Result> BuyInAsync(
        Guid tableId,
        Guid playerId,
        long amountChips,
        string idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<Result> SettleHandAsync(
        Guid tableId,
        long handNumber,
        IReadOnlyDictionary<Guid, long> netDeltas,
        string idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<Result> CashOutAsync(
        Guid tableId,
        Guid playerId,
        long amountChips,
        string idempotencyKey,
        CancellationToken cancellationToken = default);
}

public static class PokerRoomErrorCodes
{
    public const string InvalidIdempotencyKey = "INVALID_IDEMPOTENCY_KEY";
    public const string SettlementPending = "SETTLEMENT_PENDING";
}

public sealed record PokerTableConfig(
    long SmallBlindChips,
    long BigBlindChips,
    int MaxSeats,
    long BuyInChips,
    TimeSpan TurnTimeout)
{
    public static PokerTableConfig Default { get; } = new(
        SmallBlindChips: 25,
        BigBlindChips: 50,
        MaxSeats: 9,
        BuyInChips: 1000,
        TurnTimeout: TimeSpan.FromSeconds(30));
}

public sealed record PokerRoomJoinOutcome(int SeatIndex, bool IsReconnect, bool StartedHand);

public sealed record PokerRoomActionOutcome(
    bool IsReplay,
    bool HandCompleted,
    bool SettlementPending,
    PokerHandResult? HandResult);
