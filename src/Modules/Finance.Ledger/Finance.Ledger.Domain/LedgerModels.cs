using Core.Domain;

namespace Finance.Ledger.Domain;

public enum CurrencyDomain
{
    PlayChips = 0,
    PromoPrizeUsd = 1,
    RealTokens = 2
}

public enum LedgerAccountType
{
    UserAvailable = 0,
    UserInPlayEscrow = 1,
    UserWithdrawable = 2,
    UserBonus = 3,
    SystemChipIssuance = 4,
    MarketingPrizePool = 5,
    PlatformRevenue = 6
}

public enum EntryDirection
{
    Debit = 0,
    Credit = 1
}

public enum LedgerTransactionType
{
    WelcomeBonusChips = 0,
    SocialChipPurchase = 1,
    TableBuyIn = 2,
    TableCashOut = 3,
    HandSettlement = 4,
    FreerollPrizeAward = 5,
    FreerollPrizeDisbursement = 6,
    EscrowRecovery = 7
}

public static class LedgerErrorCodes
{
    public const string InvalidAccountOwner = "INVALID_ACCOUNT_OWNER";
    public const string NegativeBalanceNotAllowed = "NEGATIVE_BALANCE_NOT_ALLOWED";
    public const string UnbalancedTransaction = "UNBALANCED_TRANSACTION";
    public const string InvalidEntryAmount = "INVALID_ENTRY_AMOUNT";
    public const string CurrencyDomainMismatch = "CURRENCY_DOMAIN_MISMATCH";
    public const string RealTokensDisabled = "REAL_TOKENS_DISABLED";
    public const string PeerToPeerTransferForbidden = "P2P_TRANSFER_FORBIDDEN";
    public const string InvalidIdempotencyKey = "INVALID_IDEMPOTENCY_KEY";
    public const string InvalidCorrelationId = "INVALID_CORRELATION_ID";
    public const string InsufficientEntries = "INSUFFICIENT_ENTRIES";
    public const string SystemAccountNotFound = "SYSTEM_ACCOUNT_NOT_FOUND";
}

public sealed class LedgerAccount : Entity<Guid>
{
    private const long MinimumPositiveAmount = 1L;
    private const long ZeroBalance = 0L;
    private const long VersionStep = 1L;

