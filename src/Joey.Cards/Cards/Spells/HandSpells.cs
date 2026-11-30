namespace Joey.Cards;

// "Both players must discard their entire hands and draw the same number of cards that they
// discarded from their respective Decks."
[CardId(1221)]
public sealed class CardDestruction : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.HandCount(ctx.Opponent) > 0;

    // The CPU refreshes a hand it cannot use while the opponent holds more cards.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.HandCount(ctx.Opponent) >= 3 && ctx.Board.HandCount(ctx.Opponent) > ctx.Board.HandCount(ctx.Owner);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        int mine = ctx.Board.HandCount(ctx.Owner), theirs = ctx.Board.HandCount(ctx.Opponent);
        yield return ctx.DiscardHand(ctx.Owner);
        yield return ctx.DiscardHand(ctx.Opponent);
        if (mine > 0) yield return ctx.Draw(ctx.Owner, mine);
        if (theirs > 0) yield return ctx.Draw(ctx.Opponent, theirs);
    }
}

// "Draw 3 cards from your Deck, then discard any 2 cards from your hand."
[CardId(968)]
public sealed class GracefulCharity : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.DeckCount(ctx.Owner) >= 3;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.Draw(ctx.Owner, 3);
        // The CPU discards its weakest monsters first, then the rest.
        var discards = ctx.ChooseFromHand(_ => true, 2, 2, card => card.IsMonster ? 5000 - card.Attack : 0);
        yield return discards;
        foreach (var card in discards.Chosen) yield return ctx.Discard(card);
    }
}

// "Pay 1000 Life Points to look at your opponent's hand. Select 1 card and discard it to the Graveyard."
[CardId(1070)]
public sealed class Confiscation : SpellCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.LifePoints[ctx.Owner] > 1000 && ctx.Board.HandCount(ctx.Opponent) > 0;

    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.LifePoints[ctx.Owner] > 3000;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.LoseLifePoints(1000).OnActivation();
        var pick = new ChooseFromZone(ctx.Owner, ctx.Opponent, CardZone.Hand, _ => true, 1, 1,
            card => card.IsMonster ? card.Attack : 2500);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.Discard(card);
    }
}

// "Pay 1000 Life Points. Randomly select and discard 1 card from your opponent's hand. Your
// opponent then selects and discards another card from his/her hand."
[CardId(1071)]
public sealed class DelinquentDuo : SpellCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.LifePoints[ctx.Owner] > 1000 && ctx.Board.HandCount(ctx.Opponent) > 0;

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.LifePoints[ctx.Owner] > 3000 && ctx.Board.HandCount(ctx.Opponent) >= 2;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.LoseLifePoints(1000).OnActivation();
        yield return ctx.DiscardRandomFromHand(ctx.Opponent, 1);
        // The opponent (when CPU) gives up its weakest card.
        var pick = ctx.ChooseFromHandOf(ctx.Opponent, _ => true, 1, 1, card => card.IsMonster ? 5000 - card.Attack : 0);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.Discard(card);
    }
}

// "Take 1 "Polymerization" from your Deck and add it your hand. The Deck is then shuffled."
[CardId(1040)]
public sealed class FusionSage : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.DeckCount(ctx.Owner) > 0;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseFromDeck(card => card.IsSpell && card.Name == "Polymerization", 1, 1, _ => 0);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.AddToHand(card);
        yield return ctx.ShuffleDeck(ctx.Owner);
    }
}

// "Look at your opponent's hand, then select 1 card and return it to his/her Deck. The Deck is then shuffled."
[CardId(1077)]
public sealed class TheForcefulSentry : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.HandCount(ctx.Opponent) > 0;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = new ChooseFromZone(ctx.Owner, ctx.Opponent, CardZone.Hand, _ => true, 1, 1,
            card => card.IsMonster ? card.Attack : 2500);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.ReturnHandCardToDeck(card);
        yield return ctx.ShuffleDeck(ctx.Opponent);
    }
}
