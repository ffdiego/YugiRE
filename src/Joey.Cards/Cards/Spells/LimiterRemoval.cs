namespace Joey.Cards;

// "Doubles the ATK of all Machine-Type monsters that are on your side of the field when this card
// is activated. At the end of this turn, all the monsters affected by this effect are destroyed."
// Quick-Play (DAT subtype). The face-up Machines are taken on resolution.
[CardId(1314)]
public sealed class LimiterRemoval : SpellCard
{
    private const int Machine = 7;

    public override bool CanActivate(EffectContext ctx) => Machines(ctx).Any();

    // The CPU doubles only when its side attacks this turn.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.ActivePlayer == ctx.Owner && Machines(ctx).Any(monster => !monster.InDefensePosition);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        foreach (var monster in Machines(ctx).ToList())
        {
            yield return ctx.ChangeStats(monster, monster.Attack);
            yield return ctx.DestroyAtEndOfTurn(monster);
        }
    }

    private static IEnumerable<FieldMonster> Machines(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Owner).Where(monster => !monster.FaceDown && monster.Card.MonsterType == Machine);
}
