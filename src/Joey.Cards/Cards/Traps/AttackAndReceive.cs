namespace Joey.Cards;

// "You can activate this card when you take damage to your Life Points. Inflict 700 points
// of Direct Damage to your opponent's Life Points. In addition, inflict 300 points of Direct
// Damage to your opponent's Life Points per card if there are additional "Attack and Receive"
// cards in your Graveyard."
[CardId(1304)]
public sealed class AttackAndReceive : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.DamageTaken } && e.Side == ctx.Owner;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        yield return ctx.Damage(ctx.Opponent, 700 + 300 * ctx.AdditionalCopiesInGraveyard());
    }
}
