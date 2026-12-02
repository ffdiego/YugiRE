namespace Joey.Cards;

// "Offer this face-up card as a Tribute to return 1 of your monsters destroyed in battle during this
// turn to <destination>." An ignition effect; the Tribute is the cost, the monster is picked on
// resolution among the own Graveyard cards destroyed in battle this turn.
public abstract class BattleCasualtyRecovery : EffectMonster
{
    protected abstract IEnumerable<EffectStep> Return(EffectContext ctx, ZoneCard monster);

    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfOnField is { FaceDown: false } && ctx.CanTribute && ctx.Board.DestroyedInBattleThisTurn[ctx.Owner] > 0;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.SelfOnField is not { } self) yield break;
        yield return ctx.Tribute(self).OnActivation();
        var pick = ctx.ChooseFromGraveyard(card => card.IsMonster, min: 1, max: 1, card => card.Attack)
            with { OnlyDestroyedInBattleThisTurn = true };
        yield return pick;
        foreach (var card in pick.Chosen)
            foreach (var step in Return(ctx, card)) yield return step;
    }
}

[CardId(1433)] // Crimson Sentry: "...to the bottom of your Deck."
public sealed class CrimsonSentry : BattleCasualtyRecovery
{
    protected override IEnumerable<EffectStep> Return(EffectContext ctx, ZoneCard monster) => [ctx.PutInDeck(monster, onTop: false)];
}

[CardId(1444)] // The Forgiving Maiden: "...to your hand."
public sealed class TheForgivingMaiden : BattleCasualtyRecovery
{
    protected override IEnumerable<EffectStep> Return(EffectContext ctx, ZoneCard monster) => [ctx.AddToHand(monster)];
}

[CardId(1430)] // Lady Panther: "...to the top of your Deck."
public sealed class LadyPanther : BattleCasualtyRecovery
{
    protected override IEnumerable<EffectStep> Return(EffectContext ctx, ZoneCard monster) => [ctx.PutInDeck(monster, onTop: true)];
}

// "Offer this face-up card as a Tribute to return 1 Spell Card sent to your Graveyard by your opponent
// during this turn to the bottom of your Deck." Spell/Trap cards sent by a card effect of the opponent.
[CardId(1439)]
public sealed class FairyGuardian : EffectMonster
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfOnField is { FaceDown: false } && ctx.CanTribute && ctx.Board.SpellsSentByOpponentEffectThisTurn[ctx.Owner] > 0;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.SelfOnField is not { } self) yield break;
        yield return ctx.Tribute(self).OnActivation();
        var pick = ctx.ChooseFromGraveyard(card => !card.IsMonster, min: 1, max: 1, card => card.Level)
            with { OnlySentByOpponentEffectThisTurn = true };
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.PutInDeck(card, onTop: false);
    }
}
