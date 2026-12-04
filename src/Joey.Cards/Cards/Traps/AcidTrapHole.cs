namespace Joey.Cards;

// "Flip 1 face-down Defense Position monster face-up. If the monster's DEF is 2000 points or less, the monster is
// destroyed. If the DEF is more than 2000 points, return the monster to its face-down Defense Position."
// Native 0057AD50: any face-down Defense Position monster, either side; 005868A0 compares DEF <= 2000.
// The FLIP effect is not activated. The DEF read is the one of the monster while face-down (its printed DEF).
[CardId(684)]
public sealed class AcidTrapHole : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.Monsters.Any(Candidate);

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any(Candidate);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseMonster(Candidate,
            monster => monster.Side == ctx.Opponent ? (monster.Defense <= 2000 ? 10000 : 0) + monster.Attack : -10000).OnActivation();
        yield return pick;
        if (pick.Chosen is not { } target) yield break;
        yield return ctx.RevealFaceUp(target);
        yield return target.Defense <= 2000 ? ctx.Destroy(target) : ctx.TurnFaceDown(target);
    }

    private static bool Candidate(FieldMonster monster) => monster.FaceDown && monster.InDefensePosition;
}
