namespace Joey.Cards;

// "Change the battle positions of all face-up monsters on your opponent's side of the field."
[CardId(1177)]
public sealed class WindstormOfEtaqua : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => FaceUpOpponents(ctx).Any();

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        foreach (var monster in FaceUpOpponents(ctx))
            yield return ctx.ChangePosition(monster);
    }

    private static IEnumerable<FieldMonster> FaceUpOpponents(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Where(monster => !monster.FaceDown);
}
