using Core.Domain;
using Xunit;

namespace Games.Poker.Domain.Tests;

public sealed class PokerDomainTests
{
    private const int CanonicalNotationLength = 2;
    private const int InvalidLowRankValue = 1;
    private const int InvalidZeroRankValue = 0;
    private const int InvalidHighRankValue = 15;
    private const int InvalidNegativeEnumValue = -1;
    private const int InvalidHighSuitValue = 4;
    private const int HoleCardsCount = 2;
    private const int FlopCardsCount = 3;
    private const int ZeroDrawCount = 0;
    private const int NegativeDrawCount = -3;
    private const int SingleCardCount = 1;
    private const int OverDrawStandardCount = Deck.StandardCardCount + 1;
    private const int AlmostFullDrawCount = Deck.StandardCardCount - HoleCardsCount;
    private const int EmptyRemainingCount = 0;
    private const int ExcessIndexOffset = 5;
    private const int XorshiftLeftFirst = 13;
    private const int XorshiftRight = 17;
    private const int XorshiftLeftSecond = 5;
    private const uint PrimarySeed = 0x13579BDFu;
    private const uint SecondarySeed = 0x2468ACE0u;

    private static readonly (Rank Rank, char Symbol)[] AllRanks =
    [
        (Rank.Two, '2'),
        (Rank.Three, '3'),
        (Rank.Four, '4'),
        (Rank.Five, '5'),
        (Rank.Six, '6'),
        (Rank.Seven, '7'),
        (Rank.Eight, '8'),
        (Rank.Nine, '9'),
        (Rank.Ten, 'T'),
        (Rank.Jack, 'J'),
        (Rank.Queen, 'Q'),
        (Rank.King, 'K'),
        (Rank.Ace, 'A')
    ];

    private static readonly (Suit Suit, char Symbol)[] AllSuits =
    [
        (Suit.Clubs, 'c'),
        (Suit.Diamonds, 'd'),
        (Suit.Hearts, 'h'),
        (Suit.Spades, 's')
    ];

    [Theory]
    [InlineData(Rank.Two, Suit.Clubs, "2c")]
    [InlineData(Rank.Ten, Suit.Diamonds, "Td")]
    [InlineData(Rank.Jack, Suit.Hearts, "Jh")]
    [InlineData(Rank.Queen, Suit.Spades, "Qs")]
    [InlineData(Rank.King, Suit.Diamonds, "Kd")]
    [InlineData(Rank.Ace, Suit.Spades, "As")]
    public void CardCreateAndParse_WithCanonicalSamples_MatchesExpectedNotation(
        Rank rank,
        Suit suit,
        string expectedNotation)
    {
        Result<Card> created = Card.Create(rank, suit);
        Result<Card> parsed = Card.Parse(expectedNotation);

        Assert.True(created.IsSuccess);
        Assert.True(parsed.IsSuccess);
        Assert.Equal(created.Value, parsed.Value);
        Assert.Equal(expectedNotation, created.Value.ToNotation());
        Assert.Equal(expectedNotation, created.Value.ToString());
    }

    [Fact]
    public void CardCreateAndParse_AcrossAllFiftyTwoValidCombinations_RoundTripsUniquely()
    {
        var seenCards = new HashSet<Card>();
        var seenNotations = new HashSet<string>(StringComparer.Ordinal);

        foreach ((Suit suit, char suitChar) in AllSuits)
        {
            foreach ((Rank rank, char rankChar) in AllRanks)
            {
                string expectedNotation = $"{rankChar}{suitChar}";

                Result<Card> createResult = Card.Create(rank, suit);
                Assert.True(createResult.IsSuccess);
                Assert.Equal(rank, createResult.Value.Rank);
                Assert.Equal(suit, createResult.Value.Suit);
                Assert.Equal(expectedNotation, createResult.Value.ToNotation());
                Assert.Equal(CanonicalNotationLength, createResult.Value.ToNotation().Length);

                Result<Card> parseResult = Card.Parse(expectedNotation);
                Assert.True(parseResult.IsSuccess);
                Assert.Equal(createResult.Value, parseResult.Value);

                Assert.True(seenCards.Add(createResult.Value));
                Assert.True(seenNotations.Add(expectedNotation));
            }
        }

        Assert.Equal(Deck.StandardCardCount, seenCards.Count);
        Assert.Equal(Deck.StandardCardCount, seenNotations.Count);
    }

