namespace Joey.Cards;

// "Cancel the effect of a Spell Card that designates 1 monster. After this card is attacked, its battle position changes."
// Perdi-por-cartas 181-192: attacked while Set, it survives, then 072 and a position change (07F); the next attack on it
// (record 195) is calculated against the Attack Position (3500 - 100 = 3400 damage).
// Spell cancelling (native 00583510, called only by Tribute to the Doomed, Thousand Knives, Nobleman of Crossout and Soul
// Exchange at resolution): face-down and not negated, the Spell does nothing and the Gardna turns face-up in Defense.
[CardId(1201)]
public sealed class BigShieldGardna : EffectMonster
{
    public override bool CancelsDesignatingSpells => true;

    public override IEnumerable<EffectStep> OnAttacked(EffectContext ctx) =>
        ctx.SelfOnField is { } self ? [ctx.ChangePosition(self)] : [];
}
