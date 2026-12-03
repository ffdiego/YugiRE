namespace Joey.Cards;

// "At the cost of 5000 of your own Life Points, you can Special Summon 1 Fusion Monster from your Fusion Deck in
// face-up Attack Position."
// Ignition effect. The Fusion Monster comes without materials and the cost is paid on activation; paying needs
// more than 5000 Life Points. The CPU summons its strongest Fusion Monster.
[CardId(419)]
public sealed class CyberStein : EffectMonster
{
    private static bool Summonable(CardInfo card) => card.IsMonster && card.Kind == MonsterKind.Fusion;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfOnField is not null && ctx.CanSpecialSummon && ctx.FreeMonsterZones > 0 &&
        ctx.Board.LifePoints[ctx.Owner] > 5000 && ctx.Board.FusionDeckOf(ctx.Owner).Any(Summonable);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.LoseLifePoints(5000).OnActivation();
        var pick = ctx.ChooseFromFusionDeck(Summonable, min: 1, max: 1, card => card.Attack).OnActivation();
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.SpecialSummon(card);
    }
}
