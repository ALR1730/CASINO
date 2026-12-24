using Core.Domain;
using Finance.Ledger.Application;
using Finance.Ledger.Domain;
using Identity.Kyc.Application;

namespace WebApi.Gateway.Composition;

internal sealed class InMemoryWelcomeWalletProvisionerAdapter(WelcomeWalletProvisioningService service)
    : IWelcomeWalletProvisioner
{
    public Task<Result> ProvisionAsync(Guid userId, string idempotencyKey, CancellationToken cancellationToken = default) =>
        service.ProvisionAsync(userId, idempotencyKey, cancellationToken);
}

internal sealed class InMemoryLedgerRepository : ILedgerRepository
{
    private static readonly Guid SystemChipIssuanceAccountId =
        Guid.Parse("01937800-0000-7000-8000-000000000001");

    private readonly object _gate = new();
    private readonly Dictionary<Guid, LedgerAccount> _accounts = new();
    private readonly Dictionary<string, LedgerTransaction> _transactionsByKey = new(StringComparer.Ordinal);
    private readonly List<StoredMovement> _movements = [];

    public InMemoryLedgerRepository()
    {
        LedgerAccount systemAccount = LedgerAccount.CreateSystemAccount(
            SystemChipIssuanceAccountId,
            LedgerAccountType.SystemChipIssuance,
            CurrencyDomain.PlayChips,
            allowNegative: true,
            DateTimeOffset.UtcNow).Value;
        _accounts[systemAccount.Id] = systemAccount;
    }

    public Task<LedgerTransaction?> FindByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _transactionsByKey.TryGetValue(idempotencyKey.Trim(), out LedgerTransaction? transaction);
            return Task.FromResult(transaction);
        }
    }

    public Task<LedgerAccount?> FindSystemAccountAsync(
        LedgerAccountType accountType,
        CurrencyDomain domain,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            LedgerAccount? account = _accounts.Values.FirstOrDefault(item =>
                item.OwnerUserId is null && item.AccountType == accountType && item.Domain == domain);
            return Task.FromResult(account is null ? null : CloneAccount(account));
        }
    }

    public Task<LedgerAccount?> FindUserAccountAsync(
        Guid ownerUserId,
        LedgerAccountType accountType,
        CurrencyDomain domain,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            LedgerAccount? account = _accounts.Values.FirstOrDefault(item =>
                item.OwnerUserId == ownerUserId && item.AccountType == accountType && item.Domain == domain);
            return Task.FromResult(account is null ? null : CloneAccount(account));
        }
    }

    public Task<LedgerAccount> EnsureUserAccountAsync(
        LedgerAccount account,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            LedgerAccount? existing = _accounts.Values.FirstOrDefault(item =>
                item.OwnerUserId == account.OwnerUserId &&
                item.AccountType == account.AccountType &&
                item.Domain == account.Domain);
            if (existing is not null)
            {
                return Task.FromResult(CloneAccount(existing));
            }

            LedgerAccount stored = CloneAccount(account);
            _accounts[stored.Id] = stored;
            InMemoryIdentityUnitOfWork.RegisterRollback(() =>
            {
                lock (_gate)
                {
                    _accounts.Remove(stored.Id);
                }
            });
            return Task.FromResult(CloneAccount(stored));
        }
    }

    public Task AppendTransactionAsync(
        LedgerTransaction transaction,
        IReadOnlyCollection<LedgerAccount> affectedAccounts,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_transactionsByKey.ContainsKey(transaction.IdempotencyKey))
            {
                return Task.CompletedTask;
            }

            var accountSnapshots = new Dictionary<Guid, LedgerAccount?>();
            foreach (LedgerAccount account in affectedAccounts)
            {
                accountSnapshots[account.Id] = _accounts.TryGetValue(account.Id, out LedgerAccount? existing)
                    ? CloneAccount(existing)
                    : null;
                _accounts[account.Id] = CloneAccount(account);
            }

            _transactionsByKey[transaction.IdempotencyKey] = transaction;
            var addedEntryIds = new HashSet<Guid>();
            foreach (LedgerEntry entry in transaction.Entries)
            {
                Guid? ownerUserId = _accounts.TryGetValue(entry.AccountId, out LedgerAccount? entryAccount)
                    ? entryAccount.OwnerUserId
                    : null;
                if (!ownerUserId.HasValue)
                {
                    continue;
                }

                addedEntryIds.Add(entry.Id);
                _movements.Add(new StoredMovement(
                    ownerUserId.Value,
                    new WalletMovement(
                        entry.Id,
                        entry.TransactionId,
                        transaction.TransactionType,
                        entry.AccountDomain,
                        entry.Direction,
                        entry.AmountMinorUnits,
                        entry.CreatedAtUtc)));
            }

            InMemoryIdentityUnitOfWork.RegisterRollback(() =>
            {
                lock (_gate)
                {
                    _transactionsByKey.Remove(transaction.IdempotencyKey);
                    foreach ((Guid accountId, LedgerAccount? snapshot) in accountSnapshots)
                    {
                        if (snapshot is null)
                        {
                            _accounts.Remove(accountId);
                        }
                        else
                        {
                            _accounts[accountId] = snapshot;
                        }
                    }

                    _movements.RemoveAll(item => addedEntryIds.Contains(item.Movement.EntryId));
                }
            });
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<LedgerAccount>> ListUserAccountsAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            IReadOnlyList<LedgerAccount> accounts = _accounts.Values
                .Where(account => account.OwnerUserId == ownerUserId)
                .OrderBy(account => account.CreatedAtUtc)
                .ThenBy(account => account.Id)
                .Select(CloneAccount)
                .ToList();
            return Task.FromResult(accounts);
        }
    }

    public Task<WalletMovementPage> ListUserMovementsAsync(
        Guid ownerUserId,
        int limit,
        Guid? beforeEntryId,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var ordered = _movements
                .Where(item => item.OwnerUserId == ownerUserId)
                .Select(item => item.Movement)
                .Reverse()
                .ToList();

            int startIndex = 0;
            if (beforeEntryId.HasValue)
            {
                int cursorIndex = ordered.FindIndex(item => item.EntryId == beforeEntryId.Value);
                if (cursorIndex < 0)
                {
                    return Task.FromResult(new WalletMovementPage([], null));
                }

                startIndex = cursorIndex + 1;
            }

            List<WalletMovement> page = ordered.Skip(startIndex).Take(limit + 1).ToList();
            bool hasMore = page.Count > limit;
            if (hasMore)
            {
                page.RemoveAt(page.Count - 1);
            }

            Guid? nextCursor = hasMore ? page[^1].EntryId : null;
            return Task.FromResult(new WalletMovementPage(page, nextCursor));
        }
    }

    private static LedgerAccount CloneAccount(LedgerAccount account) => LedgerAccount.Rehydrate(
        account.Id,
        account.OwnerUserId,
        account.AccountType,
        account.Domain,
        account.AllowNegative,
        account.CachedBalance,
        account.Version,
        account.CreatedAtUtc);

    private sealed record StoredMovement(Guid OwnerUserId, WalletMovement Movement);
}
