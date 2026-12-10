namespace Joey.Cards;

// "During your turn, you can reduce the ATK of 1 monster by half and add that amount to the
// ATK of another monster on the field."
// Both monsters are picked on activation (005961C0 shows dlg 0x92, then 0x93); the change lasts until the end of the turn.
[CardId(1181)]
public sealed class Riryoku : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.Monsters.Count(monster => !monster.FaceDown) >= 2;

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any(monster => !monster.FaceDown && monster.Attack >= 1000) &&
        ctx.Board.MonstersOf(ctx.Owner).Any(monster => !monster.FaceDown);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var from = ctx.ChooseMonster(monster => !monster.FaceDown,
            monster => monster.Side == ctx.Opponent ? monster.Attack : -1 - monster.Attack) with
            { Prompt = "Designate the monster that you wish to reduce ATK by half." };
        from = from.OnActivation();
        yield return from;
        if (from.Chosen is not { } taken) yield break;
        var to = ctx.ChooseMonster(monster => !monster.FaceDown && (monster.Side, monster.Slot) != (taken.Side, taken.Slot),
            monster => monster.Side == ctx.Owner ? monster.Attack : -1 - monster.Attack) with
            { Prompt = "Designate the monster that you wish to increase ATK." };
        to = to.OnActivation();
        yield return to;
        if (to.Chosen is not { } given) yield break;
        int half = taken.Attack / 2;
        yield return ctx.ChangeStats(taken, -half);
        yield return ctx.ChangeStats(given, half);
    }
}
