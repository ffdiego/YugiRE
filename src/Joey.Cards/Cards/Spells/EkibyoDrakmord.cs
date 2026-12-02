namespace Joey.Cards;

// "A monster equipped with this card cannot attack. Destroys the equipped monster at the end of the 2nd
// turn of the player controlling the monster. At that time, this card is returned to the owner's hand."
// The controller's turns are counted from the turn the card went face-up, that turn included when it is theirs.
[CardId(1548)]
public sealed class EkibyoDrakmord : CardBehavior
{
    public override bool PreventsAttack(EffectContext ctx, FieldMonster attacker) =>
        ctx.LinkedMonster is { } equipped && equipped.Side == attacker.Side && equipped.Slot == attacker.Slot;

    public override IEnumerable<EffectStep> OnEndPhase(EffectContext ctx)
    {
        if (ctx.LinkedMonster is not { } equipped || ctx.SelfSpellTrap is not { } self ||
            ctx.Board.ActivePlayer != equipped.Side || ctx.TurnsOf(equipped.Side) < 2) yield break;
        yield return ctx.ReturnToHand(self);
        yield return ctx.Destroy(equipped);
    }
}
