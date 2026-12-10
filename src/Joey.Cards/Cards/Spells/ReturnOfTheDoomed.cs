namespace Joey.Cards;

// "Discard 1 Monster Card from your hand to the Graveyard. Return 1 of your monsters that is sent to your
// Graveyard during this turn as a result of battle to your hand at the end of this turn."
// The discard is the cost (chosen on activation). The card waits on the field for the turn and, in its
// owner's End Phase, returns one of the monsters they lost in battle that turn (their pick), then ends.
[CardId(1421)]
public sealed class ReturnOfTheDoomed : SpellCard
{
    public override bool StaysFaceUpAfterResolving => true;

    public override bool CanActivate(EffectContext ctx) => ctx.Board.HandHas(ctx.Owner, card => card.IsMonster);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseDiscards(card => card.IsMonster, min: 1, max: 1, card => card.Attack).OnActivation();
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.Discard(card).OnActivation();
    }

    public override IEnumerable<EffectStep> OnEndPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfSpellTrap is not { } self) yield break;
        if (ctx.Board.DestroyedInBattleThisTurn[ctx.Owner] > 0)
        {
            var pick = ctx.ChooseFromGraveyard(card => card.IsMonster, min: 1, max: 1, card => card.Attack)
                with { OnlyDestroyedInBattleThisTurn = true };
            yield return pick;
            foreach (var card in pick.Chosen) yield return ctx.AddToHand(card);
        }
        yield return ctx.Destroy(self);
    }
}
