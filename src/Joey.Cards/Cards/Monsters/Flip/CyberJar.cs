namespace Joey.Cards;

// "FLIP: Destroys all monsters on the field (including this monster). Both players then pick up (not Draw) 5 cards
// from the top of their respective Decks and show the cards to each other. Immediately Special Summon any Monster
// Cards of Level 4 or lower among them on the field in face-up Attack Position or face-down Defense Position. The
// rest of the cards picked up are placed in the players' hands."
// Native order (chainlink replay 141-188): the destructions, then per card a show (075/020) and either a 061 (hand) or
// the Special Summon (070); the turn player's Deck first.
[CardId(1106)]
public sealed class CyberJar : FlipMonster
{
    private static bool Summonable(CardInfo card) =>
        card.IsMonster && card.Level is >= 1 and <= 4 && card.CanBeSpecialSummoned && !card.RequiresSpecialSummon;

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        foreach (var monster in ctx.Board.Monsters) yield return ctx.Destroy(monster);
        foreach (int side in new[] { ctx.Board.ActivePlayer, 1 - ctx.Board.ActivePlayer })
            for (int i = 0; i < 5; i++)
            {
                var pick = new PickUpTopCard(side, Summonable);
                yield return pick;
                if (pick.Candidate is { } card) yield return ctx.SpecialSummonAskingPosition(card, defenseFaceDown: true);
            }
        // The face-down monsters swap zones first (chainlink 189: 0AE for the side with two), then both hands are shuffled
        yield return new ShuffleFaceDownMonsters(ctx.Board.ActivePlayer);
        yield return new ShuffleFaceDownMonsters(1 - ctx.Board.ActivePlayer);
        // Both hands are shuffled afterwards (chainlink 190-191: 0C6 for each side, the turn player first).
        yield return new ShuffleHand(ctx.Board.ActivePlayer);
        yield return new ShuffleHand(1 - ctx.Board.ActivePlayer);
    }
}
