namespace Joey.Cards;

// "FLIP: You can take 1 "Bubonic Vermin" card from your Deck and Special Summon it on the
// field in face-down Defense Position. The Deck is then shuffled."
[CardId(1307)]
public sealed class BubonicVermin : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        if (ctx.FreeMonsterZones == 0) yield break;
        var pick = ctx.ChooseFromDeck(card => card.Id == ctx.Self.Id, min: 0, max: 1, card => 1);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.SpecialSummon(card, faceDownDefense: true);
        if (pick.Chosen.Count > 0) yield return ctx.ShuffleDeck(ctx.Owner);
    }
}
