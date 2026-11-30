namespace Joey.Cards;

// "Skip your own Standby Phase." Activated in the opponent's turn it skips the coming one;
// in your own turn, the Standby Phase of your next turn.
[CardId(1096)]
public sealed class SolomonsLawbook : TrapCard
{
    // The CPU skips its Standby Phase while it keeps a face-up Continuous card (they usually charge there).
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.ActivePlayer != ctx.Owner &&
        ctx.Board.SpellTrapsOf(ctx.Owner).Any(card => !card.FaceDown && !card.IsFieldSpell && card.Slot != ctx.SelfSpellTrap?.Slot);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.SkipNextStandbyPhase(ctx.Owner);
    }
}
