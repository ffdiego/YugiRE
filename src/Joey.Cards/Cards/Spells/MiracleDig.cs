namespace Joey.Cards;

// "If there are 5 or more of your monsters that have been removed from play in the current Duel, return 3 of them
// to the Graveyard."
// Banished monsters stay in the removed-from-play pile for the whole duel, so the pile is the count. The owner
// picks the 3; the CPU returns the strongest.
[CardId(1549)]
public sealed class MiracleDig : SpellCard
{
    private static bool Eligible(CardInfo card) => card.IsMonster;

    public override bool CanActivate(EffectContext ctx) => ctx.Board.BanishedOf(ctx.Owner).Count(Eligible) >= 5;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseFromBanishedOf(ctx.Owner, Eligible, min: 3, max: 3, card => card.Attack).OnActivation();
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.ReturnBanishedToGraveyard(card);
    }
}
