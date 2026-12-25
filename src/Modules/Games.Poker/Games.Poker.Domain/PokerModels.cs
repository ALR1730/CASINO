using Core.Domain;

namespace Games.Poker.Domain;

public enum Suit
{
    Clubs = 0,
    Diamonds = 1,
    Hearts = 2,
    Spades = 3
}

public enum Rank
{
    Two = 2,
    Three = 3,
    Four = 4,
    Five = 5,
    Six = 6,
    Seven = 7,
    Eight = 8,
    Nine = 9,
    Ten = 10,
    Jack = 11,
    Queen = 12,
    King = 13,
    Ace = 14
}

public enum HandRank
{
    HighCard = 1,
    OnePair = 2,
    TwoPair = 3,
    ThreeOfAKind = 4,
    Straight = 5,
    Flush = 6,
    FullHouse = 7,
    FourOfAKind = 8,
    StraightFlush = 9,
    RoyalFlush = 10
}

public static class PokerErrorCodes
{
    public const string InvalidCardNotation = "INVALID_CARD_NOTATION";
    public const string InvalidCardValue = "INVALID_CARD_VALUE";
    public const string DeckEmpty = "DECK_EMPTY";
    public const string InvalidDrawCount = "INVALID_DRAW_COUNT";
    public const string InvalidRandomIndex = "INVALID_RANDOM_INDEX";
}

internal static class CardNotationMapper
{
    public const int CanonicalLength = 2;

    private static readonly Dictionary<char, Rank> CharToRank = new()
    {
        ['2'] = Rank.Two,
        ['3'] = Rank.Three,
        ['4'] = Rank.Four,
        ['5'] = Rank.Five,
        ['6'] = Rank.Six,
        ['7'] = Rank.Seven,
        ['8'] = Rank.Eight,
        ['9'] = Rank.Nine,
        ['T'] = Rank.Ten,
        ['J'] = Rank.Jack,
        ['Q'] = Rank.Queen,
        ['K'] = Rank.King,
        ['A'] = Rank.Ace
    };

    private static readonly Dictionary<Rank, char> RankToChar =
        CharToRank.ToDictionary(pair => pair.Value, pair => pair.Key);

    private static readonly Dictionary<char, Suit> CharToSuit = new()
    {
        ['c'] = Suit.Clubs,
        ['d'] = Suit.Diamonds,
        ['h'] = Suit.Hearts,
        ['s'] = Suit.Spades
    };

    private static readonly Dictionary<Suit, char> SuitToChar =
        CharToSuit.ToDictionary(pair => pair.Value, pair => pair.Key);

    public static bool IsValid(Rank rank, Suit suit) =>
        RankToChar.ContainsKey(rank) && SuitToChar.ContainsKey(suit);

    public static bool TryParse(string? notation, out Rank rank, out Suit suit)
    {
        rank = default;
        suit = default;

        return notation is not null &&
               notation.Length == CanonicalLength &&
               CharToRank.TryGetValue(notation[0], out rank) &&
               CharToSuit.TryGetValue(notation[1], out suit);
    }

    public static string Format(Rank rank, Suit suit) =>
        string.Create(CanonicalLength, (rank, suit), static (span, state) =>
        {
            span[0] = RankToChar[state.rank];
            span[1] = SuitToChar[state.suit];
        });
}

public readonly record struct Card
{
    private Card(Rank rank, Suit suit)
    {
        Rank = rank;
        Suit = suit;
    }

    public Rank Rank { get; }

    public Suit Suit { get; }

    public static Result<Card> Create(Rank rank, Suit suit) =>
        CardNotationMapper.IsValid(rank, suit)
            ? Result.Success(new Card(rank, suit))
            : Result.Failure<Card>(
                new DomainError(PokerErrorCodes.InvalidCardValue, "El valor o palo de la carta está fuera de rango."));

    public static Result<Card> Parse(string notation) =>
        CardNotationMapper.TryParse(notation, out Rank rank, out Suit suit)
            ? Result.Success(new Card(rank, suit))
            : Result.Failure<Card>(
                new DomainError(PokerErrorCodes.InvalidCardNotation, "La notación canónica de carta debe tener 2 caracteres válidos (ej. 'As', 'Td')."));

    public string ToNotation() => CardNotationMapper.Format(Rank, Suit);

    public override string ToString() => ToNotation();
}

