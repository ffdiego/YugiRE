namespace Joey.Cards;

// "FLIP: Increase the ATK/DEF of this card by 500 points. Any monster that destroys this
// card must decrease its ATK and DEF by 500 points."
[CardId(1254)]
public sealed class SlateWarrior : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        if (ctx.SelfOnField is { } self) yield return ctx.ChangeStats(self, 500, 500, untilEndOfTurn: false);
    }

    public override (int Attack, int Defense) StatChangeForDestroyer => (-500, -500);
}
