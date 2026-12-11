using Joey.Cards;

namespace Joey.Core;

/// <summary>A lasting status on one card instance. Leaving the field drops it.</summary>
public abstract record CardModifier
{
    /// <summary>The instance that applied it, when the status depends on that source.</summary>
    public virtual Card? Source => null;
}

/// <summary>The card cannot attack while its source satisfies the lifetime.</summary>
public sealed record CannotAttackModifier(Card From, ModifierLifetime Lifetime) : CardModifier
{
    public override Card? Source => From;
}

/// <summary>A link from <see cref="From"/>: ATK halved while it is face-up on the field (Mirror Wall).</summary>
public sealed record HalvedAttackModifier(Card From) : CardModifier
{
    public override Card? Source => From;
}

/// <summary>ATK/DEF change, either until the end of the turn or while on the field.</summary>
public sealed record StatModifier(int Attack, int Defense, bool UntilEndOfTurn) : CardModifier
{
    /// <summary>The change lasts through the End Phase of this turn number (e.g. the opponent's next turn).</summary>
    public int? ThroughTurn { get; init; }
}

/// <summary>The Monster Type the controller chose for this card's rule (DNA Surgery).</summary>
public sealed record ChosenTypeModifier(int Type) : CardModifier;

/// <summary>The option the controller chose for this card (ChooseOption.Remember; 7 Completed's ATK/DEF).</summary>
public sealed record ChosenOptionModifier(int Option) : CardModifier;
/// <summary>This face-up Spell/Trap is linked to <paramref name="Target"/> (Mask of Dispel) and is destroyed when it leaves.</summary>
public sealed record SpellTrapLinkModifier(Card Target) : CardModifier;
/// <summary>The opponent <paramref name="Side"/> may tribute this monster during <paramref name="Turn"/> (Soul Exchange).</summary>
public sealed record TributableByModifier(int Side, int Turn) : CardModifier;

/// <summary>Manual position changes are refused through the given turn.</summary>
public sealed record PositionLockModifier(int ThroughTurn) : CardModifier;

/// <summary>Control returns to <see cref="RestoreSide"/> in the End Phase of <see cref="Turn"/>.</summary>
public sealed record ControlReturnModifier(int Controller, int RestoreSide, int Turn) : CardModifier;

/// <summary>The monster is destroyed in the End Phase of <see cref="Turn"/>.</summary>
public sealed record EndPhaseDestructionModifier(int Turn) : CardModifier;

/// <summary>The monster cannot attack during this turn number (Electric Lizard).</summary>
public sealed record NoAttackOnTurnModifier(int Turn) : CardModifier;

/// <summary>Counters gathered by the card on the field (Castle of Dark Illusions' Standby growth).</summary>
public sealed record CounterModifier(int Count) : CardModifier;

/// <summary>The ATK cut of the monster that attacked it this turn is already applied (Rocket Warrior).</summary>
public sealed record AttackCutModifier(int Turn) : CardModifier;

/// <summary>The monster is destroyed when the Battle Phase of <see cref="Turn"/> ends.</summary>
public sealed record BattlePhaseEndDestructionModifier(int Turn) : CardModifier;

/// <summary>The monster destroyed a monster in battle; <see cref="Token"/> comes in the End Phase.</summary>
public sealed record BattleWinTokenModifier(ushort Token) : CardModifier;

/// <summary>A Spell/Trap card has been face-up on the field since <see cref="Turn"/> (turn-counting cards).</summary>
public sealed record FaceUpSinceModifier(int Turn) : CardModifier;

/// <summary>The monster started its own effect in <see cref="Turn"/> (for "once per turn").</summary>
public sealed record MonsterEffectUsedModifier(int Turn) : CardModifier;

/// <summary>The monster was Special Summoned (native bit 3 of the zone word at A55E00, read by Jowgen 0057C2B0).</summary>
public sealed record SpecialSummonedModifier : CardModifier;

public sealed partial class Duel
{
    private readonly Dictionary<Card, List<CardModifier>> modifiers = new(ReferenceEqualityComparer.Instance);

    public IReadOnlyList<CardModifier> Modifiers(Card card) =>
        modifiers.TryGetValue(card, out var list) ? list.AsReadOnly() : [];

    private T? Modifier<T>(Card card) where T : CardModifier => Modifiers(card).OfType<T>().FirstOrDefault();

    private bool CannotAttack(Card card) =>
        Modifiers(card).OfType<CannotAttackModifier>().Any(modifier =>
            modifier.Lifetime != ModifierLifetime.WhileSourceFaceUp || IsFaceUpOnField(modifier.From)) ||
        Modifiers(card).OfType<NoAttackOnTurnModifier>().Any(barred => barred.Turn == Turn);

