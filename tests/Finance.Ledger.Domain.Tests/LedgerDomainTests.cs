using Core.Domain;
using Xunit;

namespace Finance.Ledger.Domain.Tests;

public sealed class LedgerDomainTests
{
    private const long WelcomeBonusChipsAmount = 10_000L;
    private const long BuyInChipsAmount = 2_000L;
    private const long PotChipsAmount = 1_000L;
    private const long WinnerPayoutChipsAmount = 950L;
    private const long RakeChipsAmount = 50L;
    private const long MismatchedCreditAmount = 9_500L;
    private const long OverdraftDelta = 1L;
    private const long ZeroAmount = 0L;
    private const long NegativeAmount = -100L;
    private const long InitialVersion = 0L;
    private const long FirstVersion = 1L;
    private const long SecondVersion = 2L;
    private const long ThirdVersion = 3L;
    private const int SingleCharDelta = 1;
    private const int ReferenceYear = 2026;
    private const int ReferenceMonth = 5;
    private const int ReferenceDay = 15;

    private static readonly DateTimeOffset ReferenceUtcNow =
        new(ReferenceYear, ReferenceMonth, ReferenceDay, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(LedgerAccountType.UserAvailable)]
    [InlineData(LedgerAccountType.UserInPlayEscrow)]
    [InlineData(LedgerAccountType.UserWithdrawable)]
    [InlineData(LedgerAccountType.UserBonus)]
    public void CreateUserAccount_WithValidUserAccountType_CreatesNonNegativeUserAccount(LedgerAccountType accountType)
    {
        Guid ownerUserId = EntityId.NewUuidV7();

        Result<LedgerAccount> result = LedgerAccount.CreateUserAccount(
            ownerUserId,
            accountType,
            CurrencyDomain.PlayChips,
            ReferenceUtcNow);

        Assert.True(result.IsSuccess);
        LedgerAccount account = result.Value;
        Assert.True(EntityId.IsValidUuidV7(account.Id));
        Assert.Equal(ownerUserId, account.OwnerUserId);
        Assert.False(account.IsSystemAccount);
        Assert.Equal(accountType, account.AccountType);
        Assert.Equal(CurrencyDomain.PlayChips, account.Domain);
        Assert.False(account.AllowNegative);
        Assert.Equal(ZeroAmount, account.CachedBalance);
        Assert.Equal(InitialVersion, account.Version);
        Assert.Equal(ReferenceUtcNow, account.CreatedAtUtc);
    }

