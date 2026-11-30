using Core.Domain;

namespace Core.Gaming.Contracts;

public interface ISecureRng
{
    int NextInt(int minInclusive, int maxExclusive);
}

public sealed record PlayerAction(
    Guid PlayerId,
    string ActionType,
    long AmountChips,
    Guid IdempotencyKey,
    DateTimeOffset SubmittedAtUtc);

public sealed record MatchResult(
    Guid MatchId,
    IReadOnlyDictionary<Guid, long> NetChipDeltas,
    DateTimeOffset CompletedAtUtc);

public interface IGameSession
{
    Guid SessionId { get; }

    string GameKey { get; }
}

public interface IGameEngine
{
    string GameKey { get; }

    Result<IGameSession> CreateSession(Guid sessionId);
}
