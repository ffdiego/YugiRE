namespace Joey.Cards;

/// <summary>A rule a face-up card imposes on the field while it stays face-up.</summary>
public enum FieldRule
{
    /// <summary>Trap Cards cannot be activated.</summary>
    CannotActivateTraps,
    /// <summary>The effects of face-up Trap Cards are negated (other than one that imposes this rule).</summary>
    NegateTrapEffects,
    /// <summary>FLIP effects are not activated.</summary>
    NegateFlipEffects,
    /// <summary>No monster can be Normal Summoned, Set, Flip Summoned or Special Summoned,
    /// except by this card's own effect.</summary>
    CannotSummon,
    /// <summary>No monster can be offered as a Tribute (summons, costs and effects).</summary>
    CannotTribute,
    /// <summary>Face-up monsters of <see cref="FieldRuleEffect.MonsterType"/> cannot be chosen by targeted
    /// cards (<see cref="FieldMonster.Shielded"/>). The original checks it (0056C510) in 39 places: the
    /// candidate filters of the Equip Spells (0057A470) and most targeted cards, several availability
    /// checks (Trap Hole, Negate Attack, Magic Cylinder…) and the ritual primary 005999D0.</summary>
    ShieldTypeFromTargeting,
    /// <summary>The effects of face-up and resolving Spell Cards are negated (Imperial Order).</summary>
    NegateSpellEffects,
    /// <summary>The effects of Equip Cards are negated: their bonuses and riders (The Emperor's Holiday).</summary>
    NegateEquipEffects,
    /// <summary>Every card sent to a Graveyard is removed from play instead (Banisher of the Light).</summary>
    BanishInsteadOfGraveyard,
    /// <summary>Face-up monsters on the affected side (or the equipped monster) are treated as <see cref="FieldRuleEffect.MonsterType"/> (Parasite Paracide: Insect; Dragonic Attack: Dragon);
    /// with MonsterType 0 the type is the one the controller chose when the card was activated (DNA Surgery).</summary>
    TreatMonstersAsType,
    /// <summary>Spell Cards must be Set first and cannot be activated until their controller's next turn
    /// (Anti-Spell Fragrance).</summary>
    SpellsMustBeSetFirst,
    /// <summary>No card in either Graveyard can be removed from play by the affected player (Kycoo the Ghost
    /// Destroyer, native 00570BB0 in the Graveyard-banish availabilities and summon procedure 005AB640).</summary>
    CannotBanishFromGraveyards,
    /// <summary>No monster can be Special Summoned (Jowgen the Spiritualist, native 00570AF0).</summary>
    CannotSpecialSummon,
    /// <summary>Monsters cannot be placed face-down: a Set from the hand is a face-up Defense Position summon, a face-down
    /// Special Summon is face-up, and effects do not turn monsters face-down (Light of Intervention, native 005699C0(0x47F)
    /// in 00570AC0, 005754A0, 005AD740 and 005ADB10).</summary>
    MonstersCannotBeFaceDown,
    /// <summary>Each face-up copy makes both players pay 500 Life Points per card played or Set from the hand; a hand play
    /// is allowed only while that cost is below the player's Life Points (Chain Energy, native 005699C0(0x436) in 00570A10,
    /// 0057EAC0 and 0059D040).</summary>
    HandPlaysCostLifePoints,
}

/// <summary>Which players a field rule applies to, seen from the card's controller. <see cref="EquippedMonster"/>
/// applies only to the monster an Equip Card is linked to (supported by <see cref="FieldRule.TreatMonstersAsType"/>).</summary>
public enum RuleScope { BothPlayers, Controller, Opponent, EquippedMonster }

public sealed record FieldRuleEffect(FieldRule Rule, RuleScope Affects = RuleScope.BothPlayers)
{
    /// <summary>For <see cref="FieldRule.ShieldTypeFromTargeting"/>: the shielded monster Type.</summary>
    public int MonsterType { get; init; }
}
