namespace Joey.Cards;

// "FLIP: After this card is flipped, offer it as a Tribute during your Standby Phase to destroy all monsters on
// your side of the field and inflict Direct Damage equal to half of the total ATK of the destroyed cards (excluding
// this monster) to your opponent's Life Points."
// Native 005870C0 with availability 0057FFD0 and preparation 0057CC80: offered in its controller's Standby Phase
// while it is face-up and can be Tributed (0056A140); the preparation Tributes it as the cost, then the current ATK of
// every remaining own monster (face-down ones too, 0056F690) is added up, all of them are destroyed together
// (00576940) and the opponent takes half (005784E0). The FLIP itself only shows the card (record 0x94).
[CardId(731)]
public sealed class JigenBakudan : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx) => [];

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfOnField is not { WasFlipped: true } self || !ctx.CanTribute)
            yield break;
        int expected = ctx.Board.MonstersOf(ctx.Owner).Where(monster => monster.Slot != self.Slot).Sum(monster => monster.Attack) / 2;
        // The CPU detonates for a lethal blow or when it sacrifices at most one other monster for 500 or more.
        var use = ctx.Confirm() with
        {
            CpuAccepts = expected >= ctx.Board.LifePoints[ctx.Opponent] ||
                expected >= 500 && ctx.Board.MonstersOf(ctx.Owner).Count() <= 2,
        };
        yield return use;
        if (!use.Accepted) yield break;
        yield return ctx.Tribute(self);
        var own = ctx.Board.MonstersOf(ctx.Owner).Where(monster => monster.Slot != self.Slot).ToList();
        int total = own.Sum(monster => monster.Attack);
        foreach (var monster in own) yield return ctx.Destroy(monster);
        if (total / 2 > 0) yield return ctx.Damage(ctx.Opponent, total / 2);
    }
}
