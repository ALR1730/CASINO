using Core.Domain;
using Finance.Ledger.Domain;

namespace Finance.Ledger.Application;

public interface ILedgerRepository
{
    Task<LedgerTransaction?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    Task AppendTransactionAsync(LedgerTransaction transaction, CancellationToken cancellationToken = default);
}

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
