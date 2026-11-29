namespace Joey.Cards;

// "FLIP: You can return up to 2 Monster Cards from the field to the owner's hand."
[CardId(601)]
public sealed class PenguinSoldier : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        // The CPU returns opposing monsters, strongest first, and stops when none is left.
        int Prefer(FieldMonster monster) => monster.Side == ctx.Owner ? -1 : 1 + Math.Max(monster.Attack, monster.Defense);
        var first = ctx.ChooseMonster(monster => true, Prefer) with { Optional = true };
        yield return first;
        if (first.Chosen is not { } one) yield break;
        var second = ctx.ChooseMonster(monster => (monster.Side, monster.Slot) != (one.Side, one.Slot), Prefer) with { Optional = true };
        yield return second;
        yield return ctx.ReturnToHand(one);
        if (second.Chosen is { } two) yield return ctx.ReturnToHand(two);
    }

    public override bool CpuWantsToFlip(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any();
}
