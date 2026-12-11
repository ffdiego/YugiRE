namespace Joey.Cards;

// "Select either "Summoned Skull" or any Thunder-Type monster. All opponent's monsters with DEF lower than the
// ATK of the selected card are destroyed. You must skip your Battle Phase during the turn this card is activated."
// Native (0057B860, 0058E850, 00582210): the selected monster is your own face-up Summoned Skull (resource 21) or
// Thunder-Type monster; it destroys the opponent's face-up monsters whose DEF is at most that ATK; it is
// activated in Main Phase 1 with an opposing monster on the field.
[CardId(1248)]
public sealed class Makiu : SpellCard
{
    public override bool TargetsOneMonster => true;

    private const int ThunderType = 19;
    private const ushort SummonedSkull = 21;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.IsMainPhase1 && ctx.Board.ActivePlayer == ctx.Owner &&
        ctx.Board.MonstersOf(ctx.Opponent).Any() && ctx.Board.MonstersOf(ctx.Owner).Any(Selectable);

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Owner).Where(Selectable).Any(source => Victims(ctx, source.Attack).Any());

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var source = ctx.ChooseMonster(monster => monster.Side == ctx.Owner && Selectable(monster),
            monster => Victims(ctx, monster.Attack).Count()).OnActivation();
        yield return source;
        yield return ctx.SkipBattlePhase();
        if (source.Chosen is not { } chosen) yield break;
        foreach (var victim in Victims(ctx, chosen.Attack).ToList())
            yield return ctx.Destroy(victim);
    }

    private static bool Selectable(FieldMonster monster) =>
        !monster.FaceDown && (monster.Card.Id == SummonedSkull || monster.Card.MonsterType == ThunderType);

    private static IEnumerable<FieldMonster> Victims(EffectContext ctx, int attack) =>
        ctx.Board.MonstersOf(ctx.Opponent).Where(monster => !monster.FaceDown && monster.Defense <= attack);
}
