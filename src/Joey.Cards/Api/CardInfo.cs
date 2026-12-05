namespace Joey.Cards;

/// <summary>Monster Attributes, with the DAT codes (Properties bits 29-31).</summary>
public enum CardAttribute : byte { None = 0, Light = 1, Dark = 2, Water = 3, Fire = 4, Earth = 5, Wind = 6 }

/// <summary>Monster subtype as printed on the card; None for Spells and Traps.</summary>
public enum MonsterKind { None, Normal, Effect, Fusion, Ritual }

/// <summary>Read-only facts about a card, as card code sees them.</summary>
public sealed record CardInfo(ushort Id, string Name, bool IsMonster, int Attack, int Defense, int Level,
    CardAttribute Attribute = CardAttribute.None, MonsterKind Kind = MonsterKind.None)
{
    public bool IsEffectMonster => Kind == MonsterKind.Effect;

    /// <summary>A Ritual Spell / Ritual Monster (engine catalog of the 16 Ritual bindings, EXE 0x005ED060).</summary>
    public bool IsRitualSpell { get; init; }
    public bool IsRitualMonster { get; init; }

    /// <summary>A monster that may be Special Summoned (not a FLIP-only-summon card).</summary>
    public bool CanBeSpecialSummoned { get; init; }

    /// <summary>Cannot be Normal Summoned or Set (e.g. "This card can only be Special Summoned").</summary>
    public bool RequiresSpecialSummon { get; init; }

    public bool IsSpell { get; init; }

    /// <summary>For a Fusion Monster with a known recipe: the resource IDs of its Fusion-Material monsters
    /// (a copy with the alternate-art ID, +2000, counts as the same card); empty otherwise.</summary>
    public IReadOnlyList<ushort> FusionMaterials { get; init; } = [];

    /// <summary>A monster's Type as the DAT class code (3 Fiend, 6 Rock, 7 Machine, 8 Fish,
    /// 10 Insect, 15 Warrior, 18 Spellcaster...); 0 for Spells and Traps.</summary>
    public int MonsterType { get; init; }
    public bool IsTrap { get; init; }

    /// <summary>A Spell's or Trap's DAT subtype (Properties bits 17-19): 2 Field, 3 Equip, 4 Continuous, 5 Quick-Play;
    /// 0 for monsters.</summary>
    public int SpellSubtype { get; init; }

    /// <summary>A monster with a "FLIP:" effect (its class, or its DAT text).</summary>
    public bool HasFlipEffect { get; init; }
}
