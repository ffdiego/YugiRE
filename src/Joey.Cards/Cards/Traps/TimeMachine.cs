namespace Joey.Cards;

// "When 1 monster is sent to the Graveyard as a result of battle, you can return it to the field
// in the same battle position as a Special Summon."
// Either player's monster; it returns face-up to the field it was on. Hypothesis: "that monster"
// is the latest copy of it in its owner's Graveyard when the Trap resolves.
[CardId(950)]
public sealed class TimeMachine : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterSentToGraveyard, ByBattle: true, FieldSide: int field, Card: not null } &&
        ctx.Board.MonstersOf(field).Count() < 5;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        if (e is not { FieldSide: int field, Card: { } monster }) yield break;
        var grave = ctx.Board.GraveyardOf(e.Side);
        for (int i = grave.Count - 1; i >= 0; i--)
            if (grave[i].Id == monster.Id)
            {
                yield return ctx.SpecialSummonTo(new ZoneCard(e.Side, CardZone.Graveyard, i, grave[i]), field, e.WasInDefense);
                yield break;
            }
    }
}