    [Fact]
    public void CardCreate_WithOutOfRangeRankOrSuit_ReturnsInvalidCardValue()
    {
        (Rank Rank, Suit Suit)[] invalidPairs =
        [
            ((Rank)InvalidZeroRankValue, Suit.Clubs),
            ((Rank)InvalidLowRankValue, Suit.Diamonds),
            ((Rank)InvalidHighRankValue, Suit.Hearts),
            ((Rank)InvalidNegativeEnumValue, Suit.Spades),
            (Rank.Ace, (Suit)InvalidNegativeEnumValue),
            (Rank.Ace, (Suit)InvalidHighSuitValue)
        ];

        foreach ((Rank invalidRank, Suit invalidSuit) in invalidPairs)
        {
            Result<Card> result = Card.Create(invalidRank, invalidSuit);

            Assert.True(result.IsFailure);
            Assert.Equal(PokerErrorCodes.InvalidCardValue, result.Error.Code);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("A")]
    [InlineData("Asd")]
    [InlineData("10s")]
    [InlineData("1c")]
    [InlineData("0d")]
    [InlineData("Xh")]
    [InlineData("Ax")]
    [InlineData("$$")]
    public void CardParse_WithNullMalformedOrWrongLengthInput_ReturnsInvalidCardNotation(string? invalidNotation)
    {
        Result<Card> result = Card.Parse(invalidNotation!);

        Assert.True(result.IsFailure);
        Assert.Equal(PokerErrorCodes.InvalidCardNotation, result.Error.Code);
    }

    [Fact]
    public void DeckCreateStandard_ContainsFiftyTwoUniqueOrderedCardsWithoutDuplicates()
    {
        Deck firstDeck = Deck.CreateStandard();
        Deck secondDeck = Deck.CreateStandard();

        Assert.Equal(Deck.StandardCardCount, firstDeck.RemainingCount);
        Assert.Equal(Deck.StandardCardCount, firstDeck.RemainingCards.Count);
        Assert.Equal(Deck.StandardCardCount, firstDeck.RemainingCards.Distinct().Count());
        Assert.Equal(firstDeck.RemainingCards, secondDeck.RemainingCards);
    }

    [Fact]
    public void DeckShuffle_IsImmutableDeterministicForSameSeedAndPreservesAllUniqueCards()
    {
        Deck originalDeck = Deck.CreateStandard();
        Card[] snapshotBeforeShuffle = [.. originalDeck.RemainingCards];

        Result<Deck> firstShuffle = originalDeck.Shuffle(CreateDeterministicIndexSource(PrimarySeed));
        Result<Deck> repeatedSeedShuffle = Deck.CreateStandard().Shuffle(CreateDeterministicIndexSource(PrimarySeed));
        Result<Deck> differentSeedShuffle = Deck.CreateStandard().Shuffle(CreateDeterministicIndexSource(SecondarySeed));

        Assert.True(firstShuffle.IsSuccess);
        Assert.True(repeatedSeedShuffle.IsSuccess);
        Assert.True(differentSeedShuffle.IsSuccess);

        Assert.Equal(snapshotBeforeShuffle, originalDeck.RemainingCards);
        Assert.Equal(Deck.StandardCardCount, firstShuffle.Value.RemainingCount);
        Assert.Equal(Deck.StandardCardCount, firstShuffle.Value.RemainingCards.Distinct().Count());
        Assert.Equal(firstShuffle.Value.RemainingCards, repeatedSeedShuffle.Value.RemainingCards);
        Assert.NotEqual(firstShuffle.Value.RemainingCards, differentSeedShuffle.Value.RemainingCards);
    }

    [Fact]
    public void DeckShuffle_WhenRandomDelegateReturnsIndexOutsideBounds_ReturnsInvalidRandomIndex()
    {
        Deck standardDeck = Deck.CreateStandard();
        Card[] snapshotBeforeShuffle = [.. standardDeck.RemainingCards];

        Result<Deck> negativeIndexResult = standardDeck.Shuffle(_ => InvalidNegativeEnumValue);
        Result<Deck> exactUpperBoundResult = standardDeck.Shuffle(upperExclusive => upperExclusive);
        Result<Deck> aboveUpperBoundResult = standardDeck.Shuffle(upperExclusive => upperExclusive + ExcessIndexOffset);

        Assert.True(negativeIndexResult.IsFailure);
        Assert.Equal(PokerErrorCodes.InvalidRandomIndex, negativeIndexResult.Error.Code);
        Assert.True(exactUpperBoundResult.IsFailure);
        Assert.Equal(PokerErrorCodes.InvalidRandomIndex, exactUpperBoundResult.Error.Code);
        Assert.True(aboveUpperBoundResult.IsFailure);
        Assert.Equal(PokerErrorCodes.InvalidRandomIndex, aboveUpperBoundResult.Error.Code);
        Assert.Equal(snapshotBeforeShuffle, standardDeck.RemainingCards);
    }

    [Fact]
    public void DeckDrawOne_DealsAllCardsImmutablyAndRejectsFiftyThirdCardWithDeckEmpty()
    {
        Deck initialDeck = Deck.CreateStandard();
        Deck currentDeck = initialDeck;
        var dealtCards = new HashSet<Card>();

        for (int dealt = 0; dealt < Deck.StandardCardCount; dealt++)
        {
            int expectedRemainingBefore = Deck.StandardCardCount - dealt;
            Assert.Equal(expectedRemainingBefore, currentDeck.RemainingCount);

            Result<(Card Card, Deck RemainingDeck)> drawResult = currentDeck.DrawOne();
            Assert.True(drawResult.IsSuccess);
            Assert.Equal(expectedRemainingBefore, currentDeck.RemainingCount);

            (Card drawnCard, Deck nextDeck) = drawResult.Value;
            Assert.True(dealtCards.Add(drawnCard));
            Assert.DoesNotContain(drawnCard, nextDeck.RemainingCards);
            Assert.Equal(expectedRemainingBefore - SingleCardCount, nextDeck.RemainingCount);

            currentDeck = nextDeck;
        }

        Assert.Equal(Deck.StandardCardCount, initialDeck.RemainingCount);
        Assert.Equal(EmptyRemainingCount, currentDeck.RemainingCount);

        Result<(Card Card, Deck RemainingDeck)> overDrawResult = currentDeck.DrawOne();
        Assert.True(overDrawResult.IsFailure);
        Assert.Equal(PokerErrorCodes.DeckEmpty, overDrawResult.Error.Code);
    }

    [Fact]
    public void DeckDrawMany_WithValidCounts_ExtractsCardsWithoutMutatingSourceDeck()
    {
        Deck standardDeck = Deck.CreateStandard();

        Result<(IReadOnlyList<Card> Cards, Deck RemainingDeck)> holeDraw = standardDeck.DrawMany(HoleCardsCount);
        Assert.True(holeDraw.IsSuccess);
        Assert.Equal(Deck.StandardCardCount, standardDeck.RemainingCount);
        Assert.Equal(HoleCardsCount, holeDraw.Value.Cards.Count);
        Assert.Equal(Deck.StandardCardCount - HoleCardsCount, holeDraw.Value.RemainingDeck.RemainingCount);

        Result<(IReadOnlyList<Card> Cards, Deck RemainingDeck)> flopDraw = holeDraw.Value.RemainingDeck.DrawMany(FlopCardsCount);
        Assert.True(flopDraw.IsSuccess);
        Assert.Equal(Deck.StandardCardCount - HoleCardsCount, holeDraw.Value.RemainingDeck.RemainingCount);
        Assert.Equal(FlopCardsCount, flopDraw.Value.Cards.Count);
        Assert.Equal(
            Deck.StandardCardCount - HoleCardsCount - FlopCardsCount,
            flopDraw.Value.RemainingDeck.RemainingCount);

        var combined = new HashSet<Card>(holeDraw.Value.Cards);
        combined.UnionWith(flopDraw.Value.Cards);
        combined.UnionWith(flopDraw.Value.RemainingDeck.RemainingCards);
        Assert.Equal(Deck.StandardCardCount, combined.Count);
    }

    [Theory]
    [InlineData(ZeroDrawCount)]
    [InlineData(NegativeDrawCount)]
    [InlineData(int.MinValue)]
    public void DeckDrawMany_WithZeroOrNegativeCount_ReturnsInvalidDrawCount(int invalidCount)
    {
        Deck standardDeck = Deck.CreateStandard();

        Result<(IReadOnlyList<Card> Cards, Deck RemainingDeck)> result = standardDeck.DrawMany(invalidCount);

        Assert.True(result.IsFailure);
        Assert.Equal(PokerErrorCodes.InvalidDrawCount, result.Error.Code);
        Assert.Equal(Deck.StandardCardCount, standardDeck.RemainingCount);
    }

    [Fact]
    public void DeckDrawMany_WhenRequestingMoreThanRemainingOrFromEmptyDeck_ReturnsDeckEmpty()
    {
        Deck standardDeck = Deck.CreateStandard();

        Result<(IReadOnlyList<Card> Cards, Deck RemainingDeck)> overStandardResult =
            standardDeck.DrawMany(OverDrawStandardCount);
        Assert.True(overStandardResult.IsFailure);
        Assert.Equal(PokerErrorCodes.DeckEmpty, overStandardResult.Error.Code);

        Deck twoCardsLeftDeck = standardDeck.DrawMany(AlmostFullDrawCount).Value.RemainingDeck;
        Result<(IReadOnlyList<Card> Cards, Deck RemainingDeck)> overPartialResult =
            twoCardsLeftDeck.DrawMany(FlopCardsCount);
        Assert.True(overPartialResult.IsFailure);
        Assert.Equal(PokerErrorCodes.DeckEmpty, overPartialResult.Error.Code);
        Assert.Equal(HoleCardsCount, twoCardsLeftDeck.RemainingCount);

        Deck emptyDeck = standardDeck.DrawMany(Deck.StandardCardCount).Value.RemainingDeck;
        Result<(IReadOnlyList<Card> Cards, Deck RemainingDeck)> drawFromEmptyResult =
            emptyDeck.DrawMany(SingleCardCount);
        Assert.True(drawFromEmptyResult.IsFailure);
        Assert.Equal(PokerErrorCodes.DeckEmpty, drawFromEmptyResult.Error.Code);
    }

    private static Func<int, int> CreateDeterministicIndexSource(uint seed)
    {
        uint state = seed;
        return upperExclusive =>
        {
            state ^= state << XorshiftLeftFirst;
            state ^= state >> XorshiftRight;
            state ^= state << XorshiftLeftSecond;
            return (int)(state % (uint)upperExclusive);
        };
    }
}
