using Joey.Cards;

namespace Joey.Core;

/// <summary>Bridge from duel events to the card classes in Joey.Cards.</summary>
internal static class CardEffects
{
    private static readonly MonsterCard PlainMonster = new();

    /// <summary>A monster's card class, or a plain monster when it has none.</summary>
    public static MonsterCard Behavior(Card card) => CardRegistry.For(card.Id) as MonsterCard ?? PlainMonster;

    public static CardInfo Info(Card card) =>
        new(card.Id, card.Name, card.IsMonster, card.Attack, card.Defense, card.Level,
            (CardAttribute)(card.Properties >> 29 & 7), card.IsMonster ? MonsterSubtypeCatalog.Kind(card.Id) : MonsterKind.None)
        {
            FusionMaterials = FusionRules.Recipe(card) ?? [],
            IsRitualSpell = RitualSearchRules.IsRitualSpell(card),
            IsRitualMonster = RitualSearchRules.IsRitualMonster(card),
            CanBeSpecialSummoned = card.IsMonster && !NormalSummonRules.IsFlipOnlySummon(card),
            RequiresSpecialSummon = card.IsMonster && NormalSummonRules.RequiresSpecialSummon(card),
            IsSpell = card.ClassCode == 22,
            MonsterType = card.IsMonster ? card.ClassCode : 0,
            IsTrap = card.ClassCode == 21,
            SpellSubtype = card.SpellSubtype,
            HasFlipEffect = card.IsMonster && (CardRegistry.For(card.Id) is FlipMonster ||
                card.Description.TrimStart().StartsWith("FLIP", StringComparison.Ordinal)),
        };
}
