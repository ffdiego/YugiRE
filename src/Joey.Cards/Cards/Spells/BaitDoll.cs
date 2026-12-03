namespace Joey.Cards;

// "Force the activation of 1 face-down Trap Card. If the timing of the activation of the Trap Card is incorrect, negate the
// effect and destroy it. If it is not a Trap Card, it is returned to its original position."
// Modeled: the chosen face-down card of the opponent is destroyed when it is a Trap (the Spell is only looked at and stays Set).
// Not modeled: a Trap whose timing happens to be correct activates normally.
[CardId(1545)]
public sealed class BaitDoll : SpellCard
{
    // Perdi-por-cartas 42-62: after the effect the card goes back to its owner's Deck and the Deck is shuffled (record 060 with a seed).
    public override bool ShufflesIntoDeckAfterResolving => true;

    public override bool CanActivate(EffectContext ctx) => ctx.Board.SpellTraps.Any(card => Aimable(ctx, card));

    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.SpellTraps.Any(card => Aimable(ctx, card));

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseSpellTrap(card => Aimable(ctx, card), card => 1).OnActivation();
        yield return target;
        if (target.Chosen is { Card.IsTrap: true } trap) yield return ctx.Destroy(trap);
    }

    private static bool Aimable(EffectContext ctx, FieldSpellTrap card) => card.Side == ctx.Opponent && card.FaceDown && !card.IsFieldSpell;
}
