namespace Joey.Cards;

// "You can activate this card when your Monster Card inflicts Direct Damage to your
// opponent's Life Points. Increase your own Life Points by an amount equal to the
// Direct Damage you inflicted to your opponent."
[CardId(1179)]
public sealed class SebeksBlessing : EventResponseSpell
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.DamageTaken, DirectAttack: true, Amount: > 0 } && e.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        yield return ctx.GainLifePoints(ctx.Owner, e.Amount);
    }
}
