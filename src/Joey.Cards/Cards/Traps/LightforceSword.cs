namespace Joey.Cards;

// "Select 1 card at random from your opponent's hand. Keep it face-down and place it outside of the field.
// During your opponent's 4th turn, the card is returned to his/her hand in the Standby Phase."
// Native: offered at the prompt after the opponent's Draw Phase draw (exodia replay: 0x91 type 7 after the turn draw),
// the card comes back in the Standby Phase of the 4th turn of the opponent counted from the activation turn (record 308).
[CardId(964)]
public sealed class LightforceSword : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.CardsDrawn, DuringDrawPhase: true } && e.Side == ctx.Opponent && ctx.Board.HandCount(ctx.Opponent) > 0;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e) =>
        [ctx.SetAsideRandomFromHand(ctx.Opponent, 4)];
}
