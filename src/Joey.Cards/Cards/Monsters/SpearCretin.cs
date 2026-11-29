namespace Joey.Cards;

// "FLIP: After this card is flipped, when it is sent to the Graveyard, both you and your
// opponent select 1 monster from your respective Graveyards and Special Summon it on the
// field in face-up Attack Position or face-down Defense Position."
[CardId(1116)]
public sealed class SpearCretin : EffectMonster
{
    public override IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx)
    {
        if (!ctx.WasFlipped) yield break;
        foreach (int side in new[] { ctx.Owner, ctx.Opponent })
        {
            if (ctx.FreeMonsterZonesOf(side) == 0) continue;
            var pick = ctx.ChooseFromGraveyardOf(side, card => card.CanBeSpecialSummoned, min: 1, max: 1,
                card => card.Attack) with { ExcludeSource = true, OffersFaceDownDefense = true };
            yield return pick;
            foreach (var card in pick.Chosen) yield return ctx.SpecialSummon(card, pick.FaceDownDefense);
        }
    }
}
