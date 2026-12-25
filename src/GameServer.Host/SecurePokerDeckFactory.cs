using System.Security.Cryptography;
using Core.Domain;
using Games.Poker.Application;
using Games.Poker.Domain;

namespace GameServer.Host;

internal sealed class SecurePokerDeckFactory : IPokerDeckFactory
{
    public Deck CreateShuffled()
    {
        Result<Deck> shuffled = Deck.CreateStandard().Shuffle(bound => RandomNumberGenerator.GetInt32(bound));
        return shuffled.IsSuccess
            ? shuffled.Value
            : throw new InvalidOperationException($"No se pudo barajar el mazo: {shuffled.Error.Code}.");
    }
}
