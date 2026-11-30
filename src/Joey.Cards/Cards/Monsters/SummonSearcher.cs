namespace Joey.Cards;

// "When this card is summoned (excluding Special Summon), you may move 1 <card> from your
// Deck to your hand. The Deck is then shuffled."
public abstract class SummonSearcher(Func<CardInfo, bool> filter) : EffectMonster
{
    public override IEnumerable<EffectStep> OnSummoned(EffectContext ctx, DuelEventView e)
    {
        if (e.SpecialSummon) yield break;
        var pick = ctx.ChooseFromDeck(filter, min: 0, max: 1, card => 1);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.AddToHand(card);
        if (pick.Chosen.Count > 0) yield return ctx.ShuffleDeck(ctx.Owner);
    }
}

[CardId(1122)] public sealed class SonicBird() : SummonSearcher(card => card.IsRitualSpell);
[CardId(1109)] public sealed class SenjuOfTheThousandHands() : SummonSearcher(card => card.IsRitualMonster);

// "When this card is summoned (excluding Special Summon), you can add 1 "Gazelle the King of
// Mythical Beasts" from your Deck to your hand."
[CardId(1240)] public sealed class Berfomet() : SummonSearcher(card => card.Name == "Gazelle the King of Mythical Beasts");
