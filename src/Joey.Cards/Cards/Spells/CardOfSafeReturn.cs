namespace Joey.Cards;

// "When a monster is Special Summoned to the field from your Graveyard, you can draw 1 card from your Deck."
// Hypothesis: "your Graveyard" is the controller's own; the monster's new side does not matter.
[CardId(1429)]
public sealed class CardOfSafeReturn : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e is not { Kind: DuelEventKind.MonsterSummoned, SpecialSummon: true, SummonedFrom: CardZone.Graveyard } ||
            e.Side != ctx.Owner || ctx.Board.DeckCount(ctx.Owner) == 0) yield break;
        var draw = ctx.Confirm().OnActivation(); // asked when it joins the chain (replay 30/11)
        yield return draw;
        if (draw.Accepted) yield return ctx.Draw(ctx.Owner);
    }
}
