namespace Joey.Cards;

// "Offer 1 of your monsters on the field as a Tribute (excluding this monster) during each of your
// Standby Phases. If you cannot, this card is destroyed."
[CardId(1431)]
public sealed class TheUnfriendlyAmazon : EffectMonster
{
    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfOnField is not { } self) yield break;
        if (!ctx.CanTribute || !ctx.Board.MonstersOf(ctx.Owner).Any(monster => monster.Slot != self.Slot))
        {
            yield return ctx.Destroy(self);
            yield break;
        }
        // The CPU offers its weakest other monster.
        var offer = ctx.ChooseMonster(monster => monster.Side == ctx.Owner && monster.Slot != self.Slot,
            monster => -monster.Attack);
        yield return offer;
        if (offer.Chosen is { } chosen) yield return ctx.Tribute(chosen);
    }
}
