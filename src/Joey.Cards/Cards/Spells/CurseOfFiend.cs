namespace Joey.Cards;

// "Changes the battle positions of all Attack Position monsters on the field to Defense Position and vice-versa.
// These positions cannot be changed during the turn this card is activated except by the effect of a Spell, Trap or
// Effect Monster Card."
// Native 00589860 (availability 00581370: a Main Phase and a monster on the field): the activating player's monsters
// first, then the opponent's, zone 0 to 4; each changes position (00575210) and is locked for the turn (flag 0x11).
// A face-down Defense Position monster becomes face-up Attack Position and its FLIP effect is activated.
[CardId(1064)]
public sealed class CurseOfFiend : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.Monsters.Count > 0;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        foreach (int side in new[] { ctx.Owner, ctx.Opponent })
            foreach (var monster in ctx.Board.MonstersOf(side).OrderBy(monster => monster.Slot))
                yield return monster.FaceDown
                    ? new FlipFaceUpAttack(monster, ActivateFlip: true) { LocksForTurn = true }
                    : new ChangePosition(monster) { LocksForTurn = true };
    }
}
