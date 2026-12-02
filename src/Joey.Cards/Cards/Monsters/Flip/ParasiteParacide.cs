namespace Joey.Cards;

// "FLIP: Put this card face-up in your opponent's Deck and shuffle it. When your opponent draws this card, it is immediately Special
// Summoned on your opponent's side of the field face-up in Defense Position and inflicts 1000 points of Direct Damage to your
// opponent's Life Points. From this point, all face-up Monster Cards on your opponent's side of the field are treated as
// Insect-Type monsters as long as this card remains face-up on the field."
// "Your opponent" is the player who draws it: the card lands on that player's field and hurts that player.
[CardId(762)]
public sealed class ParasiteParacide : FlipMonster
{
    private const int Insect = 10;

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        if (ctx.SelfOnField is not { } self) yield break;
        yield return ctx.ReturnToOpponentDeck(self);
        yield return ctx.ShuffleDeck(ctx.Opponent);
    }

    public override IEnumerable<EffectStep> OnDrawn(EffectContext ctx)
    {
        if (ctx.SelfInHand is not { } self) yield break;
        yield return ctx.SpecialSummonTo(self, ctx.Owner, defense: true);
        yield return ctx.Damage(ctx.Owner, 1000);
    }

    public override IReadOnlyList<FieldRuleEffect> FieldRules => [new(FieldRule.TreatMonstersAsType, RuleScope.Controller) { MonsterType = Insect }];
}
