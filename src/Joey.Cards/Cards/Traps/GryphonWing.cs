namespace Joey.Cards;

// "When your opponent activates "Harpie's Feather Duster", all of your opponent's Spell and Trap Cards are destroyed in place of
// your own."
// Chain response to the Duster (replaycomrelinquishe 507-525: the Duster, Gryphon Wing as link 2, then Solemn Judgment negating it).
// Modeled as: the Duster's activation is negated and the Duster's controller loses their Spell/Trap Cards.
[CardId(1062)]
public sealed class GryphonWing : TrapCard
{
    private const ushort HarpiesFeatherDuster = 671;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.PreviousLink is { Card.Id: HarpiesFeatherDuster } link && link.Side == ctx.Opponent;

    public override bool CpuWantsToActivate(EffectContext ctx) => true;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.PreviousLink is not { } duster) yield break;
        yield return ctx.NegateActivation(duster);
        foreach (var card in ctx.Board.SpellTraps.Where(card => card.Side == ctx.Opponent))
            yield return ctx.Destroy(card);
    }
}
