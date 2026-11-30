using Core.Gaming.Contracts;

namespace Games.Poker.Application;

public interface IPokerTableSession : IGameSession
{
    int MaxSeats { get; }
}
