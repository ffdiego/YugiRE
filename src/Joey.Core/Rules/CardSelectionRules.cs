namespace Joey.Core;

/// <summary>Position in the source zone (not the DAT catalog index) identifies each copy.</summary>
public enum CardSelectionSource { Deck, Graveyard, Hand, Banished, FusionDeck }
/// <summary>Effect: the picks go back to the card class that asked (A10), which then moves them.</summary>
public enum CardSelectionDestination { Hand, Field, Graveyard, Deck, Effect }
public enum CardSelectionFilter { CardEffect, Spell, Trap, MonsterAttackAtMost1500, MonsterDefenseAtMost1500, MonsterAttributeAttackAtMost1500, SameNameMonster, AnyMonster, RitualSpell, RitualMonster, Polymerization, AnyCard }
public enum CardSelectionPosition { FaceUpAttack, FaceDownDefense }
public sealed record CardSelectionCandidate(int SourceIndex, Card Card)
{
    /// <summary>For a list spanning both sides: where the card lies, and its index there
    /// (<see cref="SourceIndex"/> then only identifies the option).</summary>
    public int? Side { get; init; }
    public int? ZoneIndex { get; init; }

    /// <summary>For a list spanning the hand and the Deck: the zone the card lies in.</summary>
    public DuelZone? Zone { get; init; }
}

public sealed record PendingCardSelection(
    int Owner, CardSelectionSource Source, CardSelectionDestination Destination,
    CardSelectionFilter Filter, IReadOnlyList<CardSelectionCandidate> EligibleCards,
    int MinSelections, int MaxSelections, ushort EffectResourceId, byte? RequiredAttributeCode = null,
    ushort? RequiredResourceId = null, bool MaySelectFaceDownDefense = false,
    CardSelectionPosition SummonPosition = CardSelectionPosition.FaceUpAttack, int? HandSourceSide = null,
    Func<Card, bool>? Predicate = null, Func<Card, int>? CpuPreference = null)
{
    public int SourceSide => HandSourceSide ?? Owner;

    /// <summary>A card effect discards the picks from the hand (presented by the native discard window).</summary>
    public bool Discards { get; init; }

    /// <summary>The card's native text, shown with OK before the human picks.</summary>
    public string? Prompt { get; init; }

    /// <summary>One list of the hand's cards, then the Deck's (Elegant Egotist, native 00599E30 case 0x13D).</summary>
    public bool HandAndDeck { get; init; }

    /// <summary>How many the CPU picks when the card decides it (null: <see cref="MaxSelections"/>).</summary>
    public int? CpuSelections { get; init; }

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



    public const ushort NimbleMomonga = 1115;
    public const ushort GiantGerm = 1114;
    public const ushort SpearCretin = 1116;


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
