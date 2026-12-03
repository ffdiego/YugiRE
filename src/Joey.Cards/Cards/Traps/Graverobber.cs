namespace Joey.Cards;

// A Trap Card in the DAT (class 21), activated from its Set zone in the Main Phase. DAT: borrows a Spell from the opponent's Graveyard until the end of the turn; the borrower takes 2000 damage once it has been used.
// Relinquished 780-806: the card moves to the hand (DF), is played (CF, 072), then the damage (043 2000) follows its removal.
// Limitation: any Spell may be picked (no per-card restriction known); an unused one returns at the end of the turn.
[CardId(1091)]
public sealed class Graverobber : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.GraveyardOf(ctx.Opponent).Any(card => card.IsSpell);

    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseFromOpponentGraveyard(card => card.IsSpell, 1, 1, card => 0);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.BorrowSpell(card);
    }
}
