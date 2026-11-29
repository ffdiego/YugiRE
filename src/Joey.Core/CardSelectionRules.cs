namespace Joey.Core;

/// <summary>Position in the source zone (not the DAT catalog index) identifies each copy.</summary>
public enum CardSelectionSource { Deck, Graveyard, Hand }
/// <summary>Effect: the picks go back to the card class that asked (A10), which then moves them.</summary>
public enum CardSelectionDestination { Hand, Field, Graveyard, Deck, Effect }
public enum CardSelectionFilter { CardEffect, Spell, Trap, MonsterAttackAtMost1500, MonsterDefenseAtMost1500, MonsterAttributeAttackAtMost1500, SameNameMonster, AnyMonster, RitualSpell, RitualMonster, Polymerization, AnyCard }
public enum CardSelectionPosition { FaceUpAttack, FaceDownDefense }
public sealed record CardSelectionCandidate(int SourceIndex, Card Card);

public sealed record PendingCardSelection(
    int Owner, CardSelectionSource Source, CardSelectionDestination Destination,
    CardSelectionFilter Filter, IReadOnlyList<CardSelectionCandidate> EligibleCards,
    int MinSelections, int MaxSelections, ushort EffectResourceId, byte? RequiredAttributeCode = null,
    ushort? RequiredResourceId = null, bool MaySelectFaceDownDefense = false,
    CardSelectionPosition SummonPosition = CardSelectionPosition.FaceUpAttack, int? HandSourceSide = null,
    Func<Card, bool>? Predicate = null, Func<Card, int>? CpuPreference = null)
{
    public int SourceSide => HandSourceSide ?? Owner;

    /// <summary>A selection whose eligibility comes from a card class (A10).</summary>
    public bool FromCardEffect => Filter == CardSelectionFilter.CardEffect;

    public bool Accepts(Card card) => Predicate?.Invoke(card) ??
        CardSelectionRules.IsEligible(card, Filter, RequiredAttributeCode, RequiredResourceId);
}

/// <summary>
/// Shared selection contract: currently resolves Graveyard -> Hand (P018)
/// Deck -> Hand (P006), and Deck -> Field (P164).
/// </summary>
public static class CardSelectionRules
{
    public static CardSelectionFilter? FlipGraveyardFilter(ushort resourceId) => resourceId switch
    {
        FlipEffectRules.MagicianOfFaith => CardSelectionFilter.Spell,
        FlipEffectRules.MaskOfDarkness => CardSelectionFilter.Trap,
        _ => null
    };



    public const ushort NimbleMomonga = 1115;
    public const ushort GiantGerm = 1114;
    public const ushort SpearCretin = 1116;

    // Catalogued callback family P168; both effects are battle-destruction only.
    public static bool BattleSameNameRecruiter(ushort resourceId) =>
        resourceId is NimbleMomonga or GiantGerm;

    internal static (int Side, int Delta)? BattleSameNameLifeChange(ushort resourceId, int owner) => resourceId switch
    {
        NimbleMomonga => (owner, 1000),
        GiantGerm => (1 - owner, -500),
        _ => null
    };

    // Original DAT: class 22 = Spell, 21 = Trap (not the reverse).
    public static bool IsEligible(Card card, CardSelectionFilter filter, byte? requiredAttributeCode = null, ushort? requiredResourceId = null) => filter switch
    {
        CardSelectionFilter.AnyCard => true,
        CardSelectionFilter.Spell => card.ClassCode == 22,
        CardSelectionFilter.Trap => card.ClassCode == 21,
        CardSelectionFilter.MonsterAttackAtMost1500 => card.IsMonster && card.Attack <= 1500,
        CardSelectionFilter.MonsterDefenseAtMost1500 => card.IsMonster && card.Defense <= 1500,
        CardSelectionFilter.MonsterAttributeAttackAtMost1500 =>
            card.IsMonster && card.Attack <= 1500 &&
            requiredAttributeCode is >= 1 and <= 6 &&
            (byte)(card.Properties >> 29 & 7) == requiredAttributeCode,
        CardSelectionFilter.SameNameMonster => card.IsMonster &&
            requiredResourceId is ushort id && card.Id == id,
        CardSelectionFilter.AnyMonster => card.IsMonster,
        CardSelectionFilter.RitualSpell => RitualSearchRules.IsRitualSpell(card),
        CardSelectionFilter.RitualMonster => RitualSearchRules.IsRitualMonster(card),
        CardSelectionFilter.Polymerization => FusionRules.Supports(card),
        _ => false
    };

    public static IReadOnlyList<CardSelectionCandidate> Candidates(
        IReadOnlyList<Card> source, CardSelectionFilter filter, byte? requiredAttributeCode = null,
        ushort? requiredResourceId = null) =>
        Array.AsReadOnly(source.Select((card, index) => new CardSelectionCandidate(index, card))
            .Where(option => IsEligible(option.Card, filter, requiredAttributeCode, requiredResourceId)).ToArray());
}
