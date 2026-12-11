using System.Text;
using Core.Domain;

namespace Core.Gaming.Contracts;

public sealed class HmacGameSessionTicketService : IGameSessionTicketIssuer, IGameSessionTicketVerifier
{
    private const int MinimumSigningKeyLength = 32;
    private static readonly TimeSpan DefaultTicketLifetime = TimeSpan.FromMinutes(2);

    private readonly byte[] _signingKeyBytes;
    private readonly string _webSocketEndpoint;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _ticketLifetime;

    public HmacGameSessionTicketService(
        string signingKey,
        string webSocketEndpoint,
        TimeProvider timeProvider,
        TimeSpan? ticketLifetime = null)
    {
        if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Length < MinimumSigningKeyLength)
        {
            throw new InvalidOperationException(
                $"GameLift:TicketSigningKey debe tener al menos {MinimumSigningKeyLength} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(webSocketEndpoint))
        {
            throw new InvalidOperationException("GameLift:WebSocketEndpoint es obligatorio.");
        }

        _signingKeyBytes = Encoding.UTF8.GetBytes(signingKey);
        _webSocketEndpoint = webSocketEndpoint.Trim();
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _ticketLifetime = ticketLifetime ?? DefaultTicketLifetime;
    }

    public Result<IssuedGameSessionTicket> Issue(Guid playerId, Guid tableId, string gameMode)
    {
        if (playerId == Guid.Empty)
        {
            return Result.Failure<IssuedGameSessionTicket>(
                new DomainError(GameSessionErrorCodes.InvalidPlayerId, "El identificador del jugador es obligatorio."));
        }

        if (tableId == Guid.Empty)
        {
            return Result.Failure<IssuedGameSessionTicket>(
                new DomainError(GameSessionErrorCodes.InvalidTableId, "El identificador de la mesa es obligatorio."));
        }

        if (!GameSessionModes.IsSupported(gameMode))
        {
            return Result.Failure<IssuedGameSessionTicket>(
                new DomainError(GameSessionErrorCodes.InvalidGameMode, "El modo de juego solicitado no es válido."));
        }

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        var claims = new GameSessionTicketClaims(
            EntityId.NewUuidV7(), playerId, tableId, gameMode, nowUtc, nowUtc.Add(_ticketLifetime));
        string ticket = HmacTicketWireCodec.Encode(claims, _signingKeyBytes);

        return Result.Success(new IssuedGameSessionTicket(ticket, _webSocketEndpoint, claims));
    }

    public Result<GameSessionTicketClaims> Verify(string? playerSessionId)
    {
        if (!HmacTicketWireCodec.TryDecode(playerSessionId, _signingKeyBytes, out GameSessionTicketClaims? claims) || claims is null)
        {
            return Result.Failure<GameSessionTicketClaims>(
                new DomainError(GameSessionErrorCodes.TicketInvalid, "El ticket de sesión no es válido."));
        }

        return _timeProvider.GetUtcNow() >= claims.ExpiresAtUtc
            ? Result.Failure<GameSessionTicketClaims>(
                new DomainError(GameSessionErrorCodes.TicketExpired, "El ticket de sesión ha expirado."))
            : Result.Success(claims);
    }
}
