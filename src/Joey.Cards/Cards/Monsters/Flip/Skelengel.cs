namespace Joey.Cards;

// "FLIP: You can draw 1 card from your deck."
[CardId(539)]
public sealed class Skelengel : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        if (ctx.Board.DeckCount(ctx.Owner) == 0) yield break;
        var ask = ctx.Confirm();
        yield return ask;
        if (ask.Accepted) yield return ctx.Draw(ctx.Owner, 1);
    }
}