    [Theory]
    [InlineData(LedgerAccountType.SystemChipIssuance)]
    [InlineData(LedgerAccountType.MarketingPrizePool)]
    [InlineData(LedgerAccountType.PlatformRevenue)]
    public void CreateUserAccount_WithSystemAccountType_ReturnsInvalidAccountOwner(LedgerAccountType systemAccountType)
    {
        Guid ownerUserId = EntityId.NewUuidV7();

        Result<LedgerAccount> result = LedgerAccount.CreateUserAccount(
            ownerUserId,
            systemAccountType,
            CurrencyDomain.PlayChips,
            ReferenceUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(LedgerErrorCodes.InvalidAccountOwner, result.Error.Code);
    }

    [Fact]
    public void CreateUserAccount_WithEmptyOwnerUserId_ReturnsInvalidAccountOwner()
    {
        Result<LedgerAccount> result = LedgerAccount.CreateUserAccount(
            Guid.Empty,
            LedgerAccountType.UserAvailable,
            CurrencyDomain.PlayChips,
            ReferenceUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(LedgerErrorCodes.InvalidAccountOwner, result.Error.Code);
    }

    [Theory]
    [InlineData(LedgerAccountType.SystemChipIssuance, true)]
    [InlineData(LedgerAccountType.MarketingPrizePool, false)]
    [InlineData(LedgerAccountType.PlatformRevenue, false)]
    public void CreateSystemAccount_WithValidSystemAccountType_CreatesOwnerlessAccount(
        LedgerAccountType systemAccountType,
        bool allowNegative)
    {
        Guid accountId = EntityId.NewUuidV7();

        Result<LedgerAccount> result = LedgerAccount.CreateSystemAccount(
            accountId,
            systemAccountType,
            CurrencyDomain.PlayChips,
            allowNegative,
            ReferenceUtcNow);

        Assert.True(result.IsSuccess);
        LedgerAccount account = result.Value;
        Assert.Equal(accountId, account.Id);
        Assert.Null(account.OwnerUserId);
        Assert.True(account.IsSystemAccount);
        Assert.Equal(systemAccountType, account.AccountType);
        Assert.Equal(allowNegative, account.AllowNegative);
        Assert.Equal(ZeroAmount, account.CachedBalance);
        Assert.Equal(InitialVersion, account.Version);
    }

    [Theory]
    [InlineData(LedgerAccountType.UserAvailable)]
    [InlineData(LedgerAccountType.UserInPlayEscrow)]
    [InlineData(LedgerAccountType.UserWithdrawable)]
    [InlineData(LedgerAccountType.UserBonus)]
    public void CreateSystemAccount_WithUserAccountType_ReturnsInvalidAccountOwner(LedgerAccountType userAccountType)
    {
        Guid accountId = EntityId.NewUuidV7();

        Result<LedgerAccount> result = LedgerAccount.CreateSystemAccount(
            accountId,
            userAccountType,
            CurrencyDomain.PlayChips,
            allowNegative: false,
            ReferenceUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(LedgerErrorCodes.InvalidAccountOwner, result.Error.Code);
    }

    [Theory]
    [InlineData(ZeroAmount)]
    [InlineData(NegativeAmount)]
    [InlineData(long.MinValue)]
    public void ApplyEntry_WhenAmountIsZeroOrNegative_ReturnsInvalidEntryAmountWithoutMutatingAccount(long invalidAmount)
    {
        LedgerAccount account = CreateValidUserAccount(EntityId.NewUuidV7(), LedgerAccountType.UserAvailable, CurrencyDomain.PlayChips);

        Result result = account.ApplyEntry(EntryDirection.Credit, invalidAmount);

        Assert.True(result.IsFailure);
        Assert.Equal(LedgerErrorCodes.InvalidEntryAmount, result.Error.Code);
        Assert.Equal(ZeroAmount, account.CachedBalance);
        Assert.Equal(InitialVersion, account.Version);
    }

    [Fact]
    public void ApplyEntry_WhenAllowNegativeIsFalse_BlocksNegativeBalanceAndIncrementsVersionOnValidEntries()
    {
        LedgerAccount userAccount = CreateValidUserAccount(EntityId.NewUuidV7(), LedgerAccountType.UserAvailable, CurrencyDomain.PlayChips);

        Result overdraftFromZero = userAccount.ApplyEntry(EntryDirection.Debit, BuyInChipsAmount);
        Assert.True(overdraftFromZero.IsFailure);
        Assert.Equal(LedgerErrorCodes.NegativeBalanceNotAllowed, overdraftFromZero.Error.Code);
        Assert.Equal(ZeroAmount, userAccount.CachedBalance);
        Assert.Equal(InitialVersion, userAccount.Version);

        Result creditResult = userAccount.ApplyEntry(EntryDirection.Credit, WelcomeBonusChipsAmount);
        Assert.True(creditResult.IsSuccess);
        Assert.Equal(WelcomeBonusChipsAmount, userAccount.CachedBalance);
        Assert.Equal(FirstVersion, userAccount.Version);

        Result overdraftByOne = userAccount.ApplyEntry(EntryDirection.Debit, WelcomeBonusChipsAmount + OverdraftDelta);
        Assert.True(overdraftByOne.IsFailure);
        Assert.Equal(LedgerErrorCodes.NegativeBalanceNotAllowed, overdraftByOne.Error.Code);
        Assert.Equal(WelcomeBonusChipsAmount, userAccount.CachedBalance);
        Assert.Equal(FirstVersion, userAccount.Version);

        Result exactDrainResult = userAccount.ApplyEntry(EntryDirection.Debit, WelcomeBonusChipsAmount);
        Assert.True(exactDrainResult.IsSuccess);
        Assert.Equal(ZeroAmount, userAccount.CachedBalance);
        Assert.Equal(SecondVersion, userAccount.Version);
    }

    [Fact]
    public void ApplyEntry_WhenAllowNegativeIsTrueOnSystemIssuanceAccount_AllowsNegativeBalanceAndIncrementsVersion()
    {
        LedgerAccount issuanceAccount = CreateValidSystemAccount(
            LedgerAccountType.SystemChipIssuance,
            CurrencyDomain.PlayChips,
            allowNegative: true);

        Result firstDebit = issuanceAccount.ApplyEntry(EntryDirection.Debit, WelcomeBonusChipsAmount);
        Result secondDebit = issuanceAccount.ApplyEntry(EntryDirection.Debit, BuyInChipsAmount);
        Result partialCredit = issuanceAccount.ApplyEntry(EntryDirection.Credit, BuyInChipsAmount);

        Assert.True(firstDebit.IsSuccess);
        Assert.True(secondDebit.IsSuccess);
        Assert.True(partialCredit.IsSuccess);
        Assert.Equal(-WelcomeBonusChipsAmount, issuanceAccount.CachedBalance);
        Assert.Equal(ThirdVersion, issuanceAccount.Version);
    }

    [Fact]
    public void Record_WhenBalancedWelcomeBonusTransaction_CreatesUuidV7AndImmutableEntries()
    {
        LedgerAccount issuanceAccount = CreateValidSystemAccount(
            LedgerAccountType.SystemChipIssuance,
            CurrencyDomain.PlayChips,
            allowNegative: true);
        LedgerAccount userAccount = CreateValidUserAccount(
            EntityId.NewUuidV7(),
            LedgerAccountType.UserAvailable,
            CurrencyDomain.PlayChips);
        Guid correlationId = EntityId.NewUuidV7();

        JournalEntryDraft[] drafts =
        [
            new JournalEntryDraft(issuanceAccount, EntryDirection.Debit, WelcomeBonusChipsAmount),
            new JournalEntryDraft(userAccount, EntryDirection.Credit, WelcomeBonusChipsAmount)
        ];

        Result<LedgerTransaction> result = LedgerTransaction.Record(
            "welcome-bonus-user-001",
            LedgerTransactionType.WelcomeBonusChips,
            CurrencyDomain.PlayChips,
            correlationId,
            drafts,
            ReferenceUtcNow);

        Assert.True(result.IsSuccess);
        LedgerTransaction transaction = result.Value;
        Assert.True(EntityId.IsValidUuidV7(transaction.Id));
        Assert.Equal(LedgerTransaction.MinimumEntriesCount, transaction.Entries.Count);
        Assert.Equal(correlationId, transaction.CorrelationId);
        Assert.Equal(CurrencyDomain.PlayChips, transaction.Domain);
        Assert.All(transaction.Entries, entry =>
        {
            Assert.True(EntityId.IsValidUuidV7(entry.Id));
            Assert.Equal(transaction.Id, entry.TransactionId);
            Assert.Equal(CurrencyDomain.PlayChips, entry.AccountDomain);
            Assert.Equal(ReferenceUtcNow, entry.CreatedAtUtc);
        });

        ICollection<LedgerEntry> mutableView = Assert.IsAssignableFrom<ICollection<LedgerEntry>>(transaction.Entries);
        Assert.True(mutableView.IsReadOnly);
        Assert.ThrowsAny<NotSupportedException>(() => mutableView.Clear());
    }

    [Fact]
    public void Record_WithFewerThanMinimumEntries_ReturnsInsufficientEntries()
    {
        LedgerAccount issuanceAccount = CreateValidSystemAccount(
            LedgerAccountType.SystemChipIssuance,
            CurrencyDomain.PlayChips,
            allowNegative: true);
        Guid correlationId = EntityId.NewUuidV7();

        JournalEntryDraft[] emptyDrafts = [];
        JournalEntryDraft[] singleDraft =
        [
            new JournalEntryDraft(issuanceAccount, EntryDirection.Debit, WelcomeBonusChipsAmount)
        ];

        Result<LedgerTransaction> emptyResult = LedgerTransaction.Record(
            "idem-empty",
            LedgerTransactionType.WelcomeBonusChips,
            CurrencyDomain.PlayChips,
            correlationId,
            emptyDrafts,
            ReferenceUtcNow);

        Result<LedgerTransaction> singleResult = LedgerTransaction.Record(
            "idem-single",
            LedgerTransactionType.WelcomeBonusChips,
            CurrencyDomain.PlayChips,
            correlationId,
            singleDraft,
            ReferenceUtcNow);

        Assert.True(emptyResult.IsFailure);
        Assert.Equal(LedgerErrorCodes.InsufficientEntries, emptyResult.Error.Code);
        Assert.True(singleResult.IsFailure);
        Assert.Equal(LedgerErrorCodes.InsufficientEntries, singleResult.Error.Code);
    }

    [Theory]
    [InlineData(ZeroAmount)]
    [InlineData(NegativeAmount)]
    public void Record_WithZeroOrNegativeDraftAmount_ReturnsInvalidEntryAmount(long invalidAmount)
    {
        LedgerAccount issuanceAccount = CreateValidSystemAccount(
            LedgerAccountType.SystemChipIssuance,
            CurrencyDomain.PlayChips,
            allowNegative: true);
        LedgerAccount userAccount = CreateValidUserAccount(
            EntityId.NewUuidV7(),
            LedgerAccountType.UserAvailable,
            CurrencyDomain.PlayChips);

        JournalEntryDraft[] drafts =
        [
            new JournalEntryDraft(issuanceAccount, EntryDirection.Debit, invalidAmount),
            new JournalEntryDraft(userAccount, EntryDirection.Credit, invalidAmount)
        ];

        Result<LedgerTransaction> result = LedgerTransaction.Record(
            "idem-invalid-amount",
            LedgerTransactionType.WelcomeBonusChips,
            CurrencyDomain.PlayChips,
            EntityId.NewUuidV7(),
            drafts,
            ReferenceUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(LedgerErrorCodes.InvalidEntryAmount, result.Error.Code);
    }

    [Fact]
    public void Record_IdempotencyKeyValidation_RejectsEmptyOrOverflowAndAcceptsMaxLength()
    {
        LedgerAccount issuanceAccount = CreateValidSystemAccount(
            LedgerAccountType.SystemChipIssuance,
            CurrencyDomain.PlayChips,
            allowNegative: true);
        LedgerAccount userAccount = CreateValidUserAccount(
            EntityId.NewUuidV7(),
            LedgerAccountType.UserAvailable,
            CurrencyDomain.PlayChips);

        JournalEntryDraft[] drafts =
        [
            new JournalEntryDraft(issuanceAccount, EntryDirection.Debit, WelcomeBonusChipsAmount),
            new JournalEntryDraft(userAccount, EntryDirection.Credit, WelcomeBonusChipsAmount)
        ];

        string exactMaxKey = new('k', LedgerTransaction.MaxIdempotencyKeyLength);
        string overflowKey = new('k', LedgerTransaction.MaxIdempotencyKeyLength + SingleCharDelta);
        string?[] invalidKeys = [null, string.Empty, "   ", overflowKey];

        foreach (string? invalidKey in invalidKeys)
        {
            Result<LedgerTransaction> invalidResult = LedgerTransaction.Record(
                invalidKey!,
                LedgerTransactionType.WelcomeBonusChips,
                CurrencyDomain.PlayChips,
                EntityId.NewUuidV7(),
                drafts,
                ReferenceUtcNow);

            Assert.True(invalidResult.IsFailure);
            Assert.Equal(LedgerErrorCodes.InvalidIdempotencyKey, invalidResult.Error.Code);
        }

        Result<LedgerTransaction> maxKeyResult = LedgerTransaction.Record(
            exactMaxKey,
            LedgerTransactionType.WelcomeBonusChips,
            CurrencyDomain.PlayChips,
            EntityId.NewUuidV7(),
            drafts,
            ReferenceUtcNow);

        Assert.True(maxKeyResult.IsSuccess);
    }

    [Fact]
    public void Record_WithEmptyCorrelationId_ReturnsInvalidCorrelationId()
    {
        LedgerAccount issuanceAccount = CreateValidSystemAccount(
            LedgerAccountType.SystemChipIssuance,
            CurrencyDomain.PlayChips,
            allowNegative: true);
        LedgerAccount userAccount = CreateValidUserAccount(
            EntityId.NewUuidV7(),
            LedgerAccountType.UserAvailable,
            CurrencyDomain.PlayChips);

        JournalEntryDraft[] drafts =
        [
            new JournalEntryDraft(issuanceAccount, EntryDirection.Debit, WelcomeBonusChipsAmount),
            new JournalEntryDraft(userAccount, EntryDirection.Credit, WelcomeBonusChipsAmount)
        ];

        Result<LedgerTransaction> result = LedgerTransaction.Record(
            "idem-empty-correlation",
            LedgerTransactionType.WelcomeBonusChips,
            CurrencyDomain.PlayChips,
            Guid.Empty,
            drafts,
            ReferenceUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(LedgerErrorCodes.InvalidCorrelationId, result.Error.Code);
    }

    [Fact]
    public void Record_WhenDebitsDoNotEqualCredits_ReturnsUnbalancedTransaction()
    {
        LedgerAccount issuanceAccount = CreateValidSystemAccount(
            LedgerAccountType.SystemChipIssuance,
            CurrencyDomain.PlayChips,
            allowNegative: true);
        LedgerAccount userAccount = CreateValidUserAccount(
            EntityId.NewUuidV7(),
            LedgerAccountType.UserAvailable,
            CurrencyDomain.PlayChips);

        JournalEntryDraft[] mismatchedDrafts =
        [
            new JournalEntryDraft(issuanceAccount, EntryDirection.Debit, WelcomeBonusChipsAmount),
            new JournalEntryDraft(userAccount, EntryDirection.Credit, MismatchedCreditAmount)
        ];

        Result<LedgerTransaction> result = LedgerTransaction.Record(
            "idem-unbalanced",
            LedgerTransactionType.WelcomeBonusChips,
            CurrencyDomain.PlayChips,
            EntityId.NewUuidV7(),
            mismatchedDrafts,
            ReferenceUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(LedgerErrorCodes.UnbalancedTransaction, result.Error.Code);
    }

    [Fact]
    public void Record_WhenMixingCurrencyDomains_ReturnsCurrencyDomainMismatch()
    {
        LedgerAccount playChipsIssuance = CreateValidSystemAccount(
            LedgerAccountType.SystemChipIssuance,
            CurrencyDomain.PlayChips,
            allowNegative: true);
        LedgerAccount promoPrizeUserAccount = CreateValidUserAccount(
            EntityId.NewUuidV7(),
            LedgerAccountType.UserWithdrawable,
            CurrencyDomain.PromoPrizeUsd);

        JournalEntryDraft[] mixedDrafts =
        [
            new JournalEntryDraft(playChipsIssuance, EntryDirection.Debit, WelcomeBonusChipsAmount),
            new JournalEntryDraft(promoPrizeUserAccount, EntryDirection.Credit, WelcomeBonusChipsAmount)
        ];

        Result<LedgerTransaction> result = LedgerTransaction.Record(
            "idem-domain-mismatch",
            LedgerTransactionType.FreerollPrizeAward,
            CurrencyDomain.PlayChips,
            EntityId.NewUuidV7(),
            mixedDrafts,
            ReferenceUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(LedgerErrorCodes.CurrencyDomainMismatch, result.Error.Code);
    }

    [Fact]
    public void Record_WithRealTokens_RejectsWhenRealMoneyDisabledAndPermitsWhenEnabled()
    {
        LedgerAccount realTokensIssuance = CreateValidSystemAccount(
            LedgerAccountType.SystemChipIssuance,
            CurrencyDomain.RealTokens,
            allowNegative: true);
        LedgerAccount realTokensUserAccount = CreateValidUserAccount(
            EntityId.NewUuidV7(),
            LedgerAccountType.UserAvailable,
            CurrencyDomain.RealTokens);

        JournalEntryDraft[] drafts =
        [
            new JournalEntryDraft(realTokensIssuance, EntryDirection.Debit, WelcomeBonusChipsAmount),
            new JournalEntryDraft(realTokensUserAccount, EntryDirection.Credit, WelcomeBonusChipsAmount)
        ];

        Result<LedgerTransaction> disabledResult = LedgerTransaction.Record(
            "idem-real-disabled",
            LedgerTransactionType.SocialChipPurchase,
            CurrencyDomain.RealTokens,
            EntityId.NewUuidV7(),
            drafts,
            ReferenceUtcNow,
            realMoneyEnabled: false);

        Result<LedgerTransaction> enabledResult = LedgerTransaction.Record(
            "idem-real-enabled",
            LedgerTransactionType.SocialChipPurchase,
            CurrencyDomain.RealTokens,
            EntityId.NewUuidV7(),
            drafts,
            ReferenceUtcNow,
            realMoneyEnabled: true);

        Assert.True(disabledResult.IsFailure);
        Assert.Equal(LedgerErrorCodes.RealTokensDisabled, disabledResult.Error.Code);
        Assert.True(enabledResult.IsSuccess);
    }

    [Theory]
    [InlineData(LedgerTransactionType.SocialChipPurchase)]
    [InlineData(LedgerTransactionType.TableBuyIn)]
    [InlineData(LedgerTransactionType.HandSettlement)]
    public void Record_WhenPeerToPeerTransferBetweenTwoUsersAvailablePlayChipsAccounts_ReturnsPeerToPeerTransferForbidden(
        LedgerTransactionType attemptedType)
    {
        LedgerAccount senderAvailable = CreateValidUserAccount(
            EntityId.NewUuidV7(),
            LedgerAccountType.UserAvailable,
            CurrencyDomain.PlayChips);
        Assert.True(senderAvailable.ApplyEntry(EntryDirection.Credit, WelcomeBonusChipsAmount).IsSuccess);

        LedgerAccount recipientAvailable = CreateValidUserAccount(
            EntityId.NewUuidV7(),
            LedgerAccountType.UserAvailable,
            CurrencyDomain.PlayChips);

        JournalEntryDraft[] p2pDrafts =
        [
            new JournalEntryDraft(senderAvailable, EntryDirection.Debit, PotChipsAmount),
            new JournalEntryDraft(recipientAvailable, EntryDirection.Credit, PotChipsAmount)
        ];

        Result<LedgerTransaction> result = LedgerTransaction.Record(
            $"idem-p2p-{attemptedType}",
            attemptedType,
            CurrencyDomain.PlayChips,
            EntityId.NewUuidV7(),
            p2pDrafts,
            ReferenceUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(LedgerErrorCodes.PeerToPeerTransferForbidden, result.Error.Code);
    }

    [Fact]
    public void Record_WhenAuthoritativeTableBuyInCashOutAndEscrowHandSettlement_Succeeds()
    {
        Guid playerOneId = EntityId.NewUuidV7();
        Guid playerTwoId = EntityId.NewUuidV7();

        LedgerAccount playerOneAvailable = CreateValidUserAccount(playerOneId, LedgerAccountType.UserAvailable, CurrencyDomain.PlayChips);
        LedgerAccount playerOneEscrow = CreateValidUserAccount(playerOneId, LedgerAccountType.UserInPlayEscrow, CurrencyDomain.PlayChips);
        LedgerAccount playerTwoEscrow = CreateValidUserAccount(playerTwoId, LedgerAccountType.UserInPlayEscrow, CurrencyDomain.PlayChips);
        LedgerAccount platformRevenue = CreateValidSystemAccount(LedgerAccountType.PlatformRevenue, CurrencyDomain.PlayChips, allowNegative: false);

        Assert.True(playerOneAvailable.ApplyEntry(EntryDirection.Credit, WelcomeBonusChipsAmount).IsSuccess);
        Assert.True(playerOneEscrow.ApplyEntry(EntryDirection.Credit, BuyInChipsAmount).IsSuccess);

        JournalEntryDraft[] buyInDrafts =
        [
            new JournalEntryDraft(playerOneAvailable, EntryDirection.Debit, BuyInChipsAmount),
            new JournalEntryDraft(playerOneEscrow, EntryDirection.Credit, BuyInChipsAmount)
        ];

        Result<LedgerTransaction> buyInResult = LedgerTransaction.Record(
            "idem-table-buyin",
            LedgerTransactionType.TableBuyIn,
            CurrencyDomain.PlayChips,
            EntityId.NewUuidV7(),
            buyInDrafts,
            ReferenceUtcNow);

        JournalEntryDraft[] handSettlementDrafts =
        [
            new JournalEntryDraft(playerOneEscrow, EntryDirection.Debit, PotChipsAmount),
            new JournalEntryDraft(playerTwoEscrow, EntryDirection.Credit, WinnerPayoutChipsAmount),
            new JournalEntryDraft(platformRevenue, EntryDirection.Credit, RakeChipsAmount)
        ];

        Result<LedgerTransaction> settlementResult = LedgerTransaction.Record(
            "idem-hand-settlement",
            LedgerTransactionType.HandSettlement,
            CurrencyDomain.PlayChips,
            EntityId.NewUuidV7(),
            handSettlementDrafts,
            ReferenceUtcNow);

        JournalEntryDraft[] cashOutDrafts =
        [
            new JournalEntryDraft(playerOneEscrow, EntryDirection.Debit, PotChipsAmount),
            new JournalEntryDraft(playerOneAvailable, EntryDirection.Credit, PotChipsAmount)
        ];

        Result<LedgerTransaction> cashOutResult = LedgerTransaction.Record(
            "idem-table-cashout",
            LedgerTransactionType.TableCashOut,
            CurrencyDomain.PlayChips,
            EntityId.NewUuidV7(),
            cashOutDrafts,
            ReferenceUtcNow);

        Assert.True(buyInResult.IsSuccess);
        Assert.True(settlementResult.IsSuccess);
        Assert.True(cashOutResult.IsSuccess);
    }

    private static LedgerAccount CreateValidUserAccount(
        Guid ownerUserId,
        LedgerAccountType accountType,
        CurrencyDomain domain) =>
        LedgerAccount.CreateUserAccount(ownerUserId, accountType, domain, ReferenceUtcNow).Value;

    private static LedgerAccount CreateValidSystemAccount(
        LedgerAccountType accountType,
        CurrencyDomain domain,
        bool allowNegative) =>
        LedgerAccount.CreateSystemAccount(EntityId.NewUuidV7(), accountType, domain, allowNegative, ReferenceUtcNow).Value;
}
