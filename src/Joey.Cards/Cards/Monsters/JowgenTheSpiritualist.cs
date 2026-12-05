namespace Joey.Cards;

// "Discard 1 card at random from your hand to destroy all Special Summoned monsters on the field. Neither
// player can Special Summon monsters while this card is face-up on the field."
// Native (RE/docs/evidence/c03-jowgen.txt): availability 00582ED0 needs a card in the owner's hand and no face-up
// Banisher of the Light (the discard must reach the Graveyard); preparation 0057DE10 discards 1 random card
// (005BCE50) as the cost; primary 00590410 destroys every monster whose Special Summoned flag is set, both sides at
// once. No once-per-turn limit. The lock is 00570AF0 (face-up 0x5E6 refuses every Special Summon).
[CardId(1510)]
public sealed class JowgenTheSpiritualist : EffectMonster
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.CannotSpecialSummon)];

    private static IEnumerable<FieldMonster> Targets(EffectContext ctx) =>
        ctx.Board.Monsters.Where(monster => monster.SpecialSummoned);

    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfOnField is not null && ctx.Board.HandCounts[ctx.Owner] > 0 && !ctx.Board.GraveyardBanishes;

    // The CPU pays the discard when it destroys more of the opponent's monsters than of its own.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        Targets(ctx).Count(monster => monster.Side == ctx.Opponent) > Targets(ctx).Count(monster => monster.Side == ctx.Owner);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.DiscardRandomFromHand(ctx.Owner, 1).OnActivation();
        foreach (var monster in Targets(ctx).ToList()) yield return ctx.Destroy(monster);
    }
}
