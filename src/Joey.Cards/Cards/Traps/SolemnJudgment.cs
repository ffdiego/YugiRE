namespace Joey.Cards;

// "Pay half of your Life Points when your opponent either activates a Spell or Trap Card or summons a monster (including
// Special Summon) to negate the action and destroy the Spell Card, Trap Card, or summoned monster."
// Counter Trap: answers a chain link (replaycomrelinquishe 508-525: the 043 half of the LP, then the negated link) or a summon.
[CardId(1028)]
public sealed class SolemnJudgment : TrapCard, IEventResponse
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.PreviousLink is { Side: var side, Card: { IsSpell: true } or { IsTrap: true } } && side == ctx.Opponent && ctx.Board.LifePoints[ctx.Owner] > 1;

    public override bool CpuWantsToActivate(EffectContext ctx) => true;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.PreviousLink is not { } link) yield break;
        yield return ctx.LoseLifePoints(ctx.Board.LifePoints[ctx.Owner] / 2).OnActivation();
        yield return ctx.NegateActivation(link);
    }

    public bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterSummoned, Monster: { } summoned } && summoned.Side == ctx.Opponent && ctx.Board.LifePoints[ctx.Owner] > 1;

    public IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Monster is not { } summoned) yield break;
        yield return ctx.LoseLifePoints(ctx.Board.LifePoints[ctx.Owner] / 2);
        yield return ctx.Destroy(summoned);
    }
}
