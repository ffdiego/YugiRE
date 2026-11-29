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

/// <summary>ATK/DEF change, either until the end of the turn or while on the field.</summary>
public sealed record StatModifier(int Attack, int Defense, bool UntilEndOfTurn) : CardModifier;

/// <summary>Manual position changes are refused through the given turn.</summary>
public sealed record PositionLockModifier(int ThroughTurn) : CardModifier;

/// <summary>Control returns to <see cref="RestoreSide"/> in the End Phase of <see cref="Turn"/>.</summary>
public sealed record ControlReturnModifier(int Controller, int RestoreSide, int Turn) : CardModifier;

public sealed partial class DemoDuel
{
    private readonly Dictionary<Card, List<CardModifier>> modifiers = new(ReferenceEqualityComparer.Instance);

    public IReadOnlyList<CardModifier> Modifiers(Card card) =>
        modifiers.TryGetValue(card, out var list) ? list.AsReadOnly() : [];

    private T? Modifier<T>(Card card) where T : CardModifier => Modifiers(card).OfType<T>().FirstOrDefault();

    private bool CannotAttack(Card card) =>
        Modifiers(card).OfType<CannotAttackModifier>().Any(modifier =>
            modifier.Lifetime != ModifierLifetime.WhileSourceFaceUp || IsFaceUpOnField(modifier.From));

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

    internal void AddStat(Card target, int attack, int defense, bool untilEndOfTurn) =>
        AddModifier(target, new StatModifier(attack, defense, untilEndOfTurn));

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

    private void ExpireTurnModifiers() => RemoveModifiers(modifier => modifier is StatModifier { UntilEndOfTurn: true });

    private void RemoveModifiers(Predicate<CardModifier> match, Card? only = null)
    {
        foreach (var (target, list) in modifiers.ToArray())
            if ((only is null || ReferenceEquals(target, only)) && list.RemoveAll(match) > 0 && list.Count == 0)
                modifiers.Remove(target);
    }

    private CommandResult ApplyCardModifier(ApplyCardModifierCommand command)
    {
        if (!TryResolveCardTarget(command.Source, out int slot, out var source) ||
            TargetModifierEffects.For(source.Id) is not { } effect ||
            MonsterFaceDown[command.Side, slot] ||
            effect.OpponentOnly && command.Target.Side == command.Side ||
            !TryResolveCardTarget(command.Target, out _, out var target))
            return new(CommandOutcome.Skipped, "The modifier source or target is no longer eligible.");
        CardModifier modifier = effect.Kind switch
        {
            CardModifierKind.CannotAttack => new CannotAttackModifier(source, effect.Lifetime),
            _ => throw new InvalidOperationException($"Unhandled modifier kind {effect.Kind}."),
        };
        // A source designates one target; a new choice replaces the previous one.
        RemoveModifiers(existing => existing.GetType() == modifier.GetType() && ReferenceEquals(existing.Source, source));
        AddModifier(target, modifier);
        return new(CommandOutcome.Applied);
    }
}
