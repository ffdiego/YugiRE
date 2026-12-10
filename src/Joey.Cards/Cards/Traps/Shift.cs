namespace Joey.Cards;

// "You can activate this card when your opponent designates 1 monster on your side of the field as the
// target of a Spell, Trap, or battle attack. Change the target to a different monster on your side of the
// field." Implemented for battle attacks on a monster (the engine has no targeted Spell/Trap window for it).
[CardId(1317)]
public sealed class Shift : AttackResponseTrap
{
    public override bool RespondsToAttack(EffectContext ctx, AttackView attack) =>
        attack.Target is { } target && Others(ctx, target).Any();

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        if (attack.Target is not { } target) yield break;
        // The CPU shifts the blow to its sturdiest monster in Defense, else the strongest.
        var pick = ctx.ChooseMonster(monster => Others(ctx, target).Any(other => other.Slot == monster.Slot && other.Side == monster.Side),
            monster => monster.Defense) with { Prompt = ReplacementPrompt };
        yield return pick;
        if (pick.Chosen is { } to) yield return ctx.RedirectAttack(to);
    }

    // 00596910 (Shift and Dreamsprite): dlg 0x0F before the new target is picked.
    internal const string ReplacementPrompt = "As a replacement, select one of your monsters as a target for attack.";

    private static IEnumerable<FieldMonster> Others(EffectContext ctx, FieldMonster target) =>
        ctx.Board.MonstersOf(ctx.Owner).Where(monster => monster.Slot != target.Slot);
}
