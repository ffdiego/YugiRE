namespace Joey.Cards;

// "As long as this card remains face-up on the field, all Trap Cards cannot be activated. The effects
// of all face-up Trap Cards are also negated."
[CardId(751)]
public sealed class Jinzo : EffectMonster
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } =
        [new(FieldRule.CannotActivateTraps), new(FieldRule.NegateTrapEffects)];
}

// "Negate all other Trap effects." The native gate (00598D70) also refuses Trap activations while
// it is face-up, as the sandbox did before.
[CardId(1033)]
public sealed class RoyalDecree : TrapCard
{
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTrapsOf(ctx.Opponent).Count(card => !card.IsFieldSpell) >= 2;

    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } =
        [new(FieldRule.CannotActivateTraps), new(FieldRule.NegateTrapEffects)];
}

// "Negates the activation and effects of all Flip Effect monsters."
[CardId(1530)]
public sealed class RoyalCommand : TrapCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.NegateFlipEffects)];
}
