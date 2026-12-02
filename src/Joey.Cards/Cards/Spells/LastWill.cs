namespace Joey.Cards;

// "If a monster of yours is sent from the field to the Graveyard during the turn that you've played this
// card, you can select a monster with an ATK of 1500 points or less from your Deck and play it as a
// Special Summon. Shuffle the Deck after playing the card. This card is active for 1 turn only."
// A Normal Spell that waits on the field for that turn: the first of its owner's monsters sent from the
// field offers the summon (asked once); the card is then used up. It also ends in its owner's End Phase.
[CardId(1054)]
public sealed class LastWill : SpellCard
{
    public override bool StaysFaceUpAfterResolving => true;

    public override bool CanActivate(EffectContext ctx) => ctx.CanSpecialSummon;

    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind != DuelEventKind.MonsterSentToGraveyard || e.Side != ctx.Owner || e.FieldSide is null ||
            ctx.SelfFaceUpSinceTurn != ctx.Board.Turn || ctx.SelfSpellTrap is not { } self ||
            ctx.FreeMonsterZones <= 0 || !ctx.Board.DeckHas(ctx.Owner, Matches)) yield break;
        var ask = ctx.Confirm();
        yield return ask;
        if (!ask.Accepted) yield break;
        var pick = ctx.ChooseFromDeck(Matches, min: 1, max: 1, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.SpecialSummonAskingPosition(card);
        yield return ctx.ShuffleDeck(ctx.Owner);
        yield return ctx.Destroy(self);
    }

    public override IEnumerable<EffectStep> OnEndPhase(EffectContext ctx)
    {
        if (ctx.SelfFaceUpSinceTurn <= ctx.Board.Turn && ctx.SelfSpellTrap is { } self && ctx.Board.ActivePlayer == ctx.Owner)
            yield return ctx.Destroy(self);
    }

    private static bool Matches(CardInfo card) => card.IsMonster && card.Attack <= 1500 && card.CanBeSpecialSummoned;
}
