namespace Joey.Cards;

// "When attacked by your opponent's monster, select another 1 of your Monster Cards and designate it as the
// attack's target, then calculate damage." Native 0058D970 (availability 0057BD30: an own monster other than
// this one) changes the attack target (opcode 0x33). Offered in the attack window while face-up, each time.
[CardId(1522)]
public sealed class Dreamsprite : AttackedMonsterEffect
{
    public override bool RespondsToAttack(EffectContext ctx, AttackView attack) =>
        base.RespondsToAttack(ctx, attack) && Others(ctx).Any();

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        // The CPU moves the attack to its sturdiest other monster.
        var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Owner && monster.Slot != ctx.SelfOnField?.Slot,
            monster => monster.InDefensePosition ? monster.Defense : monster.Attack) with { Prompt = Shift.ReplacementPrompt };
        yield return pick;
        if (pick.Chosen is { } to) yield return ctx.RedirectAttack(to);
    }

    private static IEnumerable<FieldMonster> Others(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Owner).Where(monster => monster.Slot != ctx.SelfOnField?.Slot);
}
