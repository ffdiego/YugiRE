namespace Joey.Cards;

// "Select 1 monster from either your Graveyard or your opponent's Graveyard. Special Summon the
// selected monster to your side of the field. You can select Attack or Defense position."
// Availability 00580710 (a free zone, Special Summons allowed, a candidate: 00599E30). The target
// preparation 00593530 picks from one list, the own Graveyard first and then the opponent's (00599E30
// case 0x3F0, each entry checked by 00568BD0); the primary 005886C0 summons it to the activating
// player's field through 005ADB10 (position window 0xF7). The monster keeps its owner: when it leaves
// the field it goes to its owner's Graveyard, hand or Deck.
[CardId(1008)]
public sealed class MonsterReborn : SpellCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.CanSpecialSummon && ctx.FreeMonsterZones > 0 && Candidates(ctx).Any();

    // The CPU brings back something worth having on the field.
    public override bool CpuWantsToActivate(EffectContext ctx) => Candidates(ctx).Any(card => card.Attack >= 1000);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseFromBothGraveyards(Revivable, min: 1, max: 1, card => card.Attack).OnActivation();
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.SpecialSummonAskingPosition(card, toSide: ctx.Owner);
    }

    private static IEnumerable<CardInfo> Candidates(EffectContext ctx) =>
        ctx.Board.GraveyardOf(ctx.Owner).Concat(ctx.Board.GraveyardOf(ctx.Opponent)).Where(Revivable);

    private static bool Revivable(CardInfo card) => card.IsMonster && card.CanBeSpecialSummoned;
}
