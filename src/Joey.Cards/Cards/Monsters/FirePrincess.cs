namespace Joey.Cards;

// "Inflict 500 points of Direct Damage to your opponent's Life Points each time you increase your own Life Points."
[CardId(1434)]
public sealed class FirePrincess : EffectMonster
{
    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind == DuelEventKind.LifePointsGained && e.Side == ctx.Owner)
            yield return ctx.Damage(ctx.Opponent, 500);
    }
}
