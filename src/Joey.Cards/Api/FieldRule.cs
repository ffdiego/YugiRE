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
    /// <summary>Face-up monsters of <see cref="FieldRuleEffect.MonsterType"/> cannot be chosen by the
    /// targeted cards that check this shield. In the original only the Equip Spells' common candidate
    /// filter (0057A470), Blast Juggler (0057A630) and De-Fusion (0057C3B0) call it (0056C510).</summary>
    ShieldTypeFromTargeting,
}

/// <summary>Which players a field rule applies to, seen from the card's controller.</summary>
public enum RuleScope { BothPlayers, Controller, Opponent }

public sealed record FieldRuleEffect(FieldRule Rule, RuleScope Affects = RuleScope.BothPlayers)
{
    /// <summary>For <see cref="FieldRule.ShieldTypeFromTargeting"/>: the shielded monster Type.</summary>
    public int MonsterType { get; init; }
}
