namespace Joey.Cards;

// "When this card is sent to the Graveyard as a result of battle, you may select 1 <ATTRIBUTE>
// monster with an ATK of 1500 or less from your Deck and Special Summon it to the field in
// face-up Attack Position."
public abstract class BattleRecruiter(CardAttribute attribute) : EffectMonster
{
    public override IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx)
    {
        if (ctx.From != CardZone.Field || !ctx.DestroyedByBattle || ctx.FreeMonsterZones == 0) yield break;
        var pick = ctx.ChooseFromDeck(card => card.IsMonster && card.Attack <= 1500 && card.Attribute == attribute,
            min: 0, max: 1, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.SpecialSummon(card);
        // The Deck was searched: it is shuffled afterwards, as in the previous sandbox flow.
        if (pick.Chosen.Count > 0) yield return ctx.ShuffleDeck(ctx.Owner);
    }
}

[CardId(1123)] public sealed class MysticTomato() : BattleRecruiter(CardAttribute.Dark);
[CardId(1108)] public sealed class GiantRat() : BattleRecruiter(CardAttribute.Earth);
[CardId(1117)] public sealed class ShiningAngel() : BattleRecruiter(CardAttribute.Light);
[CardId(1110)] public sealed class UfoTurtle() : BattleRecruiter(CardAttribute.Fire);
[CardId(1119)] public sealed class MotherGrizzly() : BattleRecruiter(CardAttribute.Water);
[CardId(1120)] public sealed class FlyingKamakiri1() : BattleRecruiter(CardAttribute.Wind);