    private LedgerAccount(
        Guid id,
        Guid? ownerUserId,
        LedgerAccountType accountType,
        CurrencyDomain domain,
        bool allowNegative,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        OwnerUserId = ownerUserId;
        AccountType = accountType;
        Domain = domain;
        AllowNegative = allowNegative;
        CachedBalance = ZeroBalance;
        Version = ZeroBalance;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid? OwnerUserId { get; }

    public LedgerAccountType AccountType { get; }

    public CurrencyDomain Domain { get; }

    public bool AllowNegative { get; }

    public long CachedBalance { get; private set; }

    public long Version { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; }

    public bool IsSystemAccount => OwnerUserId is null;

    public static Result<LedgerAccount> CreateUserAccount(
        Guid ownerUserId,
        LedgerAccountType accountType,
        CurrencyDomain domain,
        DateTimeOffset createdAtUtc)
    {
        if (ownerUserId == Guid.Empty || IsSystemAccountType(accountType))
        {
            return Result.Failure<LedgerAccount>(
                new DomainError(LedgerErrorCodes.InvalidAccountOwner, "Una cuenta de usuario exige propietario válido y tipo de cuenta de usuario."));
        }

        return Result.Success(
            new LedgerAccount(
                EntityId.NewUuidV7(),
                ownerUserId,
                accountType,
                domain,
                allowNegative: false,
                createdAtUtc));
    }

    public static Result<LedgerAccount> CreateSystemAccount(
        Guid accountId,
        LedgerAccountType accountType,
        CurrencyDomain domain,
        bool allowNegative,
        DateTimeOffset createdAtUtc)
    {
        if (accountId == Guid.Empty || !IsSystemAccountType(accountType))
        {
            return Result.Failure<LedgerAccount>(
                new DomainError(LedgerErrorCodes.InvalidAccountOwner, "Una cuenta de sistema no admite propietario de usuario."));
        }

        return Result.Success(
            new LedgerAccount(
                accountId,
                ownerUserId: null,
                accountType,
                domain,
                allowNegative,
                createdAtUtc));
    }

    public Result ApplyEntry(EntryDirection direction, long amountMinorUnits)
    {
        if (amountMinorUnits < MinimumPositiveAmount)
        {
            return Result.Failure(
                new DomainError(LedgerErrorCodes.InvalidEntryAmount, "El monto del asiento debe ser estrictamente positivo."));
        }

        long signedDelta = direction == EntryDirection.Credit ? amountMinorUnits : -amountMinorUnits;
        long projectedBalance = checked(CachedBalance + signedDelta);
        if (!AllowNegative && projectedBalance < ZeroBalance)
        {
            return Result.Failure(
                new DomainError(LedgerErrorCodes.NegativeBalanceNotAllowed, "La cuenta no permite saldo negativo."));
        }

        CachedBalance = projectedBalance;
        Version = checked(Version + VersionStep);
        return Result.Success();
    }

    public static LedgerAccount Rehydrate(
        Guid id,
        Guid? ownerUserId,
        LedgerAccountType accountType,
        CurrencyDomain domain,
        bool allowNegative,
        long cachedBalance,
        long version,
        DateTimeOffset createdAtUtc) =>
        new(id, ownerUserId, accountType, domain, allowNegative, createdAtUtc)
        {
            CachedBalance = cachedBalance,
            Version = version
        };

    internal static bool IsSystemAccountType(LedgerAccountType accountType) =>
        accountType is LedgerAccountType.SystemChipIssuance
            or LedgerAccountType.MarketingPrizePool
            or LedgerAccountType.PlatformRevenue;
}

public sealed record JournalEntryDraft(
    LedgerAccount Account,
    EntryDirection Direction,
    long AmountMinorUnits);

public sealed record LedgerEntry(
    Guid Id,
    Guid TransactionId,
    Guid AccountId,
    CurrencyDomain AccountDomain,
    EntryDirection Direction,
    long AmountMinorUnits,
    DateTimeOffset CreatedAtUtc);

public sealed class LedgerTransaction : AggregateRoot<Guid>
{
    public const int MaxIdempotencyKeyLength = 128;
    public const int MinimumEntriesCount = 2;
    private const int MaxDirectNonEscrowUsersInPlayChips = 1;

    private LedgerTransaction(
        Guid id,
        string idempotencyKey,
        LedgerTransactionType transactionType,
        CurrencyDomain domain,
        Guid? referenceId,
        Guid correlationId,
        DateTimeOffset createdAtUtc,
        IReadOnlyList<LedgerEntry> entries)
        : base(id)
    {
        IdempotencyKey = idempotencyKey;
        TransactionType = transactionType;
        Domain = domain;
        ReferenceId = referenceId;
        CorrelationId = correlationId;
        CreatedAtUtc = createdAtUtc;
        Entries = entries;
    }

    public string IdempotencyKey { get; }

    public LedgerTransactionType TransactionType { get; }

    public CurrencyDomain Domain { get; }

    public Guid? ReferenceId { get; }

    public Guid CorrelationId { get; }

    public DateTimeOffset CreatedAtUtc { get; }

    public IReadOnlyList<LedgerEntry> Entries { get; }

    public static Result<LedgerTransaction> Record(
        string idempotencyKey,
        LedgerTransactionType transactionType,
        CurrencyDomain domain,
        Guid correlationId,
        IReadOnlyCollection<JournalEntryDraft> drafts,
        DateTimeOffset createdAtUtc,
        bool realMoneyEnabled = false,
        Guid? referenceId = null)
    {
        Result headerValidation = ValidateHeader(idempotencyKey, domain, correlationId, drafts, realMoneyEnabled);
        if (headerValidation.IsFailure)
        {
            return Result.Failure<LedgerTransaction>(headerValidation.Error);
        }

        Result draftsValidation = ValidateDraftsAndInvariants(domain, drafts);
        if (draftsValidation.IsFailure)
        {
            return Result.Failure<LedgerTransaction>(draftsValidation.Error);
        }

        Guid transactionId = EntityId.NewUuidV7();
        var entries = new List<LedgerEntry>(drafts.Count);
        foreach (JournalEntryDraft draft in drafts)
        {
            entries.Add(new LedgerEntry(
                EntityId.NewUuidV7(),
                transactionId,
                draft.Account.Id,
                draft.Account.Domain,
                draft.Direction,
                draft.AmountMinorUnits,
                createdAtUtc));
        }

        return Result.Success(
            new LedgerTransaction(
                transactionId,
                idempotencyKey.Trim(),
                transactionType,
                domain,
                referenceId,
                correlationId,
                createdAtUtc,
                entries.AsReadOnly()));
    }

