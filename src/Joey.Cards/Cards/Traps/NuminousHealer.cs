namespace Joey.Cards;

// "You can activate this card when you take damage to your Life Points. Increase your Life
// Points by 1000 points. In addition, increase your Life Points by 500 points per card if
// there are additional "Numinous Healer" cards in the Graveyard."
// "the Graveyard" is read as the owner's Graveyard (conservative; not natively compared).
[CardId(1140)]
public sealed class NuminousHealer : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.DamageTaken } && e.Side == ctx.Owner;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        yield return ctx.GainLifePoints(ctx.Owner, 1000 + 500 * ctx.AdditionalCopiesInGraveyard());
    }
}
