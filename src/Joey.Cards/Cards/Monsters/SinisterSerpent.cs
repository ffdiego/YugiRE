namespace Joey.Cards;

// "During your Standby Phase, if a "Sinister Serpent" exists in your Graveyard, you can return
// the "Sinister Serpent" to your hand."
[CardId(474)]
public sealed class SinisterSerpent : EffectMonster
{
    public override IEnumerable<EffectStep> OnStandbyPhaseInGraveyard(EffectContext ctx, ZoneCard self)
    {
        var ask = ctx.Confirm();
        yield return ask;
        if (ask.Accepted) yield return ctx.AddToHand(self);
    }
}
