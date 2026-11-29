namespace Joey.Cards;

// "If the ATK of a monster summoned by your opponent (excluding Special Summon) is 1000
// points or more, the monster is destroyed."
// Normal and Flip Summons; the ATK read is the monster's current ATK.
[CardId(1002)]
public sealed class TrapHole : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterSummoned, SpecialSummon: false, Monster.Attack: >= 1000 } &&
        e.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        yield return ctx.Destroy(e.Monster!);
    }
}
