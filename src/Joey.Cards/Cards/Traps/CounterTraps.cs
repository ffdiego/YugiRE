namespace Joey.Cards;

// "Pay 1000 of your Life Points to negate the activation of a Trap Card and destroy it."
// Counter Trap: answers a Trap chain link. The CPU answers only the opponent's Traps.
[CardId(1030)]
public sealed class SevenToolsOfTheBandit : TrapCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.PreviousLink is { Card.IsTrap: true } && ctx.Board.LifePoints[ctx.Owner] > 1000;

    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.PreviousLink?.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.PreviousLink is not { } trap) yield break;
        yield return ctx.LoseLifePoints(1000).OnActivation();
        yield return ctx.NegateActivation(trap);
    }
}

// "Offer 1 of your own monsters on the field as a Tribute to negate the summon (including Special
// Summon) of a monster and destroy it."
// Answers the opponent's summons, as Solemn Judgment: the summoned monster is destroyed.
[CardId(1031)]
public sealed class HornOfHeaven : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterSummoned, Monster: { } summoned } && summoned.Side == ctx.Opponent &&
        ctx.Board.MonstersOf(ctx.Owner).Any();

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Monster is not { } summoned) yield break;
        var cost = ctx.ChooseMonster(monster => monster.Side == ctx.Owner, monster => -monster.Attack) with { Prompt = TributePrompt.Text };
        yield return cost;
        if (cost.Chosen is not { } tribute) yield break;
        yield return ctx.Tribute(tribute);
        yield return ctx.Destroy(summoned);
    }
}
