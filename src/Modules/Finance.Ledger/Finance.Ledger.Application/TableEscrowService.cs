using Core.Domain;
using Finance.Ledger.Domain;

namespace Finance.Ledger.Application;

public static class TableEscrowErrorCodes
{
    public const string InvalidTableId = "INVALID_TABLE_ID";
    public const string InvalidEscrowAmount = "INVALID_ESCROW_AMOUNT";
    public const string InvalidSettlement = "INVALID_SETTLEMENT";
    public const string UnbalancedSettlement = "UNBALANCED_SETTLEMENT";
    public const string UserWalletNotFound = "USER_WALLET_NOT_FOUND";
    public const string InsufficientEscrow = "INSUFFICIENT_ESCROW_BALANCE";
    public const string InvalidHandNumber = "INVALID_HAND_NUMBER";
}

public sealed class TableEscrowService(ILedgerRepository ledgerRepository, TimeProvider timeProvider)
{
    public async Task<Result> BuyInAsync(
        Guid tableId,
        Guid playerId,
        long amountChips,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        Result validation = ValidateCommon(tableId, playerId, amountChips, idempotencyKey);
        if (validation.IsFailure)
        {
            return validation;
        }

        if (await FindExistingAsync(idempotencyKey, cancellationToken).ConfigureAwait(false) is not null)
        {
            return Result.Success();
        }

        LedgerAccount? available = await ledgerRepository
            .FindUserAccountAsync(playerId, LedgerAccountType.UserAvailable, CurrencyDomain.PlayChips, cancellationToken)
            .ConfigureAwait(false);
        if (available is null)
        {
            return Result.Failure(
                new DomainError(TableEscrowErrorCodes.UserWalletNotFound, "El jugador no tiene billetera de fichas disponible."));
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        LedgerAccount escrow = await EnsureEscrowAccountAsync(playerId, nowUtc, cancellationToken).ConfigureAwait(false);
        Result debit = available.ApplyEntry(EntryDirection.Debit, amountChips);
        if (debit.IsFailure)
        {
            return debit;
        }

        Result credit = escrow.ApplyEntry(EntryDirection.Credit, amountChips);
        if (credit.IsFailure)
        {
            return credit;
        }

        return await RecordAsync(
            idempotencyKey,
            LedgerTransactionType.TableBuyIn,
            tableId,
            nowUtc,
            [new JournalEntryDraft(available, EntryDirection.Debit, amountChips), new JournalEntryDraft(escrow, EntryDirection.Credit, amountChips)],
            [available, escrow],
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result> CashOutAsync(
        Guid tableId,
        Guid playerId,
        long amountChips,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        Result validation = ValidateCommon(tableId, playerId, amountChips, idempotencyKey);
        if (validation.IsFailure)
        {
            return validation;
        }

        if (await FindExistingAsync(idempotencyKey, cancellationToken).ConfigureAwait(false) is not null)
        {
            return Result.Success();
        }

        LedgerAccount? available = await ledgerRepository
            .FindUserAccountAsync(playerId, LedgerAccountType.UserAvailable, CurrencyDomain.PlayChips, cancellationToken)
            .ConfigureAwait(false);
        if (available is null)
        {
            return Result.Failure(
                new DomainError(TableEscrowErrorCodes.UserWalletNotFound, "El jugador no tiene billetera de fichas disponible."));
        }

        LedgerAccount? escrow = await ledgerRepository
            .FindUserAccountAsync(playerId, LedgerAccountType.UserInPlayEscrow, CurrencyDomain.PlayChips, cancellationToken)
            .ConfigureAwait(false);
        if (escrow is null)
        {
            return Result.Failure(
                new DomainError(TableEscrowErrorCodes.InsufficientEscrow, "El jugador no tiene saldo en escrow para retirar."));
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        Result debit = escrow.ApplyEntry(EntryDirection.Debit, amountChips);
        if (debit.IsFailure)
        {
            return Result.Failure(
                new DomainError(TableEscrowErrorCodes.InsufficientEscrow, "El saldo en escrow no cubre el cash-out solicitado."));
        }

        Result credit = available.ApplyEntry(EntryDirection.Credit, amountChips);
        if (credit.IsFailure)
        {
            return credit;
        }

        return await RecordAsync(
            idempotencyKey,
            LedgerTransactionType.TableCashOut,
            tableId,
            nowUtc,
            [new JournalEntryDraft(escrow, EntryDirection.Debit, amountChips), new JournalEntryDraft(available, EntryDirection.Credit, amountChips)],
            [escrow, available],
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result> SettleHandAsync(
        Guid tableId,
        long handNumber,
        IReadOnlyDictionary<Guid, long> netDeltas,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (tableId == Guid.Empty)
        {
            return Result.Failure(new DomainError(TableEscrowErrorCodes.InvalidTableId, "La mesa es obligatoria."));
        }

        if (handNumber <= 0)
        {
            return Result.Failure(new DomainError(TableEscrowErrorCodes.InvalidHandNumber, "El número de mano debe ser positivo."));
        }

        Result keyValidation = ValidateIdempotencyKey(idempotencyKey);
        if (keyValidation.IsFailure)
        {
            return keyValidation;
        }

        if (netDeltas is null || netDeltas.Count == 0)
        {
            return Result.Failure(new DomainError(TableEscrowErrorCodes.InvalidSettlement, "La liquidación no contiene jugadores."));
        }

        long total = 0;
        try
        {
            foreach ((Guid playerId, long delta) in netDeltas)
            {
                if (playerId == Guid.Empty || delta == long.MinValue)
                {
                    return Result.Failure(
                        new DomainError(TableEscrowErrorCodes.InvalidSettlement, "La liquidación contiene un jugador o monto inválido."));
                }

                total = checked(total + delta);
            }
        }
        catch (OverflowException)
        {
            return Result.Failure(new DomainError(TableEscrowErrorCodes.InvalidSettlement, "La liquidación desborda el rango permitido."));
        }

        if (total != 0)
        {
            return Result.Failure(
                new DomainError(TableEscrowErrorCodes.UnbalancedSettlement, "La suma neta de la liquidación debe ser cero."));
        }

        List<KeyValuePair<Guid, long>> nonZero = netDeltas.Where(pair => pair.Value != 0).ToList();
        if (nonZero.Count == 0)
        {
            return Result.Success();
        }

        if (await FindExistingAsync(idempotencyKey, cancellationToken).ConfigureAwait(false) is not null)
        {
            return Result.Success();
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        var drafts = new List<JournalEntryDraft>(nonZero.Count);
        var affectedAccounts = new List<LedgerAccount>(nonZero.Count);
        foreach ((Guid playerId, long delta) in nonZero)
        {
            LedgerAccount escrow = await EnsureEscrowAccountAsync(playerId, nowUtc, cancellationToken).ConfigureAwait(false);
            long amount = Math.Abs(delta);
            EntryDirection direction = delta > 0 ? EntryDirection.Credit : EntryDirection.Debit;
            Result applied = escrow.ApplyEntry(direction, amount);
            if (applied.IsFailure)
            {
                return Result.Failure(
                    new DomainError(TableEscrowErrorCodes.InsufficientEscrow, "El escrow de un jugador no cubre la liquidación de la mano."));
            }

            drafts.Add(new JournalEntryDraft(escrow, direction, amount));
            affectedAccounts.Add(escrow);
        }

        return await RecordAsync(
            idempotencyKey,
            LedgerTransactionType.HandSettlement,
            tableId,
            nowUtc,
            drafts,
            affectedAccounts,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<LedgerAccount> EnsureEscrowAccountAsync(
        Guid playerId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        LedgerAccount? existing = await ledgerRepository
            .FindUserAccountAsync(playerId, LedgerAccountType.UserInPlayEscrow, CurrencyDomain.PlayChips, cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        Result<LedgerAccount> created = LedgerAccount.CreateUserAccount(
            playerId, LedgerAccountType.UserInPlayEscrow, CurrencyDomain.PlayChips, nowUtc);
        if (created.IsFailure)
        {
            throw new InvalidOperationException($"No se pudo crear la cuenta escrow: {created.Error.Code}.");
        }

        return await ledgerRepository.EnsureUserAccountAsync(created.Value, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> RecordAsync(
        string idempotencyKey,
        LedgerTransactionType transactionType,
        Guid tableId,
        DateTimeOffset nowUtc,
        IReadOnlyCollection<JournalEntryDraft> drafts,
        IReadOnlyCollection<LedgerAccount> affectedAccounts,
        CancellationToken cancellationToken)
    {
        Result<LedgerTransaction> transaction = LedgerTransaction.Record(
            idempotencyKey,
            transactionType,
            CurrencyDomain.PlayChips,
            EntityId.NewUuidV7(),
            drafts,
            nowUtc,
            realMoneyEnabled: false,
            referenceId: tableId);
        if (transaction.IsFailure)
        {
            return Result.Failure(transaction.Error);
        }

        await ledgerRepository
            .AppendTransactionAsync(transaction.Value, affectedAccounts, cancellationToken)
            .ConfigureAwait(false);
        return Result.Success();
    }

    private async Task<LedgerTransaction?> FindExistingAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        await ledgerRepository.FindByIdempotencyKeyAsync(idempotencyKey.Trim(), cancellationToken).ConfigureAwait(false);

    private static Result ValidateCommon(Guid tableId, Guid playerId, long amountChips, string idempotencyKey)
    {
        if (tableId == Guid.Empty)
        {
            return Result.Failure(new DomainError(TableEscrowErrorCodes.InvalidTableId, "La mesa es obligatoria."));
        }

        if (playerId == Guid.Empty)
        {
            return Result.Failure(
                new DomainError(LedgerErrorCodes.InvalidAccountOwner, "El jugador es obligatorio."));
        }

        if (amountChips <= 0)
        {
            return Result.Failure(
                new DomainError(TableEscrowErrorCodes.InvalidEscrowAmount, "El monto de escrow debe ser mayor a cero."));
        }

        return ValidateIdempotencyKey(idempotencyKey);
    }

    private static Result ValidateIdempotencyKey(string idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Trim().Length > LedgerTransaction.MaxIdempotencyKeyLength)
        {
            return Result.Failure(
                new DomainError(LedgerErrorCodes.InvalidIdempotencyKey, "La clave de idempotencia es obligatoria y de máximo 128 caracteres."));
        }

        return Result.Success();
    }
}
