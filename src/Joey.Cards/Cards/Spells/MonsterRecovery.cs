namespace Joey.Cards;

// "Select 1 of your own monsters on your side of the field and combine it with your Deck. At the same time, combine
// your hand and Deck together and shuffle the Deck. Draw the same number of cards that you had in your hand."
// Native 0058EF90: the monster returns to the Deck, then the whole hand, the Deck is shuffled and as many cards as
// the hand held are drawn.
[CardId(1316)]
public sealed class MonsterRecovery : SpellCard
{
    public override bool TargetsOneMonster => true;

    public override bool CanActivate(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Owner).Any();

    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(monster => monster.Side == ctx.Owner, monster => -monster.Attack).OnActivation();
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        yield return ctx.ReturnToDeck(chosen);
        var hand = ctx.ReturnHandToDeck(ctx.Owner);
        yield return hand;
        yield return ctx.ShuffleDeck(ctx.Owner);
        if (hand.Count > 0) yield return ctx.Draw(ctx.Owner, hand.Count);
    }
}