    private NativeAiAttributeDelta StatDelta(Card card) =>
        Modifiers(card).OfType<StatModifier>().Aggregate(new NativeAiAttributeDelta(0, 0),
            (sum, stat) => new(sum.Attack + stat.Attack, sum.Defense + stat.Defense));

    private bool IsPositionLocked(Card card) =>
        Modifiers(card).OfType<PositionLockModifier>().Any(lockUntil => lockUntil.ThroughTurn >= Turn);

    private bool IsFaceUpOnField(Card card)
    {
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
            if (ReferenceEquals(Monsters[side, slot], card)) return !MonsterFaceDown[side, slot];
        return false;
    }

    private void AddModifier(Card target, CardModifier modifier)
    {
        if (!modifiers.TryGetValue(target, out var list)) modifiers[target] = list = [];
        list.Add(modifier);
    }

    internal void AddStat(Card target, int attack, int defense, bool untilEndOfTurn, int? throughTurn = null) =>
        AddModifier(target, new StatModifier(attack, defense, untilEndOfTurn) { ThroughTurn = throughTurn });

    /// <summary>Replace any modifier of the same type on the target.</summary>
    internal void SetModifier<T>(Card target, T modifier) where T : CardModifier
    {
        RemoveModifiers(existing => existing is T, target);
        AddModifier(target, modifier);
    }

    // Called when a card leaves the field: drops what it carries and what it applied.
    private void ClearModifiers(Card departing)
    {
        modifiers.Remove(departing);
        RemoveModifiers(modifier => ReferenceEquals(modifier.Source, departing));
    }

    private void ExpireTurnModifiers() => RemoveModifiers(modifier =>
        modifier is StatModifier { UntilEndOfTurn: true } || modifier is StatModifier { ThroughTurn: int through } && through <= Turn);

    private void RemoveModifiers(Predicate<CardModifier> match, Card? only = null)
    {
        foreach (var (target, list) in modifiers.ToArray())
            if ((only is null || ReferenceEquals(target, only)) && list.RemoveAll(match) > 0 && list.Count == 0)
                modifiers.Remove(target);
    }

    // 0056DD30: one native half per live link; a Trap source counts only while Traps work.
    private int AttackHalvings(Card card) =>
        Modifiers(card).OfType<HalvedAttackModifier>().Count(link => FaceUpSpellTrapSide(link.From) is int side &&
            !(link.From.ClassCode == 21 && TrapEffectsNegated(side)));

    private int? FaceUpSpellTrapSide(Card card)
    {
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
            if (ReferenceEquals(Spells[side, slot], card)) return SpellFaceDown[side, slot] ? null : side;
        return null;
    }

    // One link per source and monster (0056DC10 is checked before 005747E0 adds it).
    private bool LinkHalvedAttack(Card source, Card target)
    {
        if (Modifiers(target).OfType<HalvedAttackModifier>().Any(link => ReferenceEquals(link.From, source))) return false;
        AddModifier(target, new HalvedAttackModifier(source));
        return true;
    }

    private CommandResult ApplyHalvedAttack(ApplyHalvedAttackCommand command)
    {
        if (!TryResolveCardTarget(command.Source, out _, out var source) ||
            !TryResolveCardTarget(command.Target, out _, out var target))
            return new(CommandOutcome.Skipped, "The link source or target is gone.");
        LinkHalvedAttack(source, target);
        return new(CommandOutcome.Applied);
    }

    // 0058D860: a face-up card that halves opponent attackers links each new attacker.
    // True when a new link changed the attacker's ATK (the battle plan is then recomputed).
    private bool LinkAttackerToHalvingCards(int attackerSide, int attackerSlot)
    {
        if (Monsters[attackerSide, attackerSlot] is not Card attacker) return false;
        int side = 1 - attackerSide;
        bool linked = false;
        for (int slot = 0; slot < 5; slot++)
            if (Spells[side, slot] is Card card && !SpellFaceDown[side, slot] &&
                CardRegistry.For(card.Id).HalvesOpponentAttackers)
                linked |= LinkHalvedAttack(card, attacker);
        return linked;
    }

    private CommandResult ApplyCannotAttack(ApplyCannotAttackCommand command)
    {
        if (!TryResolveCardTarget(command.Source, out int slot, out var source) || MonsterFaceDown[command.Side, slot] ||
            !TryResolveCardTarget(command.Target, out _, out var target))
            return new(CommandOutcome.Skipped, "The modifier source or target is no longer eligible.");
        var modifier = new CannotAttackModifier(source, command.Lifetime);
        // A source designates one target; a new choice replaces the previous one.
        RemoveModifiers(existing => existing is CannotAttackModifier && ReferenceEquals(existing.Source, source));
        AddModifier(target, modifier);
        return new(CommandOutcome.Applied);
    }

}
