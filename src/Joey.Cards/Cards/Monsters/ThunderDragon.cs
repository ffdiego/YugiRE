namespace Joey.Cards;

// "Discard this card from your hand to the Graveyard to add up to 2 "Thunder Dragon" from your Deck to your hand.
// Then shuffle your Deck. This effect can only be activated during your Main Phase."
// Native availability 0057F930: only that the card is in the hand. Primary 00585730: state 0x80 sets a count of 2;
// 0x7F adds the first Thunder Dragon of the Deck to the hand without a choice (00576050, 0x1A8 = 424); with one more in
// the Deck (00599E30) a human is asked dlg 0x1C, the CPU always takes it (DAT_00A558B4). State 100 shuffles the Deck
// (command 0x60) on every path. When no copy was found (state 0x6F) the native also calls 005BCF20 (005BCC70 type 7)
// for the opponent, probably showing them the Deck; not reproduced.
[CardId(424)]
public sealed class ThunderDragon : EffectMonster
{
    public override bool ActivatesFromHand => true;

    public override bool CanActivate(EffectContext ctx) => true;

    // Choice, not native: the CPU discards it while fewer than 2 Thunder Dragons are visible outside its hand
    // (its own Graveyard, banished cards and field), so copies may still be in its Deck.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.GraveyardOf(ctx.Owner).Count(IsThunderDragon) + ctx.Board.BanishedOf(ctx.Owner).Count(IsThunderDragon) +
        ctx.Board.MonstersOf(ctx.Owner).Count(monster => IsThunderDragon(monster.Card)) < 2;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var first = ctx.AddFirstFromDeck(IsThunderDragon);
        yield return first;
        if (first.Added && first.Remaining > 0)
        {
            var more = new Confirm(ctx.Owner) { Question = "Add @3Thunder Dragon@0 from the @2Deck@0 to your hand as well?" };
            yield return more;
            if (more.Accepted) yield return ctx.AddFirstFromDeck(IsThunderDragon);
        }
        yield return ctx.ShuffleDeck(ctx.Owner);
    }

    private static bool IsThunderDragon(CardInfo card) => card.Name == "Thunder Dragon";
}
