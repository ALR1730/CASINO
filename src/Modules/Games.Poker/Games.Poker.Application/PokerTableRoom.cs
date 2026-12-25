using System.Collections.Concurrent;
using Core.Contracts.V1;
using Core.Domain;
using Games.Poker.Domain;

namespace Games.Poker.Application;

public sealed class PokerRoomManager
{
    private readonly ConcurrentDictionary<Guid, PokerTableRoom> _rooms = new();
    private readonly IPokerDeckFactory _deckFactory;
    private readonly IPokerLedgerBridge _ledgerBridge;
    private readonly TimeProvider _timeProvider;
    private readonly PokerTableConfig _config;

    public PokerRoomManager(
        IPokerDeckFactory deckFactory,
        IPokerLedgerBridge ledgerBridge,
        TimeProvider timeProvider,
        PokerTableConfig config)
    {
        _deckFactory = deckFactory;
        _ledgerBridge = ledgerBridge;
        _timeProvider = timeProvider;
        _config = config;
    }

    public IReadOnlyCollection<PokerTableRoom> Rooms => _rooms.Values.ToArray();

    public PokerTableRoom GetOrCreate(Guid tableId, string gameMode) =>
        _rooms.GetOrAdd(tableId, id => new PokerTableRoom(id, gameMode, _deckFactory, _ledgerBridge, _timeProvider, _config));

    public bool TryGet(Guid tableId, out PokerTableRoom? room) => _rooms.TryGetValue(tableId, out room);
}

