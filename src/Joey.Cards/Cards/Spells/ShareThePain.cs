namespace Joey.Cards;

// "Offer 1 monster on your side of the field as a Tribute. Your opponent must select 1 monster on his/her side of
// the field and offer it as a Tribute."
// Native 00581330 (both sides have a monster), 0057C660 (own Tribute picked on activation, 005BCF00) and 005897E0
// (the opponent picks theirs on resolution).
[CardId(1059)]
public sealed class ShareThePain : SpellCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.CanTribute && ctx.Board.MonstersOf(ctx.Owner).Any() && ctx.Board.MonstersOf(ctx.Opponent).Any();

    // Worth it when the opponent's weakest monster is stronger than our weakest.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        CanActivate(ctx) && ctx.Board.MonstersOf(ctx.Opponent).Min(Value) > ctx.Board.MonstersOf(ctx.Owner).Min(Value);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var own = ctx.ChooseMonster(monster => monster.Side == ctx.Owner, monster => -Value(monster))
            with { IgnoresShield = true, Prompt = TributePrompt.Text };
        yield return own.OnActivation();
        if (own.Chosen is { } cost) yield return ctx.Tribute(cost).OnActivation();
        var theirs = new ChooseMonster(ctx.Opponent, monster => monster.Side == ctx.Opponent, monster => -Value(monster))
            { IgnoresShield = true };
        yield return theirs;
        if (theirs.Chosen is { } victim) yield return ctx.Tribute(victim);
    }

    private static int Value(FieldMonster monster) => monster.FaceDown ? 1500 : monster.Attack;
}
