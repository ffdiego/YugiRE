namespace Joey.Cards;

// "FLIP: Inflicts 500 points of Direct Damage to your opponent's Life Points for each Spell
// and Trap Card your opponent has on the field."
[CardId(265)]
public sealed class PrincessOfTsurugi : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        int count = ctx.Board.SpellTrapsOf(ctx.Opponent).Count();
        if (count > 0) yield return ctx.Damage(ctx.Opponent, 500 * count);
    }

    public override bool CpuWantsToFlip(EffectContext ctx) => ctx.Board.SpellTrapsOf(ctx.Opponent).Any();
}
