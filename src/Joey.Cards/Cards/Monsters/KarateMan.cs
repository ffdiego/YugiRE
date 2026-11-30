namespace Joey.Cards;

// "Once per turn, the original ATK of this card can be doubled. When this effect is applied,
// the card is immediately destroyed at the end of the turn."
[CardId(1112)]
public sealed class KarateMan : EffectMonster
{
    public override bool OncePerTurn => true;

    public override bool CanActivate(EffectContext ctx) => ctx.SelfOnField is not null;

    // The CPU doubles when the boost wins a battle against the opponent's strongest face-up monster.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.SelfOnField is { InDefensePosition: false } self &&
        ctx.Board.MonstersOf(ctx.Opponent).Where(monster => !monster.FaceDown && !monster.InDefensePosition)
            .Select(monster => monster.Attack).DefaultIfEmpty(0).Max() is var best &&
        self.Attack <= best && self.Attack + self.Card.Attack > best;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.SelfOnField is not { } self) yield break;
        yield return ctx.ChangeStats(self, self.Card.Attack);
        yield return ctx.DestroyAtEndOfTurn(self);
    }
}
