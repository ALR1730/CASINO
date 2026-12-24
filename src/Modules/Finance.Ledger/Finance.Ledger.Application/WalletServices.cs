using Core.Contracts.V1;
using Core.Domain;
using Finance.Ledger.Domain;

namespace Finance.Ledger.Application;

public sealed class WelcomeWalletProvisioningService(
    ILedgerRepository ledgerRepository,
    TimeProvider timeProvider)
{
    public async Task<Result> ProvisionAsync(
        Guid userId,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return Result.Failure(
                new DomainError(LedgerErrorCodes.InvalidAccountOwner, "La billetera requiere un usuario válido."));
        }

        LedgerTransaction? existing = await ledgerRepository
            .FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            return Result.Success();
        }

        LedgerAccount? systemAccount = await ledgerRepository
            .FindSystemAccountAsync(LedgerAccountType.SystemChipIssuance, CurrencyDomain.PlayChips, cancellationToken)
            .ConfigureAwait(false);
        if (systemAccount is null)
        {
            return Result.Failure(
                new DomainError(LedgerErrorCodes.SystemAccountNotFound, "No existe la cuenta sistema de emisión de fichas."));
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        Result<LedgerAccount> userAccountResult = LedgerAccount.CreateUserAccount(
            userId, LedgerAccountType.UserAvailable, CurrencyDomain.PlayChips, nowUtc);
        if (userAccountResult.IsFailure)
        {
            return Result.Failure(userAccountResult.Error);
        }

        LedgerAccount userAccount = await ledgerRepository
            .EnsureUserAccountAsync(userAccountResult.Value, cancellationToken).ConfigureAwait(false);

        const long welcomeAmount = ContractConstants.WelcomeBonusPlayChips;
        Result systemDebit = systemAccount.ApplyEntry(EntryDirection.Debit, welcomeAmount);
        if (systemDebit.IsFailure)
        {
            return systemDebit;
        }

        Result userCredit = userAccount.ApplyEntry(EntryDirection.Credit, welcomeAmount);
        if (userCredit.IsFailure)
        {
            return userCredit;
        }

        JournalEntryDraft[] drafts =
        [
            new(systemAccount, EntryDirection.Debit, welcomeAmount),
            new(userAccount, EntryDirection.Credit, welcomeAmount)
        ];

        Result<LedgerTransaction> transactionResult = LedgerTransaction.Record(
            idempotencyKey,
            LedgerTransactionType.WelcomeBonusChips,
            CurrencyDomain.PlayChips,
            EntityId.NewUuidV7(),
            drafts,
            nowUtc,
            realMoneyEnabled: false,
            referenceId: userId);
        if (transactionResult.IsFailure)
        {
            return Result.Failure(transactionResult.Error);
        }

        await ledgerRepository
            .AppendTransactionAsync(transactionResult.Value, [systemAccount, userAccount], cancellationToken)
            .ConfigureAwait(false);
        return Result.Success();
    }
}

public sealed class WalletQueryService(ILedgerRepository ledgerRepository)
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 100;

    public async Task<WalletBalancesSnapshot> GetBalancesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<LedgerAccount> accounts = await ledgerRepository
            .ListUserAccountsAsync(userId, cancellationToken).ConfigureAwait(false);

        return new WalletBalancesSnapshot(
            userId,
            BalanceOf(accounts, LedgerAccountType.UserAvailable, CurrencyDomain.PlayChips),
            BalanceOf(accounts, LedgerAccountType.UserInPlayEscrow, CurrencyDomain.PlayChips),
            BalanceOf(accounts, LedgerAccountType.UserAvailable, CurrencyDomain.PromoPrizeUsd),
            BalanceOf(accounts, LedgerAccountType.UserBonus, CurrencyDomain.PromoPrizeUsd),
            RealTokensEnabled: false);
    }

    public async Task<WalletMovementPage> GetMovementsAsync(
        Guid userId,
        int? limit,
        Guid? beforeEntryId,
        CancellationToken cancellationToken = default)
    {
        int pageSize = limit.GetValueOrDefault(DefaultPageSize);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        return await ledgerRepository
            .ListUserMovementsAsync(userId, pageSize, beforeEntryId, cancellationToken)
            .ConfigureAwait(false);
    }

    private static long BalanceOf(
        IReadOnlyList<LedgerAccount> accounts,
        LedgerAccountType accountType,
        CurrencyDomain domain)
    {
        foreach (LedgerAccount account in accounts)
        {
            if (account.AccountType == accountType && account.Domain == domain)
            {
                return account.CachedBalance;
            }
        }

        return 0L;
    }
}
