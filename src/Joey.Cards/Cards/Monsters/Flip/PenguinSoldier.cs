namespace Joey.Cards;

// "FLIP: You can return up to 2 Monster Cards from the field to the owner's hand."
[CardId(601)]
public sealed class PenguinSoldier : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        // 00594200 asks before each pick: dlg 0x73, then 0x75 for the second monster; the picks have no text.
        // The CPU returns opposing monsters, strongest first, and stops when none is left.
        int Prefer(FieldMonster monster) => monster.Side == ctx.Owner ? -1 : 1 + Math.Max(monster.Attack, monster.Defense);
        bool CpuWants(FieldMonster? except) => ctx.Board.MonstersOf(ctx.Opponent)
            .Any(monster => except is null || (monster.Side, monster.Slot) != (except.Side, except.Slot));
        var ask = ctx.Confirm() with
        {
            Question = "Do you wish to return the monster to the owner's hand?",
            CpuAccepts = CpuWants(null),
        };
        yield return ask;
        if (!ask.Accepted) yield break;
        var first = ctx.ChooseMonster(monster => true, Prefer) with { Prompt = ChooseMonster.SilentPick };
        yield return first;
        if (first.Chosen is not { } one) yield break;
        var again = ctx.Confirm() with
        {
            Question = "Do you wish to return another monster to the owner's hand?",
            CpuAccepts = CpuWants(one),
        };
        FieldMonster? two = null;
        if (ctx.Board.Monsters.Any(monster => (monster.Side, monster.Slot) != (one.Side, one.Slot)))
        {
            yield return again;
            if (again.Accepted)
            {
                var second = ctx.ChooseMonster(monster => (monster.Side, monster.Slot) != (one.Side, one.Slot), Prefer) with
                    { Prompt = ChooseMonster.SilentPick };
                yield return second;
                two = second.Chosen;
            }
        }
        yield return ctx.ReturnToHand(one);
        if (two is not null) yield return ctx.ReturnToHand(two);
    }

    public override bool CpuWantsToFlip(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any();
}