    public static LedgerTransaction Rehydrate(
        Guid id,
        string idempotencyKey,
        LedgerTransactionType transactionType,
        CurrencyDomain domain,
        Guid? referenceId,
        Guid correlationId,
        DateTimeOffset createdAtUtc,
        IReadOnlyList<LedgerEntry> entries) =>
        new(id, idempotencyKey, transactionType, domain, referenceId, correlationId, createdAtUtc, entries);

    private static Result ValidateHeader(
        string? idempotencyKey,
        CurrencyDomain domain,
        Guid correlationId,
        IReadOnlyCollection<JournalEntryDraft>? drafts,
        bool realMoneyEnabled)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Trim().Length > MaxIdempotencyKeyLength)
        {
            return Result.Failure(
                new DomainError(LedgerErrorCodes.InvalidIdempotencyKey, "La clave de idempotencia es obligatoria y de máximo 128 caracteres."));
        }

        if (correlationId == Guid.Empty)
        {
            return Result.Failure(
                new DomainError(LedgerErrorCodes.InvalidCorrelationId, "El CorrelationId es obligatorio."));
        }

        if (domain == CurrencyDomain.RealTokens && !realMoneyEnabled)
        {
            return Result.Failure(
                new DomainError(LedgerErrorCodes.RealTokensDisabled, "El dominio REAL_TOKENS está deshabilitado en Fase 1."));
        }

        if (drafts is null || drafts.Count < MinimumEntriesCount)
        {
            return Result.Failure(
                new DomainError(LedgerErrorCodes.InsufficientEntries, "Todo asiento de doble partida requiere al menos dos líneas."));
        }

        return Result.Success();
    }

    private static Result ValidateDraftsAndInvariants(
        CurrencyDomain domain,
        IReadOnlyCollection<JournalEntryDraft> drafts)
    {
        long totalDebits = 0L;
        long totalCredits = 0L;
        var nonEscrowUsers = new HashSet<Guid>();

        foreach (JournalEntryDraft draft in drafts)
        {
            if (draft?.Account is null || draft.AmountMinorUnits <= 0L)
            {
                return Result.Failure(
                    new DomainError(LedgerErrorCodes.InvalidEntryAmount, "Toda línea contable debe tener cuenta válida y monto positivo."));
            }

            if (draft.Account.Domain != domain)
            {
                return Result.Failure(
                    new DomainError(LedgerErrorCodes.CurrencyDomainMismatch, "No se permite mezclar dominios monetarios en una misma transacción."));
            }

            TrackNonEscrowUser(draft.Account, nonEscrowUsers);

            if (draft.Direction == EntryDirection.Debit)
            {
                totalDebits = checked(totalDebits + draft.AmountMinorUnits);
            }
            else
            {
                totalCredits = checked(totalCredits + draft.AmountMinorUnits);
            }
        }

        if (domain == CurrencyDomain.PlayChips && nonEscrowUsers.Count > MaxDirectNonEscrowUsersInPlayChips)
        {
            return Result.Failure(
                new DomainError(LedgerErrorCodes.PeerToPeerTransferForbidden, "Las transferencias P2P directas de PLAY_CHIPS entre usuarios están prohibidas."));
        }

        if (totalDebits == 0L || totalDebits != totalCredits)
        {
            return Result.Failure(
                new DomainError(LedgerErrorCodes.UnbalancedTransaction, "La suma de débitos debe coincidir exactamente con la suma de créditos."));
        }

        return Result.Success();
    }

    private static void TrackNonEscrowUser(LedgerAccount account, HashSet<Guid> nonEscrowUsers)
    {
        if (account.OwnerUserId is Guid userId && account.AccountType != LedgerAccountType.UserInPlayEscrow)
        {
            nonEscrowUsers.Add(userId);
        }
    }
}
