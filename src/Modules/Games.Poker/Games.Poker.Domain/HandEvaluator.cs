using Core.Domain;

namespace Games.Poker.Domain;

public sealed record HandValue : IComparable<HandValue>
{
    public HandValue(HandRank rank, params Rank[] tiebreakers)
    {
        ArgumentNullException.ThrowIfNull(tiebreakers);
        Rank = rank;
        Tiebreakers = Array.AsReadOnly(tiebreakers);
    }

    public HandRank Rank { get; }

    public IReadOnlyList<Rank> Tiebreakers { get; }

    public static bool operator <(HandValue? left, HandValue? right) => left is null ? right is not null : left.CompareTo(right) < 0;

    public static bool operator <=(HandValue? left, HandValue? right) => left is null || left.CompareTo(right) <= 0;

    public static bool operator >(HandValue? left, HandValue? right) => left is not null && left.CompareTo(right) > 0;

    public static bool operator >=(HandValue? left, HandValue? right) => left is null ? right is null : left.CompareTo(right) >= 0;

    public int CompareTo(HandValue? other)
    {
        if (other is null)
        {
            return 1;
        }

        int rankComparison = ((int)Rank).CompareTo((int)other.Rank);
        if (rankComparison != 0)
        {
            return rankComparison;
        }

        int count = Math.Max(Tiebreakers.Count, other.Tiebreakers.Count);
        for (int index = 0; index < count; index++)
        {
            Rank left = index < Tiebreakers.Count ? Tiebreakers[index] : default;
            Rank right = index < other.Tiebreakers.Count ? other.Tiebreakers[index] : default;
            int comparison = ((int)left).CompareTo((int)right);
            if (comparison != 0)
            {
                return comparison;
            }
        }

        return 0;
    }
}

public static class HandEvaluator
{
    public const int MinimumCards = 5;
    public const int MaximumCards = 7;
    private const int HandSize = 5;

    public static Result<HandValue> Evaluate(IReadOnlyList<Card> cards)
    {
        if (cards is null || cards.Count is < MinimumCards or > MaximumCards)
        {
            return Result.Failure<HandValue>(
                new DomainError(PokerTableErrorCodes.InvalidHandCardCount, "La mano debe contener entre 5 y 7 cartas."));
        }

        var unique = new HashSet<Card>();
        foreach (Card card in cards)
        {
            if (!unique.Add(card))
            {
                return Result.Failure<HandValue>(
                    new DomainError(PokerTableErrorCodes.DuplicateCardInHand, "La mano contiene una carta duplicada."));
            }
        }

        HandValue? best = null;
        int count = cards.Count;
        for (int a = 0; a < count - HandSize + 1; a++)
        {
            for (int b = a + 1; b < count - HandSize + 2; b++)
            {
                for (int c = b + 1; c < count - HandSize + 3; c++)
                {
                    for (int d = c + 1; d < count - HandSize + 4; d++)
                    {
                        for (int e = d + 1; e < count; e++)
                        {
                            HandValue candidate = EvaluateFive(cards[a], cards[b], cards[c], cards[d], cards[e]);
                            if (best is null || candidate.CompareTo(best) > 0)
                            {
                                best = candidate;
                            }
                        }
                    }
                }
            }
        }

        return Result.Success(best!);
    }

    private static HandValue EvaluateFive(Card first, Card second, Card third, Card fourth, Card fifth)
    {
        Span<Card> cards = [first, second, third, fourth, fifth];
        Span<Rank> ranks = stackalloc Rank[HandSize];
        for (int index = 0; index < HandSize; index++)
        {
            ranks[index] = cards[index].Rank;
        }

        ranks.Sort();
        ranks.Reverse();

        bool isFlush = cards[0].Suit == cards[1].Suit
            && cards[1].Suit == cards[2].Suit
            && cards[2].Suit == cards[3].Suit
            && cards[3].Suit == cards[4].Suit;

        int straightHigh = TryGetStraightHigh(ranks);
        if (isFlush && straightHigh > 0)
        {
            Rank high = (Rank)straightHigh;
            return high == Rank.Ace
                ? new HandValue(HandRank.RoyalFlush, Rank.Ace)
                : new HandValue(HandRank.StraightFlush, high);
        }

        Dictionary<Rank, int> counts = new(HandSize);
        foreach (Rank rank in ranks)
        {
            counts[rank] = counts.TryGetValue(rank, out int current) ? current + 1 : 1;
        }

        List<Rank> groups = counts
            .OrderByDescending(pair => pair.Value)
            .ThenByDescending(pair => pair.Key)
            .Select(pair => pair.Key)
            .ToList();

        int highestCount = counts[groups[0]];
        if (highestCount == 4)
        {
            return new HandValue(HandRank.FourOfAKind, groups[0], groups[1]);
        }

        if (highestCount == 3 && counts[groups[1]] == 2)
        {
            return new HandValue(HandRank.FullHouse, groups[0], groups[1]);
        }

        if (isFlush)
        {
            return new HandValue(HandRank.Flush, ranks[0], ranks[1], ranks[2], ranks[3], ranks[4]);
        }

        if (straightHigh > 0)
        {
            return new HandValue(HandRank.Straight, (Rank)straightHigh);
        }

        if (highestCount == 3)
        {
            List<Rank> kickers = groups.Skip(1).Take(2).ToList();
            return new HandValue(HandRank.ThreeOfAKind, groups[0], kickers[0], kickers[1]);
        }

        if (highestCount == 2 && counts[groups[1]] == 2)
        {
            return new HandValue(HandRank.TwoPair, groups[0], groups[1], groups[2]);
        }

        if (highestCount == 2)
        {
            List<Rank> kickers = groups.Skip(1).Take(3).ToList();
            return new HandValue(HandRank.OnePair, groups[0], kickers[0], kickers[1], kickers[2]);
        }

        return new HandValue(HandRank.HighCard, ranks[0], ranks[1], ranks[2], ranks[3], ranks[4]);
    }

    private static int TryGetStraightHigh(ReadOnlySpan<Rank> descendingRanks)
    {
        int distinctCount = 0;
        Span<int> distinct = stackalloc int[HandSize];
        for (int index = 0; index < descendingRanks.Length; index++)
        {
            int value = (int)descendingRanks[index];
            if (distinctCount == 0 || distinct[distinctCount - 1] != value)
            {
                distinct[distinctCount++] = value;
            }
        }

        if (distinctCount != HandSize)
        {
            return 0;
        }

        bool wheel = distinct[0] == (int)Rank.Ace
            && distinct[1] == (int)Rank.Five
            && distinct[2] == (int)Rank.Four
            && distinct[3] == (int)Rank.Three
            && distinct[4] == (int)Rank.Two;
        if (wheel)
        {
            return (int)Rank.Five;
        }

        return distinct[0] - distinct[4] == HandSize - 1 ? distinct[0] : 0;
    }
}
