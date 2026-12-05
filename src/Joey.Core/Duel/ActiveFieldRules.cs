using Joey.Cards;

namespace Joey.Core;

/// <summary>A field rule in effect, with the face-up card it comes from.</summary>
public sealed record ActiveFieldRule(FieldRule Rule, RuleScope Affects, int Owner, DuelZone Zone, int Slot, Card Card);

public sealed partial class Duel
{
    /// <summary>Every field rule in effect now, each with its source card.</summary>
    public IReadOnlyList<ActiveFieldRule> ActiveFieldRules()
    {
        var active = new List<ActiveFieldRule>();
        foreach (var source in FieldRuleSources().Where(SourceInEffect))
        {
            int slot = Enumerable.Range(0, 5).First(z =>
                ReferenceEquals(Monsters[source.Owner, z], source.Card) || ReferenceEquals(Spells[source.Owner, z], source.Card));
            var zone = ReferenceEquals(Monsters[source.Owner, slot], source.Card) ? DuelZone.Monster : DuelZone.SpellTrap;
            foreach (var effect in source.Behavior.FieldRules)
                active.Add(new(effect.Rule, effect.Affects, source.Owner, zone, slot, source.Card));
        }
        return active;
    }

    /// <summary>
    /// A rule imposed by a face-up card applies to <paramref name="side"/>. Derived on demand from the
    /// board, so it ends as soon as its card leaves, turns face-down or changes controller. A Trap's
    /// rules stop while another card negates Trap effects for its controller (native 00598D70:
    /// Jinzo or Royal Decree switch off Royal Command), but a card that negates Traps is not switched
    /// off by another one.
    /// </summary>
    internal bool FieldRuleActive(FieldRule rule, int side) =>
        FieldRuleSources().Any(source => source.Behavior.FieldRules.Any(effect =>
            effect.Rule == rule && Affects(effect, source.Owner, side)) && SourceInEffect(source));

    /// <summary>
    /// The face-up monster in <paramref name="side"/>'s zone cannot be chosen by a targeted card that
    /// checks the shield (native 0056C510: face-up, in a Monster Card Zone, of the shielded Type).
    /// </summary>
    internal bool TargetShielded(int side, int zone)
    {
        if (side is < 0 or > 1 || zone is < 0 or >= 5 || Monsters[side, zone] is not { } monster || MonsterFaceDown[side, zone])
            return false;
        return FieldRuleSources().Where(SourceInEffect).Any(source => source.Behavior.FieldRules.Any(effect =>
            effect.Rule == FieldRule.ShieldTypeFromTargeting && Affects(effect, source.Owner, side) &&
            effect.MonsterType == EffectiveMonsterType(side, monster)));
    }

    /// <summary>Traps cannot be activated by <paramref name="side"/>.</summary>
    internal bool TrapsCannotBeActivated(int side) => SpellTrapsLocked || FieldRuleActive(FieldRule.CannotActivateTraps, side);

    /// <summary>The effects of <paramref name="side"/>'s face-up Traps are negated.</summary>
    internal bool TrapEffectsNegated(int side) => FieldRuleActive(FieldRule.NegateTrapEffects, side);

    internal bool GraveyardBanishLocked(int side) => FieldRuleActive(FieldRule.CannotBanishFromGraveyards, side);

    internal bool SpellEffectsNegated(int side) => FieldRuleActive(FieldRule.NegateSpellEffects, side);

    /// <summary>Spell Cards must be Set before they are activated (Anti-Spell Fragrance, native 0057E650): none can be
    /// activated from the active player's hand.</summary>
    internal bool HandSpellsMustBeSet => FieldRuleActive(FieldRule.SpellsMustBeSetFirst, ActivePlayer);

    /// <summary>The Spell/Trap Zone a Spell activated from the hand would use, or -1 (full, or Spells must be Set).</summary>
    public int HandSpellZone() => HandSpellsMustBeSet ? -1 : FirstFreeSpellZone();

    /// <summary>A Set Spell can be activated now: under Anti-Spell Fragrance only from the turn after it was Set
    /// (native 005686E0 leaves out the "usable this turn" flag of a Spell Set while it is face-up).</summary>
    internal bool SetSpellReady(int side, int slot) =>
        !FieldRuleActive(FieldRule.SpellsMustBeSetFirst, side) || spellSetTurn[side, slot] < Turn;

    /// <summary>The effects of this face-up Spell/Trap, controlled by <paramref name="side"/>, are negated
    /// (Jinzo for Traps, Imperial Order for Spells, The Emperor's Holiday for Equip Cards).</summary>
    internal bool CardEffectsNegated(Card card, int side) => NegatedThisTurn(card) || card.ClassCode switch
    {
        21 => TrapEffectsNegated(side),
        22 => SpellEffectsNegated(side) || card.SpellSubtype == 3 && FieldRuleActive(FieldRule.NegateEquipEffects, side),
        _ => false,
    };

    private static bool Affects(FieldRuleEffect effect, int owner, int side) => effect.Affects switch
    {
        RuleScope.Controller => side == owner,
        RuleScope.Opponent => side != owner,
        RuleScope.EquippedMonster => false, // only per monster, see EffectiveMonsterType
        _ => true,
    };

    private bool SourceInEffect((CardBehavior Behavior, Card Card, int Owner) source)
    {
        if (source.Card.ClassCode != 21 || NegatesTraps(source.Behavior)) return true;
        return !FieldRuleSources().Any(other => !ReferenceEquals(other.Card, source.Card) &&
            other.Behavior.FieldRules.Any(effect => effect.Rule == FieldRule.NegateTrapEffects &&
                Affects(effect, other.Owner, source.Owner)));
    }

    private static bool NegatesTraps(CardBehavior behavior) =>
        behavior.FieldRules.Any(effect => effect.Rule == FieldRule.NegateTrapEffects);

    private IEnumerable<(CardBehavior Behavior, Card Card, int Owner)> FieldRuleSources()
    {
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
        {
            if (Monsters[side, slot] is Card monster && !MonsterFaceDown[side, slot] &&
                CardRegistry.For(monster.Id) is { FieldRules.Count: > 0 } fromMonster)
                yield return (fromMonster, monster, side);
            if (Spells[side, slot] is Card spell && !SpellFaceDown[side, slot] &&
                CardRegistry.For(spell.Id) is { FieldRules.Count: > 0 } fromSpell)
                yield return (fromSpell, spell, side);
        }
    }
}
