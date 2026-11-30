using Xunit;

namespace Finance.Ledger.Domain.Tests;

public sealed class LedgerBalanceInvariantTests
{
    private const long WelcomeBonusPlayChips = 10_000L;
    private const long MismatchedCreditChips = 9_500L;

    [Fact]
    public void DoubleEntryJournal_WhenDebitsEqualCreditsInSameDomain_IsBalanced()
    {
        var entries = new[]
        {
            new JournalLine("PLAY_CHIPS", "DEBIT", WelcomeBonusPlayChips),
            new JournalLine("PLAY_CHIPS", "CREDIT", WelcomeBonusPlayChips)
        };

        Assert.True(JournalValidator.IsValid(entries));
    }

    [Fact]
    public void DoubleEntryJournal_WhenMixingCurrencyDomains_FailsValidation()
    {
        var entries = new[]
        {
            new JournalLine("PLAY_CHIPS", "DEBIT", WelcomeBonusPlayChips),
            new JournalLine("PROMO_PRIZE_USD", "CREDIT", WelcomeBonusPlayChips)
        };

        Assert.False(JournalValidator.IsValid(entries));
    }

    [Fact]
    public void DoubleEntryJournal_WhenDebitsDoNotEqualCredits_FailsValidation()
    {
        var entries = new[]
        {
            new JournalLine("PLAY_CHIPS", "DEBIT", WelcomeBonusPlayChips),
            new JournalLine("PLAY_CHIPS", "CREDIT", MismatchedCreditChips)
        };

        Assert.False(JournalValidator.IsValid(entries));
    }

    private sealed record JournalLine(string CurrencyDomain, string Direction, long AmountMinorUnits);

    private static class JournalValidator
    {
        public static bool IsValid(IReadOnlyCollection<JournalLine> lines)
        {
            if (lines.Count < 2 || lines.Any(line => line.AmountMinorUnits <= 0))
            {
                return false;
            }

            bool singleDomain = lines.Select(line => line.CurrencyDomain).Distinct().Count() == 1;
            long totalDebits = lines.Where(line => line.Direction == "DEBIT").Sum(line => line.AmountMinorUnits);
            long totalCredits = lines.Where(line => line.Direction == "CREDIT").Sum(line => line.AmountMinorUnits);

            return singleDomain && totalDebits > 0 && totalDebits == totalCredits;
        }
    }
}
