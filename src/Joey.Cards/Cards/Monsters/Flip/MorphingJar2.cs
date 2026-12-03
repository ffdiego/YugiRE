namespace Joey.Cards;

// "FLIP: Return all Monster Cards on the field to their respective Decks and shuffle them.
// You and your opponent then pick up cards until you both have the same number of Monster
// Cards (Level 4 or lower) that were returned to each Deck. Special Summon the monsters on
// the field in face-down Defense Position. Any other cards picked up are discarded to the Graveyard."
[CardId(1163)]
public sealed class MorphingJar2 : FlipMonster
{
    private static bool Summonable(CardInfo card) =>
        card.IsMonster && card.Level is >= 1 and <= 4 && card.CanBeSpecialSummoned && !card.RequiresSpecialSummon;

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        int[] returned = [0, 0];
        foreach (var monster in ctx.Board.Monsters)
        {
            // The flipped Jar itself stays and is destroyed by the battle (esgota-cartas-2 428-445: 07C of its slot, one summon per side).
            if (ctx.SelfOnField is { } self && (self.Side, self.Slot) == (monster.Side, monster.Slot)) continue;
            var back = ctx.ReturnToDeck(monster);
            yield return back;
            if (back.ToMainDeck && Summonable(monster.Card)) returned[back.Owner]++; // only the Level 4 or lower ones count (relinquished 862-926: a Level 6 returned adds nothing)
        }
        for (int side = 0; side < 2; side++)
            if (returned[side] > 0) yield return ctx.ShuffleDeck(side);
        for (int side = 0; side < 2; side++)
            if (returned[side] > 0) yield return new ExcavateUntilMonsters(side, returned[side], Summonable);
        // Monsters Set by the effect swap zones, like after Cyber Jar (the maintainer observed it for Morphing Jar).
        for (int side = 0; side < 2; side++) yield return new ShuffleFaceDownMonsters(side);
    }
}
