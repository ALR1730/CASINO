using Core.Domain;

namespace Games.Poker.Domain;

public sealed record PokerNetDelta(Guid PlayerId, long DeltaChips);

public sealed record PokerHandResult(
    long HandNumber,
    PokerHandEndReason EndReason,
    IReadOnlyList<PokerPotAward> Awards,
    IReadOnlyList<PokerNetDelta> NetDeltas);

public sealed class PokerSeat
{
    private readonly List<Card> _holeCards = [];

    internal PokerSeat(int seatIndex)
    {
        SeatIndex = seatIndex;
    }

    public int SeatIndex { get; }

    public Guid? PlayerId { get; internal set; }

    public string DisplayName { get; internal set; } = string.Empty;

    public long StackChips { get; internal set; }

    public long CurrentBetChips { get; internal set; }

    public long CommittedThisHandChips { get; internal set; }

    public PokerSeatStatus Status { get; internal set; }

    public bool IsInHand { get; internal set; }

    public bool HasActedThisRound { get; internal set; }

    public bool IsConnected { get; internal set; } = true;

    public IReadOnlyList<Card> HoleCards => _holeCards;

    internal void AddHoleCard(Card card) => _holeCards.Add(card);

    internal void ResetForNewHand()
    {
        _holeCards.Clear();
        CurrentBetChips = 0;
        CommittedThisHandChips = 0;
        HasActedThisRound = false;
        IsInHand = false;
        Status = PlayerId.HasValue
            ? (StackChips > 0 ? PokerSeatStatus.Active : PokerSeatStatus.Busted)
            : PokerSeatStatus.Empty;
    }

    internal void ResetForEmpty()
    {
        _holeCards.Clear();
        PlayerId = null;
        DisplayName = string.Empty;
        StackChips = 0;
        CurrentBetChips = 0;
        CommittedThisHandChips = 0;
        HasActedThisRound = false;
        IsInHand = false;
        IsConnected = true;
        Status = PokerSeatStatus.Empty;
    }
}

public sealed class PokerTable
{
    private Deck? _deck;

    public PokerTable(Guid tableId, long smallBlind = 25, long bigBlind = 50, int maxSeats = 9)
    {
        if (tableId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de mesa es obligatorio.", nameof(tableId));
        }

        if (smallBlind <= 0 || bigBlind < smallBlind)
        {
            throw new ArgumentOutOfRangeException(nameof(smallBlind), "Las ciegas deben ser positivas y la ciega grande mayor o igual a la pequeña.");
        }

        if (maxSeats is < 2 or > 9)
        {
            throw new ArgumentOutOfRangeException(nameof(maxSeats), "La mesa debe soportar entre 2 y 9 asientos.");
        }

        TableId = tableId;
        SmallBlind = smallBlind;
        BigBlind = bigBlind;
        Seats = Array.AsReadOnly(Enumerable.Range(0, maxSeats).Select(index => new PokerSeat(index)).ToArray());
    }

    public Guid TableId { get; }

    public long SmallBlind { get; }

    public long BigBlind { get; }

    public IReadOnlyList<PokerSeat> Seats { get; }

    public PokerPhase Phase { get; private set; } = PokerPhase.Waiting;

    public long HandNumber { get; private set; }

    public int ButtonSeat { get; private set; } = -1;

    public int? ActiveSeatIndex { get; private set; }

    public long CurrentBetChips { get; private set; }

    public long MinRaiseChips { get; private set; }

    public DateTimeOffset? TurnDeadlineUtc { get; private set; }

    public IReadOnlyList<Card> CommunityCards { get; private set; } = [];

    public PokerHandResult? LastHandResult { get; private set; }

    public long TotalPotChips => Seats.Sum(seat => seat.IsInHand ? seat.CommittedThisHandChips : 0);

    public PokerSeat? FindSeatByPlayer(Guid playerId) =>
        Seats.FirstOrDefault(seat => seat.PlayerId == playerId);

