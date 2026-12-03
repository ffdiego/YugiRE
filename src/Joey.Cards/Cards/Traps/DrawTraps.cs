namespace Joey.Cards;

// "You can activate this card when your opponent draws a card outside of his/her Draw Phase. After
// activation, every time your opponent draw a card out side of his her Draw Phase, draw 2 cards from
// your Deck."
// The draw it answers only opens the card; the later draws (one per draw, not per card) pay out.
[CardId(1141)]
public sealed class Appropriate : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) => OpponentDrewOutsideDrawPhase(ctx, e);

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e) => [];

    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        // The draw is made even from an empty Deck, and loses the duel: chainlink 686-693 (the original's Deck pile is gone before
        // the two Appropriate draws and the duel ends on them).
        if (OpponentDrewOutsideDrawPhase(ctx, e))
            yield return ctx.Draw(ctx.Owner, 2);
    }

    private static bool OpponentDrewOutsideDrawPhase(EffectContext ctx, DuelEventView e) =>
        e.Kind == DuelEventKind.CardsDrawn && e.Side == ctx.Opponent && !e.DuringDrawPhase;
}

// "You gain 500 Life Points when you draw a card (or cards)."
// Native (perdi-por-cartas 19-21, jam 387-389): the Set card is activated at the prompt after the opponent's Draw Phase draw
// (0x91, 0E yes, 072); once face-up it pays 500 for each of the owner's draws.
[CardId(1305)]
public sealed class SolemnWishes : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.CardsDrawn, DuringDrawPhase: true } && e.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e) => [];

    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind == DuelEventKind.CardsDrawn && e.Side == ctx.Owner)
            yield return ctx.GainLifePoints(ctx.Owner, 500);
    }
}
