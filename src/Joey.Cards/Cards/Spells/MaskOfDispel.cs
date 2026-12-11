namespace Joey.Cards;

// "Select 1 face-up Spell Card on the field. The controller of the Spell Card must take damage of 500 Life Points during
// each of his/her Standby Phases. When the selected card is destroyed or removed from the field, this card is also
// destroyed."
// Native (RE/docs/evidence/c-mask-of-dispel.txt): candidate 0057C060 = a face-up card in a Spell & Trap or Field Spell Zone
// of either side that is not a Trap and not this card; prompt dlg 0x9E (00592BB0); primary 0058FF70 links this card to it
// (005747E0 mode 2); the link cleanups (00574D10, 00576360, 00577280) destroy it with the selected card.
[CardId(1417)]
public sealed class MaskOfDispel : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.SpellTraps.Any(card => Selectable(ctx, card));

    // The CPU masks the opponent's Spells only.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTraps.Any(card => Selectable(ctx, card) && card.Side == ctx.Opponent);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = (ctx.ChooseSpellTrap(card => Selectable(ctx, card), card => card.Side == ctx.Opponent ? 1 : 0) with
            { Prompt = "Designate the Spell card that you wish to place the Mask on." }).OnActivation(); // dlg 0x9E
        yield return pick;
        if (pick.Chosen is { } target) yield return ctx.LinkSelfToSpellTrap(target);
    }

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.LinkedSpellTrap is { } linked && linked.Side == ctx.Board.ActivePlayer)
            yield return ctx.Damage(linked.Side, 500);
    }

    private static bool Selectable(EffectContext ctx, FieldSpellTrap card) =>
        !card.FaceDown && card.Card.IsSpell && !(ctx.SelfSpellTrap is { } self && self.Side == card.Side && self.Slot == card.Slot && !card.IsFieldSpell);
}
