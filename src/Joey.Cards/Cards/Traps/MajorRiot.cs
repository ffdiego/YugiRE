namespace Joey.Cards;

// "You can activate this card when 1 or more of your monsters are returned from the field to your hand. Return all
// Monster Cards on the field to your respective hands. Both you and your opponent can then Special Summon from your
// hand the same number of Monster Cards on the field in face-down Defense Position."
// Native availability 00581790 (shared with Gust/Driving Snow): a monster left the activator's monster zones for the
// hand (event 0x1C, destination 0xB, dlg 0xC7) by an effect the opponent controls. Primary 0058BB10: counts each
// owner's non-token monsters on the field (state 0x80), returns them all (0x7F), then, for the activator first and
// then the opponent, Special Summons from the hand one monster at a time in face-down Defense Position (005ADA20),
// min(count, eligible hand monsters, free zones) times; eligible = Level 4 or lower that may be Special Summoned
// (004026C0 < 5, 00567A00), and none while that side's Special Summons are locked (00570B40).
[CardId(1149)]
public sealed class MajorRiot : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterReturnedToHand, FieldSide: int field } && field == ctx.Owner &&
        e.EffectOfSide == ctx.Opponent;

    // Choice, not native: the CPU riots when the opponent has at least as many monsters on the field.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Count() >= ctx.Board.MonstersOf(ctx.Owner).Count();

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        var monsters = ctx.Board.Monsters.ToList();
        var returned = new int[2];
        foreach (var monster in monsters)
            if (!monster.IsToken && monster.Card.Kind != MonsterKind.Fusion) returned[monster.Owner]++;
        foreach (var monster in monsters) yield return ctx.ReturnToHand(monster);
        foreach (int side in new[] { ctx.Owner, ctx.Opponent })
        {
            if (ctx.Board.SummonsLocked[side]) continue;
            // Every monster has left; only blocked zones stay taken (a Dimensionhole-held monster, zones blocked by an effect).
            int freeZones = 5 - ctx.Board.BlockedMonsterZones.Count(zone => zone.Side == side);
            for (int i = 0; i < Math.Min(returned[side], freeZones); i++)
            {
                if (!ctx.Board.HandHas(side, Summonable)) break;
                var pick = ctx.ChooseFromHandOf(side, Summonable, min: 1, max: 1, card => card.Defense);
                yield return pick;
                if (pick.Chosen.Count == 0) break;
                yield return ctx.SpecialSummon(pick.Chosen[0], faceDownDefense: true);
            }
        }
    }

    private static bool Summonable(CardInfo card) => card.IsMonster && card.Level <= 4 && card.CanBeSpecialSummoned;
}
