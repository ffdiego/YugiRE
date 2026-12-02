namespace Joey.Cards;

// "All monsters of Level 3 or lower that are summoned to the field during this turn (excluding Special
// Summon) are destroyed at the End Phase of the turn."
// Both players' Normal and Flip Summons in the turn it is activated. It is a Continuous Trap, so the card
// stays face-up on the field afterwards (it does not destroy itself).
[CardId(1322)]
public sealed class InfiniteDismissal : TrapCard
{
    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind == DuelEventKind.MonsterSummoned && !e.SpecialSummon && e.Monster is { } monster &&
            monster.Card.Level <= 3 && ctx.SelfFaceUpSinceTurn == ctx.Board.Turn)
            yield return ctx.DestroyAtEndOfTurn(monster);
    }
}
