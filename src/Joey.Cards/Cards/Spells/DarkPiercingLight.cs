namespace Joey.Cards;

// "Flip all of your opponent's face-down Monster Cards on the field face-up. The effect of the monsters will
// activate at this time." As Swords of Revealing Light's reveal: face-up in place, FLIP effects activate.
[CardId(349)]
public sealed class DarkPiercingLight : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any(monster => monster.FaceDown);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        foreach (var monster in ctx.Board.MonstersOf(ctx.Opponent).Where(monster => monster.FaceDown))
            yield return new RevealFaceUp(monster, ActivateFlip: true);
    }
}
