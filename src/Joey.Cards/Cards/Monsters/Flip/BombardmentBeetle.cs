namespace Joey.Cards;

// "FLIP: Flip 1 face-down Defense Position Monster Card on your opponent's side of the field face-up.
// If the flipped card is an Effect Monster Card, immediately destroy it without activating its effect.
// If the card is not an Effect Monster Card, return it to its original position."
// An Effect Monster is turned face-up (no FLIP effect) and destroyed. Any other monster stays
// face-down: the brief look at it is not shown.
[CardId(1337)]
public sealed class BombardmentBeetle : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent && monster.FaceDown && monster.InDefensePosition,
            monster => monster.Card.IsEffectMonster ? 1 : 0);
        yield return pick;
        if (pick.Chosen is not { Card.IsEffectMonster: true } effect) yield break;
        yield return ctx.RevealFaceUp(effect);
        yield return ctx.Destroy(effect with { FaceDown = false });
    }

    public override bool CpuWantsToFlip(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any(monster => monster.FaceDown && monster.InDefensePosition);
}
