namespace Joey.Cards;

// "You can activate this card when your opponent's hand has 6 or more cards and your hand contains 2 or less. Toss a
// coin and call it. If you call it right, draw until your hand has 5 cards. If you call it wrong, skip your next turn."
// Availability 00582370: the opponent holds 6+ cards, its owner 2 or fewer and the Deck has the cards to reach 5.
// Primary 0058ED20: the coin call (dlg 0x38 and the call window for a human, random for the CPU), then the draw
// (00578B60) or the player flag 0x23 that skips the next turn.
[CardId(1303)]
public sealed class Gamble : TrapCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.HandCount(ctx.Opponent) >= 6 && ctx.Board.HandCount(ctx.Owner) <= 2 &&
        5 - ctx.Board.HandCount(ctx.Owner) <= ctx.Board.DeckCount(ctx.Owner);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var call = ctx.CallCoinToss();
        yield return call;
        if (!call.CalledRight) { yield return ctx.SkipNextTurn(ctx.Owner); yield break; }
        int hand = ctx.Board.HandCount(ctx.Owner);
        if (hand < 5) yield return ctx.Draw(ctx.Owner, 5 - hand);
    }
}
