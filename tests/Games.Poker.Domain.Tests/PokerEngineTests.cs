using Core.Domain;
using Xunit;

namespace Games.Poker.Domain.Tests;

public sealed class PokerEngineTests
{
    private static readonly Guid PlayerOne = Guid.Parse("11111111-1111-7111-8111-111111111111");
    private static readonly Guid PlayerTwo = Guid.Parse("22222222-2222-7222-8222-222222222222");
    private static readonly Guid PlayerThree = Guid.Parse("33333333-3333-7333-8333-333333333333");
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan TurnTimeout = TimeSpan.FromSeconds(30);

    [Theory]
    [InlineData("As Ks Qs Js Ts", HandRank.RoyalFlush)]
    [InlineData("9h 8h 7h 6h 5h", HandRank.StraightFlush)]
    [InlineData("7c 7d 7h 7s 2c", HandRank.FourOfAKind)]
    [InlineData("Kc Kd Kh 4s 4d", HandRank.FullHouse)]
    [InlineData("Ah Jh 9h 6h 3h", HandRank.Flush)]
    [InlineData("9c 8d 7h 6s 5c", HandRank.Straight)]
    [InlineData("Qc Qd Qh 9s 2c", HandRank.ThreeOfAKind)]
    [InlineData("Jc Jd 4h 4s Ac", HandRank.TwoPair)]
    [InlineData("Tc Td As 9h 3c", HandRank.OnePair)]
    [InlineData("As Kd 9h 6c 2s", HandRank.HighCard)]
    public void HandEvaluator_WithFiveCardCategories_ReturnsExpectedRank(string cards, HandRank expectedRank)
    {
        Result<HandValue> result = HandEvaluator.Evaluate(ParseCards(cards));

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedRank, result.Value.Rank);
    }

    [Fact]
    public void HandEvaluator_WithWheelStraight_UsesFiveAsHighCard()
    {
        Result<HandValue> result = HandEvaluator.Evaluate(ParseCards("As 2d 3c 4h 5s"));

        Assert.True(result.IsSuccess);
        Assert.Equal(HandRank.Straight, result.Value.Rank);
        Assert.Equal([Rank.Five], result.Value.Tiebreakers);
    }

    [Fact]
    public void HandEvaluator_WithSevenCards_SelectsBestFiveCardHand()
    {
        Result<HandValue> result = HandEvaluator.Evaluate(ParseCards("2c 3d Ah Kh Qh Jh Th"));

        Assert.True(result.IsSuccess);
        Assert.Equal(HandRank.RoyalFlush, result.Value.Rank);
    }

    [Fact]
    public void HandEvaluator_WithSamePair_ComparesKickersDescending()
    {
        HandValue kingKicker = HandEvaluator.Evaluate(ParseCards("Ac Ad Kc 9d 2s")).Value;
        HandValue queenKicker = HandEvaluator.Evaluate(ParseCards("Ah As Qc 9s 3c")).Value;

        Assert.True(kingKicker.CompareTo(queenKicker) > 0);
        Assert.True(kingKicker > queenKicker);
    }

    [Fact]
    public void HandEvaluator_WithDuplicateOrTooFewCards_Fails()
    {
        Result<HandValue> duplicate = HandEvaluator.Evaluate(ParseCards("As As Ks Qs Js"));
        Result<HandValue> tooFew = HandEvaluator.Evaluate(ParseCards("As Ks Qs Js"));

        Assert.True(duplicate.IsFailure);
        Assert.Equal(PokerTableErrorCodes.DuplicateCardInHand, duplicate.Error.Code);
        Assert.True(tooFew.IsFailure);
        Assert.Equal(PokerTableErrorCodes.InvalidHandCardCount, tooFew.Error.Code);
    }

    [Fact]
    public void PotManager_WithAllInPlayers_BuildsMainAndSidePots()
    {
        PokerContribution[] contributions =
        [
            new(PlayerOne, 100, false),
            new(PlayerTwo, 300, false),
            new(PlayerThree, 300, false)
        ];

        Result<IReadOnlyList<PokerPot>> result = PotManager.BuildPots(contributions);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal(300, result.Value[0].AmountChips);
        Assert.Equal([PlayerOne, PlayerTwo, PlayerThree], result.Value[0].EligiblePlayerIds);
        Assert.Equal(400, result.Value[1].AmountChips);
        Assert.Equal([PlayerTwo, PlayerThree], result.Value[1].EligiblePlayerIds);
    }

    [Fact]
    public void PotManager_WithFoldedContribution_KeepsDeadMoneyAndExcludesFoldedPlayer()
    {
        PokerContribution[] contributions =
        [
            new(PlayerOne, 100, true),
            new(PlayerTwo, 100, false),
            new(PlayerThree, 100, false)
        ];

        Result<IReadOnlyList<PokerPot>> result = PotManager.BuildPots(contributions);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal(300, result.Value[0].AmountChips);
        Assert.Equal([PlayerTwo, PlayerThree], result.Value[0].EligiblePlayerIds);
    }

    [Fact]
    public void PotManager_Distribute_AssignsEachPotToBestEligibleHand()
    {
        PokerPot[] pots =
        [
            new(0, 300, [PlayerOne, PlayerTwo, PlayerThree]),
            new(1, 400, [PlayerTwo, PlayerThree])
        ];
        Dictionary<Guid, HandValue> hands = new()
        {
            [PlayerOne] = new HandValue(HandRank.RoyalFlush, Rank.Ace),
            [PlayerTwo] = new HandValue(HandRank.OnePair, Rank.Ace, Rank.King, Rank.Nine, Rank.Two),
            [PlayerThree] = new HandValue(HandRank.HighCard, Rank.Ace, Rank.King, Rank.Queen, Rank.Jack, Rank.Nine)
        };

        Result<IReadOnlyList<PokerPotAward>> result = PotManager.Distribute(pots, hands);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal(new PokerPotAward(PlayerOne, 300, 0), result.Value[0]);
        Assert.Equal(new PokerPotAward(PlayerTwo, 400, 1), result.Value[1]);
    }

    [Fact]
    public void PotManager_Distribute_WithSplitPot_GivesOddChipToFirstEligibleWinner()
    {
        PokerPot[] pots = [new(0, 15, [PlayerOne, PlayerTwo])];
        HandValue tied = new(HandRank.Straight, Rank.Nine);
        Dictionary<Guid, HandValue> hands = new()
        {
            [PlayerOne] = tied,
            [PlayerTwo] = tied
        };

        Result<IReadOnlyList<PokerPotAward>> result = PotManager.Distribute(pots, hands);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal(new PokerPotAward(PlayerOne, 8, 0), result.Value[0]);
        Assert.Equal(new PokerPotAward(PlayerTwo, 7, 0), result.Value[1]);
    }

    [Fact]
    public void PokerTable_WithTwoPlayers_PlaysFullHandToShowdown()
    {
        PokerTable table = CreateTable();
        Assert.True(table.JoinSeat(PlayerOne, "Alice", 1000).IsSuccess);
        Assert.True(table.JoinSeat(PlayerTwo, "Bob", 1000).IsSuccess);
        Result start = table.StartHand(
            () => DeckOf("2c", "As", "3d", "Ks", "Qh", "Jh", "Th", "4c", "5d"),
            Now,
            TurnTimeout);

        Assert.True(start.IsSuccess);
        Assert.Equal(PokerPhase.PreFlop, table.Phase);
        Assert.Equal(1, table.HandNumber);
        Assert.Equal(0, table.ButtonSeat);
        Assert.Equal(0, table.ActiveSeatIndex);
        Assert.Equal(975, table.Seats[0].StackChips);
        Assert.Equal(950, table.Seats[1].StackChips);
        Assert.Equal([Card.Parse("As").Value, Card.Parse("Ks").Value], table.Seats[0].HoleCards);

        Assert.True(table.ApplyAction(PlayerOne, PokerActionKind.Call, 0, Now, TurnTimeout).IsSuccess);
        Assert.Equal(1, table.ActiveSeatIndex);
        Assert.True(table.ApplyAction(PlayerTwo, PokerActionKind.Check, 0, Now, TurnTimeout).IsSuccess);
        Assert.Equal(PokerPhase.Flop, table.Phase);
        Assert.Equal(3, table.CommunityCards.Count);

        PlayCheckRound(table, PlayerTwo, PlayerOne);
        PlayCheckRound(table, PlayerTwo, PlayerOne);
        PlayCheckRound(table, PlayerTwo, PlayerOne);

        Assert.Equal(PokerPhase.Showdown, table.Phase);
        Assert.Equal(PokerHandEndReason.Showdown, table.LastHandResult!.EndReason);
        Assert.Equal(1050, table.Seats[0].StackChips);
        Assert.Equal(950, table.Seats[1].StackChips);
        Assert.Equal(new PokerNetDelta(PlayerOne, 50), table.LastHandResult.NetDeltas[0]);
        Assert.Equal(new PokerNetDelta(PlayerTwo, -50), table.LastHandResult.NetDeltas[1]);
        Assert.Equal(new PokerPotAward(PlayerOne, 100, 0), table.LastHandResult.Awards[0]);
    }

    [Fact]
    public void PokerTable_WhenPlayerFolds_AwardsPotToLastLivePlayer()
    {
        PokerTable table = CreateTable();
        table.JoinSeat(PlayerOne, "Alice", 1000);
        table.JoinSeat(PlayerTwo, "Bob", 1000);
        table.StartHand(() => DeckOf("2c", "As", "3d", "Ks", "Qh", "Jh", "Th", "4c", "5d"), Now, TurnTimeout);

        Result fold = table.ApplyAction(PlayerOne, PokerActionKind.Fold, 0, Now, TurnTimeout);

        Assert.True(fold.IsSuccess);
        Assert.Equal(PokerPhase.Showdown, table.Phase);
        Assert.Equal(PokerHandEndReason.Fold, table.LastHandResult!.EndReason);
        Assert.Equal(975, table.Seats[0].StackChips);
        Assert.Equal(1025, table.Seats[1].StackChips);
        Assert.Equal(new PokerPotAward(PlayerTwo, 75, 0), table.LastHandResult.Awards[0]);
    }

    [Fact]
    public void PokerTable_WithThreePlayersAndAllIns_SettlesMainAndSidePots()
    {
        PokerTable table = CreateTable();
        table.JoinSeat(PlayerOne, "Alice", 100);
        table.JoinSeat(PlayerTwo, "Bob", 300);
        table.JoinSeat(PlayerThree, "Carol", 300);
        Result start = table.StartHand(
            () => DeckOf("Ks", "2c", "As", "Kh", "3d", "Ah", "Qh", "Jh", "Th", "4c", "5d"),
            Now,
            TurnTimeout);

        Assert.True(start.IsSuccess);
        Assert.True(table.ApplyAction(PlayerOne, PokerActionKind.AllIn, 0, Now, TurnTimeout).IsSuccess);
        Assert.True(table.ApplyAction(PlayerTwo, PokerActionKind.Raise, 300, Now, TurnTimeout).IsSuccess);
        Assert.True(table.ApplyAction(PlayerThree, PokerActionKind.Call, 0, Now, TurnTimeout).IsSuccess);

        Assert.Equal(PokerPhase.Showdown, table.Phase);
        Assert.Equal(300, table.Seats[0].StackChips);
        Assert.Equal(400, table.Seats[1].StackChips);
        Assert.Equal(0, table.Seats[2].StackChips);
        Assert.Equal(2, table.LastHandResult!.Awards.Count);
        Assert.Equal(new PokerPotAward(PlayerOne, 300, 0), table.LastHandResult.Awards[0]);
        Assert.Equal(new PokerPotAward(PlayerTwo, 400, 1), table.LastHandResult.Awards[1]);
        Assert.Equal(700, table.Seats.Sum(seat => seat.StackChips));
    }

    [Fact]
    public void PokerTable_WithInvalidTurnOrRaise_ReturnsDomainError()
    {
        PokerTable table = CreateTable();
        table.JoinSeat(PlayerOne, "Alice", 1000);
        table.JoinSeat(PlayerTwo, "Bob", 1000);
        table.StartHand(() => DeckOf("2c", "As", "3d", "Ks", "Qh", "Jh", "Th", "4c", "5d"), Now, TurnTimeout);

        Result wrongTurn = table.ApplyAction(PlayerTwo, PokerActionKind.Check, 0, Now, TurnTimeout);
        Assert.True(wrongTurn.IsFailure);
        Assert.Equal(PokerTableErrorCodes.NotYourTurn, wrongTurn.Error.Code);

        Result tooSmallRaise = table.ApplyAction(PlayerOne, PokerActionKind.Raise, 60, Now, TurnTimeout);
        Assert.True(tooSmallRaise.IsFailure);
        Assert.Equal(PokerTableErrorCodes.InvalidAmount, tooSmallRaise.Error.Code);

        Result validRaise = table.ApplyAction(PlayerOne, PokerActionKind.Raise, 100, Now, TurnTimeout);
        Assert.True(validRaise.IsSuccess);
        Assert.Equal(100, table.CurrentBetChips);
        Assert.Equal(50, table.MinRaiseChips);
    }

    private static PokerTable CreateTable() => new(Guid.Parse("aaaaaaaa-aaaa-7aaa-8aaa-aaaaaaaaaaaa"));

    private static void PlayCheckRound(PokerTable table, Guid firstPlayer, Guid secondPlayer)
    {
        Assert.True(table.ApplyAction(firstPlayer, PokerActionKind.Check, 0, Now, TurnTimeout).IsSuccess);
        Assert.True(table.ApplyAction(secondPlayer, PokerActionKind.Check, 0, Now, TurnTimeout).IsSuccess);
    }

    private static Deck DeckOf(params string[] notations)
    {
        Card[] cards = notations.Select(notation => Card.Parse(notation).Value).ToArray();
        return Deck.CreateFromCards(cards).Value;
    }

    private static Card[] ParseCards(string cards) =>
        cards.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(notation => Card.Parse(notation).Value)
            .ToArray();
}
