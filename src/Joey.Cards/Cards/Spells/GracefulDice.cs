namespace Joey.Cards;

// "Roll 1 six-sided die. The result is multiplied by 100 points and added to the ATK and DEF of all
// monsters you control until the end of your turn. Monsters summoned after this card's activation
// are excluded."
// Observed in Joey: the die rolls and lands with the card still on the field; it goes to the
// Graveyard afterwards (as every resolved link does).
[CardId(1203)]
public sealed class GracefulDice : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => Targets(ctx).Any();

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var targets = Targets(ctx).ToArray(); // the monsters there on activation
        var die = ctx.RollDie();
        yield return die;
        int bonus = 100 * die.Face;
        foreach (var monster in targets) yield return ctx.ChangeStats(monster, bonus, bonus);
    }

    private static IEnumerable<FieldMonster> Targets(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Owner).Where(monster => !monster.FaceDown);
}
