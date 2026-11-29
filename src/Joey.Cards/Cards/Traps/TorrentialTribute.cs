namespace Joey.Cards;

// "When a monster is summoned, destroy all monsters on the field."
// Either player's Normal or Flip Summon, as in the earlier sandbox (P038);
// a response to a Special Summon is left out until it is compared natively.
[CardId(1425)]
public sealed class TorrentialTribute : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterSummoned, SpecialSummon: false, Monster: not null };

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        foreach (var monster in ctx.Board.Monsters)
            yield return ctx.Destroy(monster);
    }
}
