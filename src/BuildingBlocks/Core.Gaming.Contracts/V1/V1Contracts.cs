namespace Core.Contracts.V1;

public static class ContractConstants
{
    public const int MinimumLegalAgeYears = 18;
    public const int AccessTokenLifetimeMinutes = 15;
    public const long WelcomeBonusPlayChips = 10_000L;
    public const string RealtimeProtocolVersion = "1.0";
    public const int SpikeTargetP95LatencyMs = 100;
}

// --- SOBRE DE ERROR ESTÁNDAR (DX Champion) ---
public sealed record ApiErrorResponse(
    string Code,          // Ej: "UNDERAGE_NOT_ALLOWED", "INSUFFICIENT_FUNDS", "KYC_REQUIRED"
    string Message,
    Guid CorrelationId,
    IReadOnlyDictionary<string, string[]>? FieldErrors = null);

// --- 1. AUTH (POST /api/v1/auth/register | /login | /refresh) ---
public sealed record RegisterUserRequest(
    string Email,
    string Password,
    string DisplayName,
    DateOnly BirthDate,
    string CountryCode);

public sealed record LoginRequest(
    string Email,
    string Password);

public sealed record RefreshTokenRequest(
    string RefreshToken);

public sealed record AuthSessionResponse(
    Guid UserId,
    string DisplayName,
    string CountryCode,
    string KycStatus,
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    FeatureFlagsDto FeatureFlags);

public sealed record FeatureFlagsDto(
    bool SocialEnabled,
    bool FreerollsEnabled,
    bool RealMoneyEnabled);

// --- 2. BILLETERA (GET /api/v1/wallet/balances | /transactions) ---
public sealed record WalletBalancesResponse(
    Guid UserId,
    long PlayChipsAvailable,
    long PlayChipsInPlayEscrow,
    long PromoPrizeUsdCentsAvailable,
    long PromoPrizeUsdCentsPendingAudit,
    bool RealTokensEnabled);

public sealed record LedgerMovementItemDto(
    Guid TransactionId,
    string TransactionType,
    string CurrencyDomain,
    string Direction,
    long AmountMinorUnits,
    DateTimeOffset CreatedAtUtc);

public sealed record PagedWalletHistoryResponse(
    IReadOnlyList<LedgerMovementItemDto> Items,
    string? NextCursor);

// --- 3. GAMELIFT TIEMPO REAL (Spike Sprint 1 + Base Mesa Zero-Trust) ---
public sealed record CreateGameSessionTicketRequest(
    Guid TableId,
    string GameMode); // "SOCIAL_CASH" | "FREEROLL_SNG" | "SPIKE_ECHO"

public sealed record GameLiftConnectionResponse(
    string ProtocolVersion,
    string WebSocketEndpoint,
    string PlayerSessionId,
    Guid TableId,
    DateTimeOffset TicketExpiresAtUtc);

public sealed record SpikePingCommand(
    long SequenceNumber,
    long ClientTimestampUnixMs);

public sealed record SpikePongEvent(
    long SequenceNumber,
    long ClientTimestampUnixMs,
    long ServerTimestampUnixMs,
    int ActiveTablesInProcess);

public sealed record SeatSnapshotDto(
    int SeatIndex,
    Guid PlayerId,
    string DisplayName,
    long StackChips,
    long CurrentBetChips,
    string Status,      // "ACTIVE" | "FOLDED" | "ALL_IN" | "DISCONNECTED"
    bool HasHoleCards); // Nunca expone cartas ajenas (Zero-Trust)

public sealed record TableStateSnapshotEvent(
    Guid TableId,
    long HandNumber,
    string Phase,       // "WAITING" | "PRE_FLOP" | "FLOP" | "TURN" | "RIVER" | "SHOWDOWN"
    long MainPotChips,
    IReadOnlyList<string> CommunityCards,
    IReadOnlyList<string> LocalPlayerHoleCards, // Solo para el socket autenticado dueño
    int? ActiveSeatIndex,
    DateTimeOffset? TurnDeadlineUtc,
    IReadOnlyList<SeatSnapshotDto> Seats);

public sealed record PokerActionRequest(
    string? Type,
    string? ActionType,
    long AmountChips,
    Guid? IdempotencyKey,
    long? SequenceNumber,
    long? ClientTimestampUnixMs);

public sealed record PokerPotAwardDto(
    Guid PlayerId,
    long AmountChips,
    int PotIndex);

public sealed record PokerNetDeltaDto(
    Guid PlayerId,
    long DeltaChips);

public sealed record PokerHandResultEvent(
    Guid TableId,
    long HandNumber,
    string EndReason,   // "FOLD" | "SHOWDOWN"
    IReadOnlyList<PokerPotAwardDto> Awards,
    IReadOnlyList<PokerNetDeltaDto> NetDeltas);

public sealed record RealtimeErrorEvent(
    string Code,
    string Message,
    Guid? IdempotencyKey = null);
