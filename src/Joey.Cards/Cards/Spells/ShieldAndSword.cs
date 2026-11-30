namespace Joey.Cards;

// "For 1 turn, each face-up monster's original ATK becomes their original DEF and vice-versa.
// Any additions and subtractions to ATK and/or DEF due to card effects are applied to the new
// ATK and DEF. Monsters summoned after this card's activation are excluded."
// Modeled as a change until the end of the turn by the difference of the original values,
// so other modifiers still add on top; the monsters are those face-up on resolution.
[CardId(967)]
public sealed class ShieldAndSword : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.Monsters.Any(monster => !monster.FaceDown);

    // The CPU plays it when the swap helps its side more than the opponent's.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        Gain(ctx, ctx.Owner) > 0 && Gain(ctx, ctx.Owner) > Gain(ctx, ctx.Opponent);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        foreach (var monster in ctx.Board.Monsters.Where(monster => !monster.FaceDown))
        {
            int swing = monster.Card.Defense - monster.Card.Attack;
            if (swing != 0) yield return ctx.ChangeStats(monster, swing, -swing);
        }
    }

    private static int Gain(EffectContext ctx, int side) =>
        ctx.Board.MonstersOf(side).Where(monster => !monster.FaceDown)
            .Sum(monster => monster.Card.Defense - monster.Card.Attack);
}