    public Result<int> JoinSeat(Guid playerId, string displayName, long buyInChips)
    {
        if (playerId == Guid.Empty)
        {
            return Result.Failure<int>(new DomainError(PokerTableErrorCodes.InvalidBuyIn, "El jugador es obligatorio."));
        }

        if (buyInChips <= 0)
        {
            return Result.Failure<int>(new DomainError(PokerTableErrorCodes.InvalidBuyIn, "El buy-in debe ser mayor a cero."));
        }

        if (FindSeatByPlayer(playerId) is not null)
        {
            return Result.Failure<int>(
                new DomainError(PokerTableErrorCodes.PlayerAlreadySeated, "El jugador ya está sentado en la mesa."));
        }

        PokerSeat? emptySeat = Seats.FirstOrDefault(seat => seat.PlayerId is null);
        if (emptySeat is null)
        {
            return Result.Failure<int>(new DomainError(PokerTableErrorCodes.TableFull, "La mesa está completa."));
        }

        emptySeat.PlayerId = playerId;
        emptySeat.DisplayName = string.IsNullOrWhiteSpace(displayName) ? $"Player {playerId:N}"[..15] : displayName.Trim();
        emptySeat.StackChips = buyInChips;
        emptySeat.Status = PokerSeatStatus.Active;
        emptySeat.IsInHand = false;
        emptySeat.IsConnected = true;
        return Result.Success(emptySeat.SeatIndex);
    }

