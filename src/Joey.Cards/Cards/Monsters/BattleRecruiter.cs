namespace Joey.Cards;

// "When this card is sent to the Graveyard as a result of battle, you may select 1 <ATTRIBUTE>
// monster with an ATK of 1500 or less from your Deck and Special Summon it to the field in
// face-up Attack Position."
public abstract class BattleRecruiter(CardAttribute attribute) : EffectMonster
{
    public override IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx)
    {
        if (ctx.From == CardZone.Field && ctx.DestroyedByBattle)
            yield return ctx.RecruitFromDeck(card =>
                card.IsMonster && card.Attack <= 1500 && card.Attribute == attribute);
    }
}

[CardId(1123)] public sealed class MysticTomato() : BattleRecruiter(CardAttribute.Dark);
[CardId(1108)] public sealed class GiantRat() : BattleRecruiter(CardAttribute.Earth);
[CardId(1117)] public sealed class ShiningAngel() : BattleRecruiter(CardAttribute.Light);
[CardId(1110)] public sealed class UfoTurtle() : BattleRecruiter(CardAttribute.Fire);
[CardId(1119)] public sealed class MotherGrizzly() : BattleRecruiter(CardAttribute.Water);
[CardId(1120)] public sealed class FlyingKamakiri1() : BattleRecruiter(CardAttribute.Wind);
