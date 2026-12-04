namespace Joey.Cards;

// "Select up to 5 cards from either you or your opponent's Graveyard and remove them from the current Duel."
// The opponent's Graveyard is offered first, then the rest of the 5 from your own (optional).
[CardId(1024)]
public sealed class SoulRelease : SpellCard
{
    private const int Limit = 5;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.CanBanishFromGraveyards(ctx.Owner) &&
        ctx.Board.GraveyardOf(ctx.Owner).Count + ctx.Board.GraveyardOf(ctx.Opponent).Count > 0;

    // The CPU clears the opponent's monsters from the Graveyard.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.GraveyardOf(ctx.Opponent).Count(card => card.IsMonster) >= 2;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        int taken = 0;
        if (ctx.Board.GraveyardOf(ctx.Opponent).Count > 0)
        {
            var theirs = new ChooseFromZone(ctx.Owner, ctx.Opponent, CardZone.Graveyard, _ => true, 1, Limit,
                card => card.IsMonster ? card.Attack : -1) { ExcludeSource = true };
            yield return theirs;
            foreach (var card in theirs.Chosen) yield return ctx.Banish(card);
            taken = theirs.Chosen.Count;
        }
        if (taken == Limit || ctx.Board.GraveyardOf(ctx.Owner).Count == 0) yield break;
        // Optional: the CPU keeps its own Graveyard.
        var mine = ctx.ChooseFromGraveyard(_ => true, 0, Limit - taken, _ => -1) with { ExcludeSource = true };
        yield return mine;
        foreach (var card in mine.Chosen) yield return ctx.Banish(card);
    }
}
