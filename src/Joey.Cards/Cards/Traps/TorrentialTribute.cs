namespace Joey.Cards;

// "When a monster is summoned, destroy all monsters on the field."
// Either player's Normal, Flip or Special Summon: the jam replay (record 582) has it answer Monster Reborn.
[CardId(1425)]
public sealed class TorrentialTribute : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterSummoned, Monster: not null };

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        foreach (var monster in ctx.Board.Monsters)
            yield return ctx.Destroy(monster);
    }
}
