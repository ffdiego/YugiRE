namespace Joey.Cards;

// "FLIP: Offer 1 monster on your side of the field as a Tribute (excluding this monster). Special Summon 1 Fusion
// Monster Card from your Fusion Deck. The Fusion Monster is destroyed at the end of the turn this card is activated."
// Without another monster to offer, or without a Fusion Monster, the effect does nothing. The Tribute is chosen
// when the FLIP is declared; the CPU offers its weakest monster and summons the strongest Fusion Monster.
[CardId(1512)]
public sealed class SummonerOfIllusions : FlipMonster
{
    private static bool Summonable(CardInfo card) => card.IsMonster && card.Kind == MonsterKind.Fusion;

    public override bool CpuWantsToFlip(EffectContext ctx) => Offerable(ctx).Any() && ctx.Board.FusionDeckOf(ctx.Owner).Any(Summonable);

    private static IEnumerable<FieldMonster> Offerable(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Owner).Where(monster => monster.Slot != ctx.SelfOnField?.Slot);

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        if (!Offerable(ctx).Any() || !ctx.Board.FusionDeckOf(ctx.Owner).Any(Summonable)) yield break;
        var offer = ctx.ChooseMonster(monster => monster.Side == ctx.Owner && monster.Slot != ctx.SelfOnField?.Slot,
            monster => -monster.Attack) with { Prompt = TributePrompt.Text };
        offer = offer.OnActivation();
        yield return offer;
        if (offer.Chosen is not { } tribute) yield break;
        yield return ctx.Tribute(tribute);
        var pick = ctx.ChooseFromFusionDeck(Summonable, min: 1, max: 1, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen)
        {
            var summon = ctx.SpecialSummon(card) as SpecialSummon;
            yield return summon!;
            if (summon!.Summoned is { } monster) yield return ctx.DestroyAtEndOfTurn(monster);
        }
    }
}
