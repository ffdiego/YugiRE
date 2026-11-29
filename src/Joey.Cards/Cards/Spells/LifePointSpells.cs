namespace Joey.Cards;

// "Inflicts N points of Direct Damage to your opponent's Life Points."
public abstract class BurnSpell(int damage) : SpellCard
{
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => [ctx.Damage(ctx.Opponent, damage)];
}

[CardId(342)] public sealed class Sparks() : BurnSpell(200);
[CardId(1007)] public sealed class Raimei() : BurnSpell(300);
[CardId(343)] public sealed class Hinotama() : BurnSpell(500);
[CardId(344)] public sealed class FinalFlame() : BurnSpell(600);
[CardId(345)] public sealed class Ookazi() : BurnSpell(800);

// "Increases your Life Points by N points."
public abstract class HealSpell(int amount) : SpellCard
{
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => [ctx.GainLifePoints(ctx.Owner, amount)];
}

[CardId(1006)] public sealed class BlueMedicine() : HealSpell(400);
[CardId(338)] public sealed class RedMedicine() : HealSpell(500);
[CardId(339)] public sealed class GoblinsSecretRemedy() : HealSpell(600);
[CardId(340)] public sealed class SoulOfThePure() : HealSpell(800);
[CardId(341)] public sealed class DianKetoTheCureMaster() : HealSpell(1000);

// "Increases the Life Points of both players by 1000 points."
[CardId(1315)]
public sealed class RainOfMercy : SpellCard
{
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) =>
        [ctx.GainLifePoints(ctx.Owner, 1000), ctx.GainLifePoints(ctx.Opponent, 1000)];
}

// "Inflicts 1000 points of Direct Damage to your opponent's Life Points and 500 points of
// Direct Damage to your Life Points."
[CardId(346)]
public sealed class TremendousFire : SpellCard
{
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) =>
        [new SimultaneousDamage(ctx.Opponent, 1000, ctx.Owner, 500)];

    // Only when it does not lose the duel, unless it wins it.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.LifePoints[ctx.Owner] > 500 || ctx.Board.LifePoints[ctx.Opponent] <= 1000;
}
