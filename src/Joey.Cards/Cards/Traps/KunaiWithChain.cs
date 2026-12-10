namespace Joey.Cards;

// "You can shift an opponent's monster in Attack Position to Defense Position. In addition,
// you can increase the ATK of 1 of your own monsters by 500 points."
// Each part is chosen when a monster qualifies; the ATK increase lasts while it stays on the field.
[CardId(650)]
public sealed class KunaiWithChain : TrapCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.Monsters.Any(monster => IsOpposingAttacker(ctx, monster) || IsOwnFaceUp(ctx, monster));

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var shift = ctx.ChooseMonster(monster => IsOpposingAttacker(ctx, monster), monster => monster.Attack);
        yield return shift;
        if (shift.Chosen is { } attacker) yield return ctx.ChangePosition(attacker);

        // 00594520 step 2: dlg 0x79 before the own monster is picked.
        var boost = ctx.ChooseMonster(monster => IsOwnFaceUp(ctx, monster), monster => monster.Attack) with
            { Prompt = "Designate one of your own monster that you wish to equip." };
        yield return boost;
        if (boost.Chosen is { } own) yield return ctx.ChangeStats(own, attack: 500, untilEndOfTurn: false);
    }

    private static bool IsOpposingAttacker(EffectContext ctx, FieldMonster monster) =>
        monster.Side == ctx.Opponent && !monster.FaceDown && !monster.InDefensePosition;

    private static bool IsOwnFaceUp(EffectContext ctx, FieldMonster monster) =>
        monster.Side == ctx.Owner && !monster.FaceDown;
}
