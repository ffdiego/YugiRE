using Joey.Cards;

namespace Joey.Core;

/// <summary>Bridge from duel events to the card classes in Joey.Cards.</summary>
internal static class CardEffects
{
    public static CardInfo Info(Card card) =>
        new(card.Id, card.Name, card.IsMonster, card.Attack, card.Defense, card.Level,
            (CardAttribute)(card.Properties >> 29 & 7), card.IsMonster ? MonsterSubtypeCatalog.Kind(card.Id) : MonsterKind.None)
        {
            IsRitualSpell = RitualSearchRules.IsRitualSpell(card),
            IsRitualMonster = RitualSearchRules.IsRitualMonster(card),
            CanBeSpecialSummoned = card.IsMonster && !NormalSummonRules.IsFlipOnlySummon(card),
            IsSpell = card.ClassCode == 22,
            IsTrap = card.ClassCode == 21,
        };
}
