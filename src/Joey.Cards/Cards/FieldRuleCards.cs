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

// "All Dragon-Type monsters cannot be targeted by Spell Cards, Trap Cards, or other effects that
// specifically designate a target." A face-up "Lord of D." on either field (005699C0) shields face-up
// Dragons in the candidate filters that call 0056C510 (Equip Spells and most targeted cards).
[CardId(740)]
public sealed class LordOfD : EffectMonster
{
    private const int Dragon = 1;

    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } =
        [new(FieldRule.ShieldTypeFromTargeting) { MonsterType = Dragon }];
}

// "As long as this card remains face-up on the field, negate the effects of all Spell Cards. Pay 700 Life
// Points during each of your Standby Phases. If you cannot, this card is destroyed."
// Spells can still be activated, but their effects do nothing; face-up Spells (Equip and Continuous) stop acting.
[CardId(1154)]
public sealed class ImperialOrder : TrapCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.NegateSpellEffects)];

    // The CPU plays it when the opponent has more Spells face-up than it has itself.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTrapsOf(ctx.Opponent).Count(card => !card.FaceDown && !card.IsFieldSpell) >
        ctx.Board.SpellTrapsOf(ctx.Owner).Count(card => !card.FaceDown && !card.IsFieldSpell);

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfSpellTrap is not { } self) yield break;
        yield return ctx.Board.LifePoints[ctx.Owner] > 700 ? ctx.LoseLifePoints(700) : ctx.Destroy(self);
    }
}

// "Negate the effects of all Equip Cards." Their bonuses and riders stop while this card is face-up.
[CardId(1537)]
public sealed class TheEmperorsHoliday : TrapCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.NegateEquipEffects)];

    // The CPU plays it when the opponent has an Equip Card face-up and it has none.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTrapsOf(ctx.Opponent).Any(card => !card.FaceDown && EquipmentEffects.For(card.Card.Id) is not null) &&
        !ctx.Board.SpellTrapsOf(ctx.Owner).Any(card => !card.FaceDown && EquipmentEffects.For(card.Card.Id) is not null);
}

// "As long as this card remains face-up on the field, both players must first Set Spell Cards when they use them and
// cannot activate them until their next turn." Native callback 00583F30 is empty: the rule is checked by the hand
// activation gate 0057E650 and by 005686E0, which leaves out the "usable this turn" flag of a Spell Set meanwhile.
[CardId(1180)]
public sealed class AntiSpellFragrance : TrapCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.SpellsMustBeSetFirst)];
}

// "Monster Cards cannot be played face-down. Monsters Set in Defense Position are played face-up on the field and are
// considered summoned." Native rule id 0x47F (005699C0): 00570AC0 gates, 005754A0 skips turning a monster face-down, and
// the placement routines 005AD740/005ADB10 force the face-up bit, so a Set lands as a face-up Defense Position summon.
[CardId(1151)]
public sealed class LightOfIntervention : TrapCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.MonstersCannotBeFaceDown)];
}

// "As long as this card remains face-up on the field, both you and your opponent must pay 500 Life Points per card to
// play or Set cards from your respective hands." Native callback 00583F30 is empty: the rule is the count 005699C0(0x436)
// read by the hand-play gates 00570A10/0057EAC0 and paid by 0059D040 at each placement from the hand.
[CardId(1078)]
public sealed class ChainEnergy : SpellCard
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.HandPlaysCostLifePoints)];
}
