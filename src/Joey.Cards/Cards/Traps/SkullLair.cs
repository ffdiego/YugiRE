namespace Joey.Cards;

// "Remove any number of cards in your Graveyard from play. Destroy 1 face-up monster on the
// field whose Level Stars are equal to the number of the cards you removed from play."
// The target is chosen first so the number to remove is known; the outcome is the same.
[CardId(1532)]
public sealed class SkullLair : TrapCard
{
    // A Continuous Trap: it stays face-up and its effect can be used again.
    public override bool ActivatesAgainWhileFaceUp => true;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.CanBanishFromGraveyards(ctx.Owner) && ctx.Board.Monsters.Any(monster => Reachable(ctx, monster));

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(monster => Reachable(ctx, monster),
            monster => monster.Side == ctx.Opponent ? monster.Attack : -10000);
        yield return target;
        if (target.Chosen is not { } doomed) yield break;

        int level = doomed.Card.Level;
        var cost = ctx.ChooseFromGraveyard(_ => true, min: level, max: level,
            card => card.IsMonster ? -card.Attack : 10000);
        yield return cost;
        if (cost.Chosen.Count != level) yield break;
        foreach (var card in cost.Chosen) yield return ctx.Banish(card);
        yield return ctx.Destroy(doomed);
    }

    private static bool Reachable(EffectContext ctx, FieldMonster monster) =>
        !monster.FaceDown && monster.Card.Level >= 1 && monster.Card.Level <= ctx.Board.GraveyardOf(ctx.Owner).Count;
}
