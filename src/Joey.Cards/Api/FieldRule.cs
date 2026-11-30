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
}

/// <summary>Which players a field rule applies to, seen from the card's controller.</summary>
public enum RuleScope { BothPlayers, Controller, Opponent }

public sealed record FieldRuleEffect(FieldRule Rule, RuleScope Affects = RuleScope.BothPlayers);
