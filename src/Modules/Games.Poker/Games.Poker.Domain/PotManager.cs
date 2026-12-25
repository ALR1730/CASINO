using Core.Domain;

namespace Games.Poker.Domain;

public sealed record PokerContribution(Guid PlayerId, long AmountChips, bool IsFolded);

public sealed record PokerPot(int Index, long AmountChips, IReadOnlyList<Guid> EligiblePlayerIds);

public sealed record PokerPotAward(Guid PlayerId, long AmountChips, int PotIndex);

public static class PotManager
{
    public static Result<IReadOnlyList<PokerPot>> BuildPots(IReadOnlyList<PokerContribution> contributions)
    {
        if (contributions is null)
        {
            return Result.Failure<IReadOnlyList<PokerPot>>(
                new DomainError(PokerTableErrorCodes.InvalidContribution, "Las contribuciones de la mano son obligatorias."));
        }

        var seenPlayers = new HashSet<Guid>();
        long[] levels = new long[contributions.Count];
        int levelCount = 0;
        foreach (PokerContribution contribution in contributions)
        {
            if (contribution.PlayerId == Guid.Empty || contribution.AmountChips < 0)
            {
                return Result.Failure<IReadOnlyList<PokerPot>>(
                    new DomainError(PokerTableErrorCodes.InvalidContribution, "La contribución contiene un jugador o monto inválido."));
            }

            if (!seenPlayers.Add(contribution.PlayerId))
            {
                return Result.Failure<IReadOnlyList<PokerPot>>(
                    new DomainError(PokerTableErrorCodes.DuplicateContribution, "Un jugador no puede aportar dos veces a la misma mano."));
            }

            if (contribution.AmountChips == 0)
            {
                continue;
            }

            if (Array.IndexOf(levels, contribution.AmountChips, 0, levelCount) < 0)
            {
                levels[levelCount++] = contribution.AmountChips;
            }
        }

        if (levelCount == 0)
        {
            return Result.Success<IReadOnlyList<PokerPot>>([]);
        }

        Array.Sort(levels, 0, levelCount);
        var pots = new List<PokerPot>();
        long previousLevel = 0;
        for (int levelIndex = 0; levelIndex < levelCount; levelIndex++)
        {
            long level = levels[levelIndex];
            int contributorCount = 0;
            var eligible = new List<Guid>();
            foreach (PokerContribution contribution in contributions)
            {
                if (contribution.AmountChips < level)
                {
                    continue;
                }

                contributorCount++;
                if (!contribution.IsFolded)
                {
                    eligible.Add(contribution.PlayerId);
                }
            }

            long layerAmount = (level - previousLevel) * contributorCount;
            previousLevel = level;
            if (layerAmount <= 0)
            {
                continue;
            }

            if (eligible.Count == 0)
            {
                if (pots.Count == 0)
                {
                    return Result.Failure<IReadOnlyList<PokerPot>>(
                        new DomainError(PokerTableErrorCodes.NoEligiblePotWinner, "No existe ningún jugador elegible para el pozo."));
                }

                PokerPot previousPot = pots[^1];
                pots[^1] = previousPot with { AmountChips = previousPot.AmountChips + layerAmount };
                continue;
            }

            if (pots.Count > 0 && pots[^1].EligiblePlayerIds.SequenceEqual(eligible))
            {
                PokerPot previousPot = pots[^1];
                pots[^1] = previousPot with { AmountChips = previousPot.AmountChips + layerAmount };
                continue;
            }

            pots.Add(new PokerPot(pots.Count, layerAmount, Array.AsReadOnly(eligible.ToArray())));
        }

        return Result.Success<IReadOnlyList<PokerPot>>(pots);
    }

    public static Result<IReadOnlyList<PokerPotAward>> Distribute(
        IReadOnlyList<PokerPot> pots,
        IReadOnlyDictionary<Guid, HandValue> hands)
    {
        if (pots is null || hands is null)
        {
            return Result.Failure<IReadOnlyList<PokerPotAward>>(
                new DomainError(PokerTableErrorCodes.InvalidPokerState, "Los pozos y las manos son obligatorios para repartir."));
        }

        List<PokerPotAward> awards = [];
        foreach (PokerPot pot in pots)
        {
            if (pot.AmountChips < 0 || pot.EligiblePlayerIds.Count == 0)
            {
                return Result.Failure<IReadOnlyList<PokerPotAward>>(
                    new DomainError(PokerTableErrorCodes.InvalidPokerState, "El pozo contiene un monto o jugadores elegibles inválidos."));
            }

            if (pot.AmountChips == 0)
            {
                continue;
            }

            HandValue? best = null;
            List<Guid> winners = [];
            foreach (Guid playerId in pot.EligiblePlayerIds)
            {
                if (!hands.TryGetValue(playerId, out HandValue? hand))
                {
                    return Result.Failure<IReadOnlyList<PokerPotAward>>(
                        new DomainError(PokerTableErrorCodes.MissingHandEvaluation, "Falta la evaluación de uno de los jugadores elegibles."));
                }

                if (best is null)
                {
                    best = hand;
                    winners.Add(playerId);
                    continue;
                }

                int comparison = hand.CompareTo(best);
                if (comparison > 0)
                {
                    best = hand;
                    winners.Clear();
                    winners.Add(playerId);
                }
                else if (comparison == 0)
                {
                    winners.Add(playerId);
                }
            }

            long baseShare = pot.AmountChips / winners.Count;
            long remainder = pot.AmountChips % winners.Count;
            for (int winnerIndex = 0; winnerIndex < winners.Count; winnerIndex++)
            {
                long award = baseShare + (winnerIndex < remainder ? 1 : 0);
                if (award > 0)
                {
                    awards.Add(new PokerPotAward(winners[winnerIndex], award, pot.Index));
                }
            }
        }

        return Result.Success<IReadOnlyList<PokerPotAward>>(awards);
    }
}
