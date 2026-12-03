namespace Joey.Cards;

// "Cancel the effect of a Spell Card that designates 1 monster. After this card is attacked, its battle position changes."
// Perdi-por-cartas 181-192: attacked while Set, it survives, then 072 and a position change (07F); the next attack on it
// (record 195) is calculated against the Attack Position (3500 - 100 = 3400 damage).
// Limitation: the Spell-cancelling part is not modeled.
[CardId(1201)]
public sealed class BigShieldGardna : EffectMonster
{
    public override IEnumerable<EffectStep> OnAttacked(EffectContext ctx) =>
        ctx.SelfOnField is { } self ? [ctx.ChangePosition(self)] : [];
}