    public Result SetConnected(Guid playerId, bool isConnected)
    {
        PokerSeat? seat = FindSeatByPlayer(playerId);
        if (seat is null)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.SeatNotFound, "El jugador no está sentado en la mesa."));
        }

        seat.IsConnected = isConnected;
        return Result.Success();
    }

    public Result RemoveSeat(Guid playerId)
    {
        PokerSeat? seat = FindSeatByPlayer(playerId);
        if (seat is null)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.SeatNotFound, "El jugador no está sentado en la mesa."));
        }

        if (seat.IsInHand && Phase is PokerPhase.PreFlop or PokerPhase.Flop or PokerPhase.Turn or PokerPhase.River)
        {
            return Result.Failure(
                new DomainError(PokerTableErrorCodes.CannotLeaveDuringHand, "No se puede abandonar la mesa durante una mano activa."));
        }

        seat.ResetForEmpty();
        return Result.Success();
    }

    public Result StartHand(Func<Deck> deckFactory, DateTimeOffset nowUtc, TimeSpan turnTimeout)
    {
        if (Phase is not PokerPhase.Waiting and not PokerPhase.Showdown)
        {
            return Result.Failure(
                new DomainError(PokerTableErrorCodes.HandAlreadyInProgress, "Ya hay una mano en curso en la mesa."));
        }

        if (deckFactory is null)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.InvalidDeck, "El generador de mazos es obligatorio."));
        }

        Deck deck = deckFactory();
        if (deck is null)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.InvalidDeck, "El mazo generado es inválido."));
        }

        List<PokerSeat> participants = Seats
            .Where(seat => seat.PlayerId.HasValue && seat.StackChips > 0 && seat.IsConnected)
            .ToList();
        if (participants.Count < 2)
        {
            return Result.Failure(
                new DomainError(PokerTableErrorCodes.NotEnoughPlayers, "Se requieren al menos dos jugadores con fichas para iniciar."));
        }

        if (deck.RemainingCount < (participants.Count * 2) + 5)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.InvalidDeck, "El mazo no tiene cartas suficientes para la mano."));
        }

        _deck = deck;
        foreach (PokerSeat seat in Seats)
        {
            seat.ResetForNewHand();
        }

        ButtonSeat = NextOccupiedSeat(ButtonSeat, participants);
        foreach (PokerSeat seat in participants)
        {
            seat.IsInHand = true;
            seat.Status = PokerSeatStatus.Active;
        }

        List<PokerSeat> dealOrder = OrderSeatsLeftOfButton(participants);
        for (int round = 0; round < 2; round++)
        {
            foreach (PokerSeat seat in dealOrder)
            {
                Result<Card> drawResult = DrawCard();
                if (drawResult.IsFailure)
                {
                    return Result.Failure(drawResult.Error);
                }

                seat.AddHoleCard(drawResult.Value);
            }
        }

        PokerSeat smallBlindSeat;
        PokerSeat bigBlindSeat;
        if (participants.Count == 2)
        {
            smallBlindSeat = participants.Single(seat => seat.SeatIndex == ButtonSeat);
            bigBlindSeat = dealOrder[0];
        }
        else
        {
            smallBlindSeat = dealOrder[0];
            bigBlindSeat = dealOrder[1];
        }

        PostBlind(smallBlindSeat, SmallBlind);
        PostBlind(bigBlindSeat, BigBlind);

        HandNumber++;
        Phase = PokerPhase.PreFlop;
        CommunityCards = [];
        LastHandResult = null;
        CurrentBetChips = BigBlind;
        MinRaiseChips = BigBlind;
        ActiveSeatIndex = FindNextActiveSeat(bigBlindSeat.SeatIndex);
        TurnDeadlineUtc = ActiveSeatIndex.HasValue ? nowUtc + turnTimeout : null;
        if (!ActiveSeatIndex.HasValue)
        {
            return RunOutAndResolveShowdown();
        }

        return Result.Success();
    }

    public Result ApplyAction(
        Guid playerId,
        PokerActionKind action,
        long amountChips,
        DateTimeOffset nowUtc,
        TimeSpan turnTimeout)
    {
        if (Phase is PokerPhase.Waiting or PokerPhase.Showdown)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.HandNotInProgress, "No hay una mano activa en la mesa."));
        }

        PokerSeat? seat = FindSeatByPlayer(playerId);
        if (seat is null || !seat.IsInHand)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.PlayerNotActive, "El jugador no participa en la mano actual."));
        }

        if (ActiveSeatIndex != seat.SeatIndex || seat.Status != PokerSeatStatus.Active)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.NotYourTurn, "No es el turno de este jugador."));
        }

        Result actionResult = action switch
        {
            PokerActionKind.Fold => ApplyFold(seat),
            PokerActionKind.Check => ApplyCheck(seat),
            PokerActionKind.Call => ApplyCall(seat),
            PokerActionKind.Bet => ApplyBet(seat, amountChips),
            PokerActionKind.Raise => ApplyRaise(seat, amountChips),
            PokerActionKind.AllIn => ApplyAllIn(seat),
            _ => Result.Failure(new DomainError(PokerTableErrorCodes.InvalidAction, "La acción solicitada no es válida."))
        };
        if (actionResult.IsFailure)
        {
            return actionResult;
        }

        seat.HasActedThisRound = true;
        AdvanceAfterAction(seat.SeatIndex, nowUtc, turnTimeout);
        return Result.Success();
    }

    private static Result ApplyFold(PokerSeat seat)
    {
        seat.Status = PokerSeatStatus.Folded;
        return Result.Success();
    }

    private Result ApplyCheck(PokerSeat seat)
    {
        if (seat.CurrentBetChips != CurrentBetChips)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.CannotCheck, "No se puede pasar porque existe una apuesta pendiente."));
        }

        return Result.Success();
    }

    private Result ApplyCall(PokerSeat seat)
    {
        long toCall = CurrentBetChips - seat.CurrentBetChips;
        if (toCall <= 0)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.NothingToCall, "No hay apuesta pendiente por igualar."));
        }

        return PutChips(seat, Math.Min(toCall, seat.StackChips));
    }

    private Result ApplyBet(PokerSeat seat, long amountChips)
    {
        if (CurrentBetChips != 0)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.CannotBet, "Ya existe una apuesta; use subir (raise)."));
        }

        if (amountChips <= 0)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.InvalidAmount, "El monto de la apuesta debe ser mayor a cero."));
        }

        if (amountChips > seat.StackChips)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.InsufficientChips, "No hay fichas suficientes para la apuesta."));
        }

        bool isAllIn = amountChips == seat.StackChips;
        if (amountChips < BigBlind && !isAllIn)
        {
            return Result.Failure(
                new DomainError(PokerTableErrorCodes.InvalidAmount, "La apuesta mínima es la ciega grande, salvo all-in."));
        }

        Result putResult = PutChips(seat, amountChips);
        if (putResult.IsFailure)
        {
            return putResult;
        }

        CurrentBetChips = seat.CurrentBetChips;
        if (amountChips >= BigBlind)
        {
            MinRaiseChips = amountChips;
        }

        ReopenActionForOthers(seat.SeatIndex);
        return Result.Success();
    }

    private Result ApplyRaise(PokerSeat seat, long amountChips)
    {
        if (CurrentBetChips <= 0)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.CannotRaise, "No hay apuesta previa que se pueda subir."));
        }

        if (amountChips <= CurrentBetChips)
        {
            return Result.Failure(
                new DomainError(PokerTableErrorCodes.InvalidAmount, "El monto debe superar la apuesta actual."));
        }

        long maxTarget = seat.CurrentBetChips + seat.StackChips;
        if (amountChips > maxTarget)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.InsufficientChips, "No hay fichas suficientes para la subida."));
        }

        long increment = amountChips - CurrentBetChips;
        bool isAllIn = amountChips == maxTarget;
        if (increment < MinRaiseChips && !isAllIn)
        {
            return Result.Failure(
                new DomainError(PokerTableErrorCodes.InvalidAmount, "La subida mínima debe respetar la última subida válida."));
        }

        Result putResult = PutChips(seat, amountChips - seat.CurrentBetChips);
        if (putResult.IsFailure)
        {
            return putResult;
        }

        CurrentBetChips = seat.CurrentBetChips;
        if (increment >= MinRaiseChips)
        {
            MinRaiseChips = increment;
        }

        ReopenActionForOthers(seat.SeatIndex);
        return Result.Success();
    }

    private Result ApplyAllIn(PokerSeat seat)
    {
        if (seat.StackChips <= 0)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.InvalidAmount, "El jugador no tiene fichas para ir all-in."));
        }

        long target = seat.CurrentBetChips + seat.StackChips;
        bool isRaise = target > CurrentBetChips;
        long increment = target - CurrentBetChips;
        Result putResult = PutChips(seat, seat.StackChips);
        if (putResult.IsFailure)
        {
            return putResult;
        }

        if (isRaise)
        {
            CurrentBetChips = target;
            if (increment >= MinRaiseChips)
            {
                MinRaiseChips = increment;
            }

            ReopenActionForOthers(seat.SeatIndex);
        }

        return Result.Success();
    }

    private static Result PutChips(PokerSeat seat, long amountChips)
    {
        if (amountChips < 0 || amountChips > seat.StackChips)
        {
            return Result.Failure(new DomainError(PokerTableErrorCodes.InsufficientChips, "No hay fichas suficientes para la acción."));
        }

        seat.StackChips -= amountChips;
        seat.CurrentBetChips += amountChips;
        seat.CommittedThisHandChips += amountChips;
        if (seat.StackChips == 0)
        {
            seat.Status = PokerSeatStatus.AllIn;
        }

        return Result.Success();
    }

    private void ReopenActionForOthers(int actorSeatIndex)
    {
        foreach (PokerSeat seat in Seats)
        {
            if (seat.SeatIndex != actorSeatIndex && seat.IsInHand && seat.Status == PokerSeatStatus.Active)
            {
                seat.HasActedThisRound = false;
            }
        }
    }

    private void AdvanceAfterAction(int actedSeatIndex, DateTimeOffset nowUtc, TimeSpan turnTimeout)
    {
        int liveCount = Seats.Count(seat => seat.IsInHand && seat.Status != PokerSeatStatus.Folded);
        if (liveCount <= 1)
        {
            FinishHandByFold();
            return;
        }

        if (IsBettingRoundComplete())
        {
            AdvanceStreet(nowUtc, turnTimeout);
            return;
        }

        int? nextSeat = FindNextActiveSeat(actedSeatIndex);
        if (!nextSeat.HasValue)
        {
            RunOutAndResolveShowdown();
            return;
        }

        ActiveSeatIndex = nextSeat;
        TurnDeadlineUtc = nowUtc + turnTimeout;
    }

    private bool IsBettingRoundComplete()
    {
        foreach (PokerSeat seat in Seats)
        {
            if (!seat.IsInHand || seat.Status != PokerSeatStatus.Active)
            {
                continue;
            }

            if (!seat.HasActedThisRound || seat.CurrentBetChips != CurrentBetChips)
            {
                return false;
            }
        }

        return true;
    }

    private void AdvanceStreet(DateTimeOffset nowUtc, TimeSpan turnTimeout)
    {
        int cardsToDraw;
        switch (Phase)
        {
            case PokerPhase.PreFlop:
                cardsToDraw = 3;
                Phase = PokerPhase.Flop;
                break;
            case PokerPhase.Flop:
                cardsToDraw = 1;
                Phase = PokerPhase.Turn;
                break;
            case PokerPhase.Turn:
                cardsToDraw = 1;
                Phase = PokerPhase.River;
                break;
            case PokerPhase.River:
                ResolveShowdown();
                return;
            default:
                return;
        }

        List<Card> board = [.. CommunityCards];
        for (int index = 0; index < cardsToDraw; index++)
        {
            Result<Card> drawResult = DrawCard();
            if (drawResult.IsFailure)
            {
                return;
            }

            board.Add(drawResult.Value);
        }

        CommunityCards = Array.AsReadOnly(board.ToArray());
        CurrentBetChips = 0;
        MinRaiseChips = BigBlind;
        foreach (PokerSeat seat in Seats)
        {
            if (!seat.IsInHand)
            {
                continue;
            }

            seat.CurrentBetChips = 0;
            seat.HasActedThisRound = false;
        }

        int activeCount = Seats.Count(seat => seat.IsInHand && seat.Status == PokerSeatStatus.Active);
        if (activeCount <= 1)
        {
            RunOutAndResolveShowdown();
            return;
        }

        int? nextSeat = FindNextActiveSeat(ButtonSeat);
        if (!nextSeat.HasValue)
        {
            RunOutAndResolveShowdown();
            return;
        }

        ActiveSeatIndex = nextSeat;
        TurnDeadlineUtc = nowUtc + turnTimeout;
    }

    private Result RunOutAndResolveShowdown()
    {
        while (CommunityCards.Count < 5)
        {
            Result<Card> drawResult = DrawCard();
            if (drawResult.IsFailure)
            {
                return Result.Failure(drawResult.Error);
            }

            List<Card> board = [.. CommunityCards, drawResult.Value];
            CommunityCards = Array.AsReadOnly(board.ToArray());
        }

        Phase = CommunityCards.Count switch
        {
            3 => PokerPhase.Flop,
            4 => PokerPhase.Turn,
            _ => PokerPhase.River
        };
        return ResolveShowdown();
    }

    private Result ResolveShowdown()
    {
        List<PokerSeat> orderedSeats = OrderedInHandSeats();
        List<PokerContribution> contributions = orderedSeats
            .Select(seat => new PokerContribution(
                seat.PlayerId!.Value,
                seat.CommittedThisHandChips,
                seat.Status == PokerSeatStatus.Folded))
            .ToList();

        Result<IReadOnlyList<PokerPot>> potsResult = PotManager.BuildPots(contributions);
        if (potsResult.IsFailure)
        {
            return Result.Failure(potsResult.Error);
        }

        var hands = new Dictionary<Guid, HandValue>();
        foreach (PokerSeat seat in orderedSeats)
        {
            if (seat.Status == PokerSeatStatus.Folded)
            {
                continue;
            }

            List<Card> cards = [.. seat.HoleCards, .. CommunityCards];
            Result<HandValue> handResult = HandEvaluator.Evaluate(cards);
            if (handResult.IsFailure)
            {
                return Result.Failure(handResult.Error);
            }

            hands[seat.PlayerId!.Value] = handResult.Value;
        }

        Result<IReadOnlyList<PokerPotAward>> awardsResult = PotManager.Distribute(potsResult.Value, hands);
        if (awardsResult.IsFailure)
        {
            return Result.Failure(awardsResult.Error);
        }

        ApplyPayouts(orderedSeats, awardsResult.Value, PokerHandEndReason.Showdown);
        return Result.Success();
    }

    private void FinishHandByFold()
    {
        List<PokerSeat> orderedSeats = OrderedInHandSeats();
        PokerSeat winner = orderedSeats.Single(seat => seat.Status != PokerSeatStatus.Folded);
        long pot = orderedSeats.Sum(seat => seat.CommittedThisHandChips);
        List<PokerPotAward> awards = pot > 0
            ? [new PokerPotAward(winner.PlayerId!.Value, pot, 0)]
            : [];
        ApplyPayouts(orderedSeats, awards, PokerHandEndReason.Fold);
    }

    private void ApplyPayouts(
        List<PokerSeat> orderedSeats,
        IReadOnlyList<PokerPotAward> awards,
        PokerHandEndReason endReason)
    {
        var payouts = new Dictionary<Guid, long>();
        foreach (PokerPotAward award in awards)
        {
            PokerSeat seat = orderedSeats.Single(item => item.PlayerId == award.PlayerId);
            seat.StackChips += award.AmountChips;
            payouts[award.PlayerId] = payouts.TryGetValue(award.PlayerId, out long current)
                ? current + award.AmountChips
                : award.AmountChips;
        }

        PokerNetDelta[] netDeltas = orderedSeats
            .OrderBy(seat => seat.SeatIndex)
            .Select(seat =>
            {
                long payout = payouts.TryGetValue(seat.PlayerId!.Value, out long value) ? value : 0;
                return new PokerNetDelta(seat.PlayerId!.Value, payout - seat.CommittedThisHandChips);
            })
            .ToArray();

        foreach (PokerSeat seat in orderedSeats)
        {
            if (seat.Status == PokerSeatStatus.Folded)
            {
                continue;
            }

            seat.Status = seat.StackChips > 0 ? PokerSeatStatus.Active : PokerSeatStatus.Busted;
        }

        Phase = PokerPhase.Showdown;
        ActiveSeatIndex = null;
        TurnDeadlineUtc = null;
        LastHandResult = new PokerHandResult(
            HandNumber,
            endReason,
            Array.AsReadOnly(awards.ToArray()),
            Array.AsReadOnly(netDeltas));
    }

    private List<PokerSeat> OrderedInHandSeats()
    {
        var seats = new List<PokerSeat>();
        for (int offset = 1; offset <= Seats.Count; offset++)
        {
            int index = (ButtonSeat + offset + Seats.Count) % Seats.Count;
            PokerSeat seat = Seats[index];
            if (seat.IsInHand)
            {
                seats.Add(seat);
            }
        }

        return seats;
    }

    private List<PokerSeat> OrderSeatsLeftOfButton(List<PokerSeat> participants)
    {
        var ordered = new List<PokerSeat>(participants.Count);
        for (int offset = 1; offset <= Seats.Count; offset++)
        {
            int index = (ButtonSeat + offset + Seats.Count) % Seats.Count;
            PokerSeat? seat = participants.FirstOrDefault(item => item.SeatIndex == index);
            if (seat is not null)
            {
                ordered.Add(seat);
            }
        }

        return ordered;
    }

    private int NextOccupiedSeat(int previousSeat, List<PokerSeat> participants)
    {
        for (int offset = 1; offset <= Seats.Count; offset++)
        {
            int index = (previousSeat + offset + Seats.Count) % Seats.Count;
            if (participants.Any(seat => seat.SeatIndex == index))
            {
                return index;
            }
        }

        return participants[0].SeatIndex;
    }

    private int? FindNextActiveSeat(int afterSeatIndex)
    {
        for (int offset = 1; offset <= Seats.Count; offset++)
        {
            int index = (afterSeatIndex + offset + Seats.Count) % Seats.Count;
            PokerSeat seat = Seats[index];
            if (seat.IsInHand && seat.Status == PokerSeatStatus.Active)
            {
                return index;
            }
        }

        return null;
    }

    private static void PostBlind(PokerSeat seat, long blindAmount)
    {
        long posted = Math.Min(blindAmount, seat.StackChips);
        PutChips(seat, posted);
    }

    private Result<Card> DrawCard()
    {
        if (_deck is null)
        {
            return Result.Failure<Card>(new DomainError(PokerTableErrorCodes.InvalidDeck, "No hay mazo activo para repartir."));
        }

        Result<(Card Card, Deck RemainingDeck)> drawResult = _deck.DrawOne();
        if (drawResult.IsFailure)
        {
            return Result.Failure<Card>(drawResult.Error);
        }

        _deck = drawResult.Value.RemainingDeck;
        return Result.Success(drawResult.Value.Card);
    }
}
