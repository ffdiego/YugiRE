namespace Joey.Cards;

// "Select 5 cards from your Deck and show them to your opponent. Your opponent must select 1 card that will be added
// to your hand. Discard the remaining cards to the Graveyard."
// Native 00589EB0 (RE/docs/evidence/c-batch-1211b.txt), availability 00581600 (5 or more cards in the Deck):
// 0x80 dlg 0x2B for the human, 0x7F the Deck list (0040C940 mode 0xB), 0x7D the opponent picks among the 5
// (005BCFE0), 0x7C the human owner is told the pick (dlg 0x108), 0x7B it goes to the hand, 0x7A the other 4 go to the
// Graveyard (00578BB0), 100 the Deck is shuffled (command 0x60).
[CardId(1081)]
public sealed class PainfulChoice : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.DeckCount(ctx.Owner) >= 5;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        // The CPU shows its 5 strongest cards; the opponent's CPU hands over the weakest of them.
        var five = new ChooseFromZone(ctx.Owner, ctx.Owner, CardZone.Deck, _ => true, 5, 5,
            card => card.IsMonster ? card.Attack : 2000) { Prompt = "Select 5 cards from your Deck." };
        yield return five;
        if (five.Chosen.Count != 5) yield break;
        var taken = new ChooseFromZone(ctx.Opponent, ctx.Owner, CardZone.Deck, _ => true, 1, 1,
            card => card.IsMonster ? -card.Attack : -2000) { Among = five.Chosen, Prompt = ChooseMonster.SilentPick };
        yield return taken;
        if (taken.Chosen is not [var kept]) yield break;
        yield return ctx.Announce($"Your opponent selected \"@2{kept.Card.Name}@0\".");
        yield return ctx.AddToHand(kept);
        foreach (var card in five.Chosen.Where(card => card != kept)) yield return ctx.SendFromDeckToGraveyard(card);
        yield return ctx.ShuffleDeck(ctx.Owner);
    }
}
