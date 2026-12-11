using Core.Domain;

namespace Core.Gaming.Contracts;

public static class GameSessionModes
{
    public const string SpikeEcho = "SPIKE_ECHO";
    public const string SocialCash = "SOCIAL_CASH";
    public const string FreerollSitAndGo = "FREEROLL_SNG";

    public static bool IsSupported(string? gameMode) =>
        string.Equals(gameMode, SpikeEcho, StringComparison.Ordinal) ||
        string.Equals(gameMode, SocialCash, StringComparison.Ordinal) ||
        string.Equals(gameMode, FreerollSitAndGo, StringComparison.Ordinal);
}

public static class GameSessionErrorCodes
{
    public const string InvalidTableId = "INVALID_TABLE_ID";
    public const string InvalidPlayerId = "INVALID_PLAYER_ID";
    public const string InvalidGameMode = "INVALID_GAME_MODE";
    public const string TicketInvalid = "SESSION_TICKET_INVALID";
    public const string TicketExpired = "SESSION_TICKET_EXPIRED";
    public const string TicketAlreadyUsed = "SESSION_TICKET_REPLAYED";
}

public sealed record GameSessionTicketClaims(
    Guid SessionId,
    Guid PlayerId,
    Guid TableId,
    string GameMode,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset ExpiresAtUtc);

public sealed record IssuedGameSessionTicket(
    string PlayerSessionId,
    string WebSocketEndpoint,
    GameSessionTicketClaims Claims);

public interface IGameSessionTicketIssuer
{
    Result<IssuedGameSessionTicket> Issue(Guid playerId, Guid tableId, string gameMode);
}

public interface IGameSessionTicketVerifier
{
    Result<GameSessionTicketClaims> Verify(string? playerSessionId);
}
