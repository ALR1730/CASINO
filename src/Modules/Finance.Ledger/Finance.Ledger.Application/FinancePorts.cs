using Core.Domain;
using Finance.Ledger.Domain;

namespace Finance.Ledger.Application;

public interface ILedgerRepository
{
    Task<LedgerTransaction?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    Task<LedgerAccount?> FindSystemAccountAsync(
        LedgerAccountType accountType,
        CurrencyDomain domain,
        CancellationToken cancellationToken = default);

    Task<LedgerAccount?> FindUserAccountAsync(
        Guid ownerUserId,
        LedgerAccountType accountType,
        CurrencyDomain domain,
        CancellationToken cancellationToken = default);

    Task<LedgerAccount> EnsureUserAccountAsync(LedgerAccount account, CancellationToken cancellationToken = default);

    Task AppendTransactionAsync(
        LedgerTransaction transaction,
        IReadOnlyCollection<LedgerAccount> affectedAccounts,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LedgerAccount>> ListUserAccountsAsync(Guid ownerUserId, CancellationToken cancellationToken = default);

    Task<WalletMovementPage> ListUserMovementsAsync(
        Guid ownerUserId,
        int limit,
        Guid? beforeEntryId,
        CancellationToken cancellationToken = default);
}

public sealed record WalletMovement(
    Guid EntryId,
    Guid TransactionId,
    LedgerTransactionType TransactionType,
    CurrencyDomain CurrencyDomain,
    EntryDirection Direction,
    long AmountMinorUnits,
    DateTimeOffset CreatedAtUtc);

public sealed record WalletMovementPage(IReadOnlyList<WalletMovement> Items, Guid? NextCursor);

public sealed record WalletBalancesSnapshot(
    Guid UserId,
    long PlayChipsAvailable,
    long PlayChipsInPlayEscrow,
    long PromoPrizeUsdCentsAvailable,
    long PromoPrizeUsdCentsPendingAudit,
    bool RealTokensEnabled);

public interface IPaymentGateway
{
    Task<Result<string>> CreateCheckoutSessionAsync(
        Guid userId,
        string skuId,
        string idempotencyKey,
        CancellationToken cancellationToken = default);
}

public interface IPayoutProvider
{
    Task<Result<string>> QueuePrizeDisbursementAsync(
        Guid userId,
        long amountUsdCents,
        string idempotencyKey,
        CancellationToken cancellationToken = default);
}

public interface IWebhookIdempotencyStore
{
    Task<bool> TryMarkProcessedAsync(
        string provider,
        string idempotencyKey,
        string externalEventId,
        string payloadSha256,
        CancellationToken cancellationToken = default);
}
