using Joey.Cards;

namespace Joey.Core;

/// <summary>A status on one card instance, owned by the instance that applied it.</summary>
public sealed record CardModifier(CardModifierKind Kind, Card Source, ModifierLifetime Lifetime);

public sealed partial class DemoDuel
{
    private readonly Dictionary<Card, List<CardModifier>> modifiers = new(ReferenceEqualityComparer.Instance);

    public IReadOnlyList<CardModifier> Modifiers(Card card) =>
        modifiers.TryGetValue(card, out var list) ? list.AsReadOnly() : [];

    private bool HasActiveModifier(Card card, CardModifierKind kind) =>
        Modifiers(card).Any(modifier => modifier.Kind == kind && IsActive(modifier));

    private bool IsActive(CardModifier modifier) =>
        modifier.Lifetime != ModifierLifetime.WhileSourceFaceUp || IsFaceUpOnField(modifier.Source);

    private bool IsFaceUpOnField(Card card)
    {
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
            if (ReferenceEquals(Monsters[side, slot], card)) return !MonsterFaceDown[side, slot];
        return false;
    }

    // A source keeps one designated target per kind; a new choice replaces the old one.
    private void AddModifier(Card target, CardModifier modifier)
    {
        RemoveModifiers(existing => ReferenceEquals(existing.Source, modifier.Source) && existing.Kind == modifier.Kind);
        if (!modifiers.TryGetValue(target, out var list)) modifiers[target] = list = [];
        list.Add(modifier);
    }

    // Called when a card leaves the field: drops what it carries and what it applied.
    private void ClearModifiers(Card departing)
    {
        modifiers.Remove(departing);
        RemoveModifiers(modifier => ReferenceEquals(modifier.Source, departing));
    }

    private void RemoveModifiers(Predicate<CardModifier> match)
    {
        foreach (var (target, list) in modifiers.ToArray())
            if (list.RemoveAll(match) > 0 && list.Count == 0) modifiers.Remove(target);
    }

    private CommandResult ApplyCardModifier(ApplyCardModifierCommand command)
    {
        if (!TryResolveCardTarget(command.Source, out int slot, out var source) ||
            TargetModifierEffects.For(source.Id) is not { } effect ||
            MonsterFaceDown[command.Side, slot] ||
            effect.OpponentOnly && command.Target.Side == command.Side ||
            !TryResolveCardTarget(command.Target, out _, out var target))
            return new(CommandOutcome.Skipped, "The modifier source or target is no longer eligible.");
        AddModifier(target, new(effect.Kind, source, effect.Lifetime));
        return new(CommandOutcome.Applied);
    }
}
