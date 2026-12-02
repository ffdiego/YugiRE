namespace Joey.Cards;

// "All monsters of Level 3 or lower that are summoned to the field during this turn (excluding Special
// Summon) are destroyed at the End Phase of the turn."
// Both players' Normal and Flip Summons in the turn it is activated; the card itself then has no more use
// and is destroyed in that End Phase.
[CardId(1322)]
public sealed class InfiniteDismissal : TrapCard
{
    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind == DuelEventKind.MonsterSummoned && !e.SpecialSummon && e.Monster is { } monster &&
            monster.Card.Level <= 3 && ctx.SelfFaceUpSinceTurn == ctx.Board.Turn)
            yield return ctx.DestroyAtEndOfTurn(monster);
    }

    public override IEnumerable<EffectStep> OnEndPhase(EffectContext ctx)
    {
        if (ctx.SelfFaceUpSinceTurn == ctx.Board.Turn && ctx.SelfSpellTrap is { } self) yield return ctx.Destroy(self);
    }
}
