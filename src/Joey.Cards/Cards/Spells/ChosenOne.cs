namespace Joey.Cards;

// "Select 1 Monster Card and 2 non-Monster Cards from your hand. Your opponent randomly selects 1 of the 3
// cards. If it is the Monster Card, it is immediately Special Summoned in face-up Attack or Defense Position
// and the remaining 2 cards are sent to the Graveyard. If it is not a Monster Card, all 3 cards are sent to
// the Graveyard."
// The random pick is made by the engine (no opponent menu, hypothesis); the three cards are chosen by the owner.
[CardId(1414)]
public sealed class ChosenOne : SpellCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.HandHas(ctx.Owner, card => card.IsMonster) && ctx.Board.HandCount(ctx.Owner) >= 4;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        // Native 0058FA90: OK with dlg 0x49, the monster; OK with dlg 0x4B (2), the two Spell/Trap Cards.
        var monster = ctx.ChooseFromHand(card => card.IsMonster, min: 1, max: 1, card => 5000 - card.Attack)
            with { Prompt = "Select a @2Monster card@0 from your hand." };
        yield return monster;
        var others = ctx.ChooseFromHand(card => !card.IsMonster, min: 2, max: 2, _ => 0)
            with { Prompt = "Select @22@0 Spell and/or Trap Cards from your Hand." };
        yield return others;
        if (monster.Chosen.Count != 1 || others.Chosen.Count != 2) yield break;
        var pick = ctx.PickAtRandom(3);
        yield return pick;
        // 0058FA90 state 0x78: the owner is told which card the opponent took (dlg 0x108), with OK.
        var taken = pick.Index == 0 ? monster.Chosen[0] : others.Chosen[pick.Index - 1];
        yield return ctx.Announce($"Your opponent selected \"@2{taken.Card.Name}@0\".");
        bool summoned = pick.Index == 0 && ctx.FreeMonsterZones > 0 && ctx.CanSpecialSummon && monster.Chosen[0].Card.CanBeSpecialSummoned;
        if (summoned) yield return ctx.SpecialSummonAskingPosition(monster.Chosen[0]);
        else yield return ctx.Discard(monster.Chosen[0]);
        foreach (var card in others.Chosen) yield return ctx.Discard(card);
    }
}