public sealed class PokerTableRoom : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly PokerTable _table;
    private readonly IPokerDeckFactory _deckFactory;
    private readonly IPokerLedgerBridge _ledgerBridge;
    private readonly TimeProvider _timeProvider;
    private readonly PokerTableConfig _config;
    private readonly Dictionary<Guid, Guid> _sessionsByPlayer = new();
    private readonly Dictionary<(Guid PlayerId, Guid IdempotencyKey), PokerRoomActionOutcome> _processedActions = new();
    private PendingSettlement? _pendingSettlement;
    private long _settledHandNumber;

    public PokerTableRoom(
        Guid tableId,
        string gameMode,
        IPokerDeckFactory deckFactory,
        IPokerLedgerBridge ledgerBridge,
        TimeProvider timeProvider,
        PokerTableConfig? config = null)
    {
        if (tableId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de mesa es obligatorio.", nameof(tableId));
        }

        GameMode = string.IsNullOrWhiteSpace(gameMode) ? "SOCIAL_CASH" : gameMode.Trim().ToUpperInvariant();
        _deckFactory = deckFactory;
        _ledgerBridge = ledgerBridge;
        _timeProvider = timeProvider;
        _config = config ?? PokerTableConfig.Default;
        _table = new PokerTable(tableId, _config.SmallBlindChips, _config.BigBlindChips, _config.MaxSeats);
    }

    public Guid TableId => _table.TableId;

    public void Dispose()
    {
        _gate.Dispose();
        GC.SuppressFinalize(this);
    }

    public string GameMode { get; }

    public PokerPhase Phase => _table.Phase;

    public long HandNumber => _table.HandNumber;

    public PokerHandResult? LastTimedOutHandResult { get; private set; }

    public int? ActiveSeatIndex => _table.ActiveSeatIndex;

    public DateTimeOffset? TurnDeadlineUtc => _table.TurnDeadlineUtc;

    public long TotalPotChips => _table.TotalPotChips;

    public async Task<Result<PokerRoomJoinOutcome>> JoinAsync(
        Guid playerId,
        string displayName,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _ = await FlushPendingSettlementLockedAsync(cancellationToken).ConfigureAwait(false);

            PokerSeat? existing = _table.FindSeatByPlayer(playerId);
            if (existing is not null)
            {
                _table.SetConnected(playerId, true);
                _sessionsByPlayer[playerId] = sessionId;
                bool startedOnReconnect = TryStartHandIfWaiting();
                return Result.Success(new PokerRoomJoinOutcome(existing.SeatIndex, IsReconnect: true, startedOnReconnect));
            }

            if (!_table.Seats.Any(seat => seat.PlayerId is null))
            {
                return Result.Failure<PokerRoomJoinOutcome>(
                    new DomainError(PokerTableErrorCodes.TableFull, "La mesa está completa."));
            }

            string buyInKey = $"poker:buyin:{TableId:N}:{sessionId:N}:{playerId:N}";
            Result buyIn = await _ledgerBridge
                .BuyInAsync(TableId, playerId, _config.BuyInChips, buyInKey, cancellationToken)
                .ConfigureAwait(false);
            if (buyIn.IsFailure)
            {
                return Result.Failure<PokerRoomJoinOutcome>(buyIn.Error);
            }

            Result<int> joined = _table.JoinSeat(playerId, displayName, _config.BuyInChips);
            if (joined.IsFailure)
            {
                _ = await _ledgerBridge
                    .CashOutAsync(
                        TableId,
                        playerId,
                        _config.BuyInChips,
                        $"poker:buyin-compensation:{TableId:N}:{sessionId:N}:{playerId:N}",
                        cancellationToken)
                    .ConfigureAwait(false);
                return Result.Failure<PokerRoomJoinOutcome>(joined.Error);
            }

            _sessionsByPlayer[playerId] = sessionId;
            bool started = TryStartHandIfWaiting();
            return Result.Success(new PokerRoomJoinOutcome(joined.Value, IsReconnect: false, started));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<Result<PokerRoomActionOutcome>> ActAsync(
        Guid playerId,
        PokerActionKind action,
        long amountChips,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (idempotencyKey == Guid.Empty)
        {
            return Result.Failure<PokerRoomActionOutcome>(
                new DomainError(PokerRoomErrorCodes.InvalidIdempotencyKey, "La acción requiere idempotencyKey."));
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_processedActions.TryGetValue((playerId, idempotencyKey), out PokerRoomActionOutcome? cached))
            {
                bool replaySettled = await FlushPendingSettlementLockedAsync(cancellationToken).ConfigureAwait(false);
                return Result.Success(cached with { IsReplay = true, SettlementPending = !replaySettled && _pendingSettlement is not null });
            }

            _ = await FlushPendingSettlementLockedAsync(cancellationToken).ConfigureAwait(false);

            PokerHandResult? previousHandResult = _table.LastHandResult;
            Result applied = _table.ApplyAction(
                playerId,
                action,
                amountChips,
                _timeProvider.GetUtcNow(),
                _config.TurnTimeout);
            if (applied.IsFailure)
            {
                return Result.Failure<PokerRoomActionOutcome>(applied.Error);
            }

            PokerHandResult? handResult = _table.LastHandResult;
            bool handCompleted = handResult is not null && !ReferenceEquals(handResult, previousHandResult);
            bool settlementPending = false;
            if (handCompleted)
            {
                bool settled = await SettleResultLockedAsync(handResult!, cancellationToken).ConfigureAwait(false);
                settlementPending = !settled;
            }

            PokerRoomActionOutcome outcome = new(
                IsReplay: false,
                HandCompleted: handCompleted,
                SettlementPending: settlementPending,
                HandResult: handCompleted ? handResult : null);
            _processedActions[(playerId, idempotencyKey)] = outcome;
            return Result.Success(outcome);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<Result> LeaveAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _ = await FlushPendingSettlementLockedAsync(cancellationToken).ConfigureAwait(false);

            PokerSeat? seat = _table.FindSeatByPlayer(playerId);
            if (seat is null)
            {
                return Result.Failure(new DomainError(PokerTableErrorCodes.SeatNotFound, "El jugador no está sentado en la mesa."));
            }

            if (seat.IsInHand && _table.Phase is PokerPhase.PreFlop or PokerPhase.Flop or PokerPhase.Turn or PokerPhase.River)
            {
                return Result.Failure(
                    new DomainError(PokerTableErrorCodes.CannotLeaveDuringHand, "No se puede abandonar la mesa durante una mano activa."));
            }

            long stackToCashOut = seat.StackChips;
            if (stackToCashOut > 0)
            {
                Guid sessionId = _sessionsByPlayer.TryGetValue(playerId, out Guid currentSession) ? currentSession : Guid.Empty;
                string cashOutKey = $"poker:cashout:{TableId:N}:{sessionId:N}:{playerId:N}";
                Result cashOut = await _ledgerBridge
                    .CashOutAsync(TableId, playerId, stackToCashOut, cashOutKey, cancellationToken)
                    .ConfigureAwait(false);
                if (cashOut.IsFailure)
                {
                    return cashOut;
                }
            }

            Result removed = _table.RemoveSeat(playerId);
            if (removed.IsFailure)
            {
                return removed;
            }

            _sessionsByPlayer.Remove(playerId);
            foreach (var key in _processedActions.Keys.Where(key => key.PlayerId == playerId).ToArray())
            {
                _processedActions.Remove(key);
            }

            return Result.Success();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<Result> SetConnectedAsync(Guid playerId, bool isConnected, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return _table.SetConnected(playerId, isConnected);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<Result<bool>> StartNextHandAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            bool settled = await FlushPendingSettlementLockedAsync(cancellationToken).ConfigureAwait(false);
            if (!settled)
            {
                return Result.Failure<bool>(
                    new DomainError(PokerRoomErrorCodes.SettlementPending, "La liquidación de la mano anterior sigue pendiente."));
            }

            if (_table.Phase is PokerPhase.PreFlop or PokerPhase.Flop or PokerPhase.Turn or PokerPhase.River)
            {
                return Result.Success(false);
            }

            Result started = _table.StartHand(
                () => _deckFactory.CreateShuffled(),
                _timeProvider.GetUtcNow(),
                _config.TurnTimeout);
            return started.IsSuccess
                ? Result.Success(true)
                : Result.Failure<bool>(started.Error);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<Result<bool>> AdjustTimedOutTurnAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            LastTimedOutHandResult = null;
            _ = await FlushPendingSettlementLockedAsync(cancellationToken).ConfigureAwait(false);
            if (!_table.ActiveSeatIndex.HasValue || !_table.TurnDeadlineUtc.HasValue)
            {
                return Result.Success(false);
            }

            DateTimeOffset now = _timeProvider.GetUtcNow();
            if (now < _table.TurnDeadlineUtc.Value)
            {
                return Result.Success(false);
            }

            PokerSeat activeSeat = _table.Seats[_table.ActiveSeatIndex.Value];
            if (activeSeat.PlayerId is null)
            {
                return Result.Success(false);
            }

            PokerActionKind timeoutAction = activeSeat.CurrentBetChips == _table.CurrentBetChips
                ? PokerActionKind.Check
                : PokerActionKind.Fold;
            PokerHandResult? previousHandResult = _table.LastHandResult;
            Result applied = _table.ApplyAction(activeSeat.PlayerId.Value, timeoutAction, 0, now, _config.TurnTimeout);
            if (applied.IsFailure)
            {
                return Result.Failure<bool>(applied.Error);
            }

            if (_table.LastHandResult is not null && !ReferenceEquals(_table.LastHandResult, previousHandResult))
            {
                LastTimedOutHandResult = _table.LastHandResult;
                _ = await SettleResultLockedAsync(_table.LastHandResult, cancellationToken).ConfigureAwait(false);
            }

            return Result.Success(true);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> FlushPendingSettlementAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await FlushPendingSettlementLockedAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<TableStateSnapshotEvent> GetSnapshotAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            PokerSeat? localSeat = _table.FindSeatByPlayer(playerId);
            string[] localHoleCards = localSeat is null
                ? []
                : localSeat.HoleCards.Select(card => card.ToNotation()).ToArray();
            SeatSnapshotDto[] seats = _table.Seats
                .Select(seat => new SeatSnapshotDto(
                    seat.SeatIndex,
                    seat.PlayerId ?? Guid.Empty,
                    seat.DisplayName,
                    seat.StackChips,
                    seat.CurrentBetChips,
                    MapSeatStatus(seat),
                    seat.HoleCards.Count > 0))
                .ToArray();

            return new TableStateSnapshotEvent(
                TableId,
                _table.HandNumber,
                MapPhase(_table.Phase),
                _table.TotalPotChips,
                _table.CommunityCards.Select(card => card.ToNotation()).ToArray(),
                localHoleCards,
                _table.ActiveSeatIndex,
                _table.TurnDeadlineUtc,
                seats);
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool TryStartHandIfWaiting()
    {
        if (_table.Phase != PokerPhase.Waiting)
        {
            return false;
        }

        Result started = _table.StartHand(
            () => _deckFactory.CreateShuffled(),
            _timeProvider.GetUtcNow(),
            _config.TurnTimeout);
        return started.IsSuccess;
    }

    private async Task<bool> SettleResultLockedAsync(PokerHandResult result, CancellationToken cancellationToken)
    {
        if (result.HandNumber <= _settledHandNumber)
        {
            return true;
        }

        _pendingSettlement ??= new PendingSettlement(result.HandNumber, result.NetDeltas);
        return await FlushPendingSettlementLockedAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> FlushPendingSettlementLockedAsync(CancellationToken cancellationToken)
    {
        if (_pendingSettlement is null)
        {
            return true;
        }

        Dictionary<Guid, long> deltas = _pendingSettlement.NetDeltas.ToDictionary(item => item.PlayerId, item => item.DeltaChips);
        string key = $"poker:settle:{TableId:N}:{_pendingSettlement.HandNumber}";
        Result settled = await _ledgerBridge
            .SettleHandAsync(TableId, _pendingSettlement.HandNumber, deltas, key, cancellationToken)
            .ConfigureAwait(false);
        if (settled.IsFailure)
        {
            return false;
        }

        _settledHandNumber = _pendingSettlement.HandNumber;
        _pendingSettlement = null;
        return true;
    }

    private static string MapPhase(PokerPhase phase) => phase switch
    {
        PokerPhase.Waiting => "WAITING",
        PokerPhase.PreFlop => "PRE_FLOP",
        PokerPhase.Flop => "FLOP",
        PokerPhase.Turn => "TURN",
        PokerPhase.River => "RIVER",
        _ => "SHOWDOWN"
    };

    private static string MapSeatStatus(PokerSeat seat)
    {
        if (seat.PlayerId is null)
        {
            return "EMPTY";
        }

        if (!seat.IsConnected)
        {
            return "DISCONNECTED";
        }

        return seat.Status switch
        {
            PokerSeatStatus.Folded => "FOLDED",
            PokerSeatStatus.AllIn => "ALL_IN",
            PokerSeatStatus.Busted => "BUSTED",
            _ => "ACTIVE"
        };
    }

    private sealed record PendingSettlement(long HandNumber, IReadOnlyList<PokerNetDelta> NetDeltas);
}
