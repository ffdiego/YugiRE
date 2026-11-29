namespace Joey.Cards;

// "Flip all face-down Monster Cards on the field face-up (Flip Effects are not activated).
// Inflict 500 points of Direct Damage to your opponent's Life Points for each Effect
// Monster Card on the field."
[CardId(1150)]
public sealed class Ceasefire : TrapCard
{
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        foreach (var monster in ctx.Board.Monsters.Where(monster => monster.FaceDown))
            yield return ctx.RevealFaceUp(monster);
        int effectMonsters = ctx.Board.Monsters.Count(monster => monster.Card.IsEffectMonster);
        if (effectMonsters > 0) yield return ctx.Damage(ctx.Opponent, 500 * effectMonsters);
    }
}
