namespace Joey.Cards;

// "Each player takes 1 Monster Card from his/her respective Graveyard and Special Summons
// them on the field in face-down Defense Position."
// Each player picks on resolution; a player with no monster there or no free zone skips.
[CardId(1159)]
public sealed class TheShallowGrave : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => CanRevive(ctx, ctx.Owner);

    // The CPU plays it when its own Graveyard holds the stronger monster.
    public override bool CpuWantsToActivate(EffectContext ctx) => Best(ctx, ctx.Owner) > Best(ctx, ctx.Opponent);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        foreach (int side in new[] { ctx.Owner, ctx.Opponent })
        {
            if (!CanRevive(ctx, side)) continue;
            var pick = ctx.ChooseFromGraveyardOf(side, card => card.CanBeSpecialSummoned, min: 1, max: 1,
                card => card.Attack);
            yield return pick;
            foreach (var card in pick.Chosen) yield return ctx.SpecialSummon(card, faceDownDefense: true);
        }
    }

    private static bool CanRevive(EffectContext ctx, int side) =>
        ctx.FreeMonsterZonesOf(side) > 0 && ctx.Board.GraveyardOf(side).Any(card => card.CanBeSpecialSummoned);

    private static int Best(EffectContext ctx, int side) =>
        ctx.Board.GraveyardOf(side).Where(card => card.CanBeSpecialSummoned).Select(card => card.Attack)
            .DefaultIfEmpty(-1).Max();
}
