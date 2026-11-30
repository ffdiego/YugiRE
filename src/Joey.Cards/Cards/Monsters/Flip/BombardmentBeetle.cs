namespace Joey.Cards;

// "FLIP: Flip 1 face-down Defense Position Monster Card on your opponent's side of the field face-up.
// If the flipped card is an Effect Monster Card, immediately destroy it without activating its effect.
// If the card is not an Effect Monster Card, return it to its original position."
// Native primary 0058F830: turn the target face-up (00575160 arg 1, no FLIP effect), show it
// (00578430, opcode 0x75) and wait 0xF updates (opcode 0xF1); then 00567990 decides: an Effect
// Monster is destroyed (00577880), any other is turned face-down again (00575160 arg 0).
[CardId(1337)]
public sealed class BombardmentBeetle : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent && monster.FaceDown && monster.InDefensePosition,
            monster => monster.Card.IsEffectMonster ? 1 : 0);
        yield return pick;
        if (pick.Chosen is not { } target) yield break;
        yield return ctx.RevealFaceUp(target);
        var revealed = target with { FaceDown = false };
        yield return ctx.ShowMonster(revealed);
        yield return target.Card.IsEffectMonster ? ctx.Destroy(revealed) : ctx.TurnFaceDown(revealed);
    }

    public override bool CpuWantsToFlip(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any(monster => monster.FaceDown && monster.InDefensePosition);
}
