using Finance.Ledger.Domain;

namespace Finance.Ledger.Infrastructure.Persistence;

internal static class LedgerSqlMapping
{
    public static string ToDb(CurrencyDomain domain) => domain switch
    {
        CurrencyDomain.PlayChips => "PLAY_CHIPS",
        CurrencyDomain.PromoPrizeUsd => "PROMO_PRIZE_USD",
        CurrencyDomain.RealTokens => "REAL_TOKENS",
        _ => throw new ArgumentOutOfRangeException(nameof(domain), domain, "Dominio monetario no soportado.")
    };

    public static CurrencyDomain ParseCurrencyDomain(string value) => value switch
    {
        "PLAY_CHIPS" => CurrencyDomain.PlayChips,
        "PROMO_PRIZE_USD" => CurrencyDomain.PromoPrizeUsd,
        "REAL_TOKENS" => CurrencyDomain.RealTokens,
        _ => throw new FormatException($"Dominio monetario desconocido en base de datos: '{value}'.")
    };

    public static string ToDb(LedgerAccountType accountType) => accountType switch
    {
        LedgerAccountType.UserAvailable => "USER_AVAILABLE",
        LedgerAccountType.UserInPlayEscrow => "USER_IN_PLAY_ESCROW",
        LedgerAccountType.UserWithdrawable => "USER_WITHDRAWABLE",
        LedgerAccountType.UserBonus => "USER_BONUS",
        LedgerAccountType.SystemChipIssuance => "SYSTEM_CHIP_ISSUANCE",
        LedgerAccountType.MarketingPrizePool => "MARKETING_PRIZE_POOL",
        LedgerAccountType.PlatformRevenue => "PLATFORM_REVENUE",
        _ => throw new ArgumentOutOfRangeException(nameof(accountType), accountType, "Tipo de cuenta no soportado.")
    };

    public static LedgerAccountType ParseAccountType(string value) => value switch
    {
        "USER_AVAILABLE" => LedgerAccountType.UserAvailable,
        "USER_IN_PLAY_ESCROW" => LedgerAccountType.UserInPlayEscrow,
        "USER_WITHDRAWABLE" => LedgerAccountType.UserWithdrawable,
        "USER_BONUS" => LedgerAccountType.UserBonus,
        "SYSTEM_CHIP_ISSUANCE" => LedgerAccountType.SystemChipIssuance,
        "MARKETING_PRIZE_POOL" => LedgerAccountType.MarketingPrizePool,
        "PLATFORM_REVENUE" => LedgerAccountType.PlatformRevenue,
        _ => throw new FormatException($"Tipo de cuenta desconocido en base de datos: '{value}'.")
    };

    public static string ToDb(EntryDirection direction) => direction switch
    {
        EntryDirection.Debit => "DEBIT",
        EntryDirection.Credit => "CREDIT",
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "Dirección contable no soportada.")
    };

    public static EntryDirection ParseDirection(string value) => value switch
    {
        "DEBIT" => EntryDirection.Debit,
        "CREDIT" => EntryDirection.Credit,
        _ => throw new FormatException($"Dirección contable desconocida en base de datos: '{value}'.")
    };

    public static string ToDb(LedgerTransactionType transactionType) => transactionType switch
    {
        LedgerTransactionType.WelcomeBonusChips => "WELCOME_BONUS_CHIPS",
        LedgerTransactionType.SocialChipPurchase => "SOCIAL_CHIP_PURCHASE",
        LedgerTransactionType.TableBuyIn => "TABLE_BUY_IN",
        LedgerTransactionType.TableCashOut => "TABLE_CASH_OUT",
        LedgerTransactionType.HandSettlement => "HAND_SETTLEMENT",
        LedgerTransactionType.FreerollPrizeAward => "FREEROLL_PRIZE_AWARD",
        LedgerTransactionType.FreerollPrizeDisbursement => "FREEROLL_PRIZE_DISBURSEMENT",
        LedgerTransactionType.EscrowRecovery => "ESCROW_RECOVERY",
        _ => throw new ArgumentOutOfRangeException(nameof(transactionType), transactionType, "Tipo de transacción no soportado.")
    };

    public static LedgerTransactionType ParseTransactionType(string value) => value switch
    {
        "WELCOME_BONUS_CHIPS" => LedgerTransactionType.WelcomeBonusChips,
        "SOCIAL_CHIP_PURCHASE" => LedgerTransactionType.SocialChipPurchase,
        "TABLE_BUY_IN" => LedgerTransactionType.TableBuyIn,
        "TABLE_CASH_OUT" => LedgerTransactionType.TableCashOut,
        "HAND_SETTLEMENT" => LedgerTransactionType.HandSettlement,
        "FREEROLL_PRIZE_AWARD" => LedgerTransactionType.FreerollPrizeAward,
        "FREEROLL_PRIZE_DISBURSEMENT" => LedgerTransactionType.FreerollPrizeDisbursement,
        "ESCROW_RECOVERY" => LedgerTransactionType.EscrowRecovery,
        _ => throw new FormatException($"Tipo de transacción desconocido en base de datos: '{value}'.")
    };
}
