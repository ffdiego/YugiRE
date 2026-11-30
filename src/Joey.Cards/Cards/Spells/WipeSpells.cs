namespace Joey.Cards;

// "Destroys all <matching> monsters on the field." Not targets: the monsters are found
// when the card resolves, one destruction at a time in field order (side 0, then 1).
public abstract class MonsterWipe(bool bothSides, Func<FieldMonster, bool> matches) : SpellCard
{
    private IEnumerable<FieldMonster> Targets(EffectContext ctx) =>
        ctx.Board.Monsters.Where(monster => (bothSides || monster.Side == ctx.Opponent) && matches(monster));

    public override bool CanActivate(EffectContext ctx) => Targets(ctx).Any();

    // The CPU plays it when it destroys more of the opponent's monsters than of its own.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        Targets(ctx).Count(monster => monster.Side == ctx.Opponent) > Targets(ctx).Count(monster => monster.Side == ctx.Owner);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => Targets(ctx).Select(ctx.Destroy).ToList();
}

/// <summary>"Destroys all face-up <Type> monsters on the field."</summary>
public abstract class TypeElimination(int type) : MonsterWipe(true, monster => !monster.FaceDown && monster.Card.MonsterType == type);

[CardId(335)] public sealed class DarkHole() : MonsterWipe(true, monster => true);
[CardId(336)] public sealed class Raigeki() : MonsterWipe(false, monster => true);
[CardId(652)] public sealed class WarriorElimination() : TypeElimination(15);
[CardId(659)] public sealed class StainStorm() : TypeElimination(7);
[CardId(661)] public sealed class EradicatingAerosol() : TypeElimination(10);
[CardId(662)] public sealed class BreathOfLight() : TypeElimination(6);
[CardId(663)] public sealed class EternalDraught() : TypeElimination(8);
[CardId(1036)] public sealed class LastDayOfWitch() : TypeElimination(18);
[CardId(1037)] public sealed class ExileOfTheWicked() : TypeElimination(3);

// "Destroys / Returns all <your opponent's> Spell and Trap Cards on the field", the Field
// Spell included; the activated card itself is the resolving link and stays out.
public abstract class SpellTrapWipe(bool bothSides, bool toHand) : SpellCard
{
    private IEnumerable<FieldSpellTrap> Targets(EffectContext ctx) =>
        ctx.Board.SpellTraps.Where(card => (bothSides || card.Side == ctx.Opponent) &&
            !(ctx.SelfSpellTrap is { } self && !card.IsFieldSpell && (card.Side, card.Slot) == (self.Side, self.Slot)));

    public override bool CanActivate(EffectContext ctx) => Targets(ctx).Any();

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        Targets(ctx).Count(card => card.Side == ctx.Opponent) > Targets(ctx).Count(card => card.Side == ctx.Owner);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) =>
        Targets(ctx).Select(card => toHand ? (EffectStep)ctx.ReturnToHand(card) : ctx.Destroy(card)).ToList();
}

[CardId(671)] public sealed class HarpiesFeatherDuster() : SpellTrapWipe(bothSides: false, toHand: false);
[CardId(1061)] public sealed class HeavyStorm() : SpellTrapWipe(bothSides: true, toHand: false);
[CardId(1080)] public sealed class GiantTrunade() : SpellTrapWipe(bothSides: true, toHand: true);
