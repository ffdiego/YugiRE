namespace Joey.Cards;

// Monsters Special Summoned from the hand by offering named monsters as Tributes. The summon uses the Tribute choice
// of a Normal Summon without using it (as Toons do), then the position window; both cards are in the native
// Special-Summon-only list (00567A00).

// "This card can only be Special Summoned by offering "Sanga of the Thunder", "Kazejin" and "Suijin" on your side
// of the field as a Tribute."
[CardId(373)]
public sealed class GateGuardian : MonsterCard
{
    public override IReadOnlyList<ushort> SpecialSummonTributes => [370, 371, 372];
}

// "This card can only be Special Summoned by offering "Alpha the Magnet Warrior", "Beta the Magnet Warrior", and
// "Gamma the Magnet Warrior" from your hand or the field as a Tribute. If "Alpha the Magnet Warrior", "Beta the
// Magnet Warrior", and "Gamma the Magnet Warrior" exist in the Graveyard, you can offer this card as a Tribute to
// Special Summon these 3 monsters." The second effect is native 005877E0 (availability 00580100): Special Summons
// allowed, three free Monster Zones, the three in the owner's Graveyard; each is summoned with the position window.
// Only field Tributes are offered for its own summon here (hand Tributes need a hand pick in the Tribute choice).
[CardId(845)]
public sealed class ValkyrionTheMagnaWarrior : EffectMonster
{
    private static readonly ushort[] Magnets = [737, 756, 800];

    public override IReadOnlyList<ushort> SpecialSummonTributes => Magnets;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfOnField is { FaceDown: false } && ctx.CanTribute && ctx.CanSpecialSummon && ctx.FreeMonsterZones >= 3 &&
        Magnets.All(id => ctx.Board.GraveyardOf(ctx.Owner).Any(card => card.Id == id));

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.SelfOnField is not { } self) yield break;
        var grave = ctx.Board.GraveyardOf(ctx.Owner);
        // One of each in the native order (Alpha, Beta, Gamma); a Graveyard position moves down for every earlier
        // pick that left from below it.
        var picks = Magnets.Select(id => grave.Select((card, index) => (card, index)).First(entry => entry.card.Id == id)).ToList();
        yield return ctx.Tribute(self).OnActivation();
        for (int i = 0; i < picks.Count; i++)
        {
            int index = picks[i].index - picks.Take(i).Count(earlier => earlier.index < picks[i].index);
            yield return ctx.SpecialSummonAskingPosition(new ZoneCard(ctx.Owner, CardZone.Graveyard, index, picks[i].card));
        }
    }
}
