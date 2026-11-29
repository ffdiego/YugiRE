namespace Joey.Cards;

// "Your opponent skips the Draw Phase of his/her next turn."
[CardId(1090)]
public sealed class TimeSeal : TrapCard
{
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.SkipNextDrawPhase(ctx.Opponent);
    }
}
