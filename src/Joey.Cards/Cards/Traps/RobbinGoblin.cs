namespace Joey.Cards;

// "Each time 1 of your monsters inflicts damage to your opponent's Life Points, 1 card is randomly selected from
// your opponent's hand and discarded to the Graveyard."
// Native 005842E0: on Battle Damage (flag 0x1000) to the opponent, one random card of their hand (005BCE50).
[CardId(1045)]
public sealed class RobbinGoblin : TrapCard
{
    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.ActivePlayer == ctx.Owner;

    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e is { Kind: DuelEventKind.DamageTaken, ByBattle: true } && e.Side == ctx.Opponent &&
            ctx.Board.HandCount(ctx.Opponent) > 0)
            yield return ctx.DiscardRandomFromHand(ctx.Opponent, 1);
    }
}
