namespace Games.Poker.Domain;

public enum PokerPhase
{
    Waiting = 0,
    PreFlop = 1,
    Flop = 2,
    Turn = 3,
    River = 4,
    Showdown = 5
}

public enum PokerSeatStatus
{
    Empty = 0,
    Active = 1,
    Folded = 2,
    AllIn = 3,
    Busted = 4
}

public enum PokerActionKind
{
    Fold = 0,
    Check = 1,
    Call = 2,
    Bet = 3,
    Raise = 4,
    AllIn = 5
}

public enum PokerHandEndReason
{
    Fold = 0,
    Showdown = 1
}

public static class PokerTableErrorCodes
{
    public const string InvalidHandCardCount = "INVALID_HAND_CARD_COUNT";
    public const string DuplicateCardInHand = "DUPLICATE_CARD_IN_HAND";
    public const string InvalidContribution = "INVALID_CONTRIBUTION";
    public const string DuplicateContribution = "DUPLICATE_CONTRIBUTION";
    public const string NoEligiblePotWinner = "NO_ELIGIBLE_POT_WINNER";
    public const string InvalidPokerState = "INVALID_POKER_STATE";
    public const string MissingHandEvaluation = "MISSING_HAND_EVALUATION";
    public const string TableNotFound = "TABLE_NOT_FOUND";
    public const string SeatNotFound = "SEAT_NOT_FOUND";
    public const string TableFull = "TABLE_FULL";
    public const string PlayerAlreadySeated = "PLAYER_ALREADY_SEATED";
    public const string InvalidBuyIn = "INVALID_BUY_IN";
    public const string NotEnoughPlayers = "NOT_ENOUGH_PLAYERS";
    public const string HandAlreadyInProgress = "HAND_ALREADY_IN_PROGRESS";
    public const string HandNotInProgress = "HAND_NOT_IN_PROGRESS";
    public const string NotYourTurn = "NOT_YOUR_TURN";
    public const string PlayerNotActive = "PLAYER_NOT_ACTIVE";
    public const string InvalidAction = "INVALID_ACTION";
    public const string InvalidAmount = "INVALID_AMOUNT";
    public const string NothingToCall = "NOTHING_TO_CALL";
    public const string CannotCheck = "CANNOT_CHECK";
    public const string CannotBet = "CANNOT_BET";
    public const string CannotRaise = "CANNOT_RAISE";
    public const string InsufficientChips = "INSUFFICIENT_CHIPS";
    public const string CannotLeaveDuringHand = "CANNOT_LEAVE_DURING_HAND";
    public const string InvalidDeck = "INVALID_DECK";
}