public sealed class Deck
{
    public const int StandardCardCount = 52;
    private const int SingleCardDrawCount = 1;

    private static readonly Suit[] OrderedSuits =
    [
        Suit.Clubs,
        Suit.Diamonds,
        Suit.Hearts,
        Suit.Spades
    ];

    private static readonly Rank[] OrderedRanks =
    [
        Rank.Two,
        Rank.Three,
        Rank.Four,
        Rank.Five,
        Rank.Six,
        Rank.Seven,
        Rank.Eight,
        Rank.Nine,
        Rank.Ten,
        Rank.Jack,
        Rank.Queen,
        Rank.King,
        Rank.Ace
    ];

    private readonly IReadOnlyList<Card> _cards;

    private Deck(IReadOnlyList<Card> cards)
    {
        _cards = cards;
    }

    public int RemainingCount => _cards.Count;

    public IReadOnlyList<Card> RemainingCards => _cards;

    public static Deck CreateStandard()
    {
        var cards = new Card[StandardCardCount];
        int index = 0;

        foreach (Suit suit in OrderedSuits)
        {
            foreach (Rank rank in OrderedRanks)
            {
                cards[index++] = Card.Create(rank, suit).Value;
            }
        }

        return new Deck(Array.AsReadOnly(cards));
    }

    public static Result<Deck> CreateFromCards(IReadOnlyList<Card> cards)
    {
        if (cards is null || cards.Count == 0)
        {
            return Result.Failure<Deck>(
                new DomainError(PokerErrorCodes.InvalidCardValue, "La lista de cartas no puede estar vacía."));
        }

        var unique = new HashSet<Card>();
        foreach (Card card in cards)
        {
            if (!unique.Add(card))
            {
                return Result.Failure<Deck>(
                    new DomainError(PokerErrorCodes.InvalidCardValue, "La lista de cartas contiene duplicados."));
            }
        }

        return Result.Success(new Deck(Array.AsReadOnly(cards.ToArray())));
    }

    public Result<Deck> Shuffle(Func<int, int> randomIndexExclusive)
    {
        if (randomIndexExclusive is null)
        {
            return Result.Failure<Deck>(
                new DomainError(PokerErrorCodes.InvalidRandomIndex, "El generador de índices aleatorios es obligatorio."));
        }

        Card[] shuffled = [.. _cards];
        for (int current = shuffled.Length - 1; current > 0; current--)
        {
            int swapIndex = randomIndexExclusive(current + 1);
            if (swapIndex < 0 || swapIndex > current)
            {
                return Result.Failure<Deck>(
                    new DomainError(PokerErrorCodes.InvalidRandomIndex, "El índice aleatorio retornado está fuera de los límites permitidos."));
            }

            (shuffled[current], shuffled[swapIndex]) = (shuffled[swapIndex], shuffled[current]);
        }

        return Result.Success(new Deck(Array.AsReadOnly(shuffled)));
    }

    public Result<(Card Card, Deck RemainingDeck)> DrawOne()
    {
        Result<(IReadOnlyList<Card> Cards, Deck RemainingDeck)> drawResult = DrawMany(SingleCardDrawCount);
        return drawResult.IsSuccess
            ? Result.Success((drawResult.Value.Cards[0], drawResult.Value.RemainingDeck))
            : Result.Failure<(Card Card, Deck RemainingDeck)>(drawResult.Error);
    }

    public Result<(IReadOnlyList<Card> Cards, Deck RemainingDeck)> DrawMany(int count)
    {
        if (count <= 0)
        {
            return Result.Failure<(IReadOnlyList<Card> Cards, Deck RemainingDeck)>(
                new DomainError(PokerErrorCodes.InvalidDrawCount, "La cantidad de cartas a repartir debe ser mayor a cero."));
        }

        if (count > _cards.Count)
        {
            return Result.Failure<(IReadOnlyList<Card> Cards, Deck RemainingDeck)>(
                new DomainError(PokerErrorCodes.DeckEmpty, "No quedan suficientes cartas en el mazo."));
        }

        Card[] drawn = _cards.Take(count).ToArray();
        Card[] remaining = _cards.Skip(count).ToArray();

        return Result.Success<(IReadOnlyList<Card> Cards, Deck RemainingDeck)>((
            Array.AsReadOnly(drawn),
            new Deck(Array.AsReadOnly(remaining))));
    }
}
