namespace Joey.Cards;

// "Increase your Life Points by 300 points for each monster on the field, regardless of position."
[CardId(1092)]
public sealed class GiftOfTheMysticalElf : TrapCard
{
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        int monsters = ctx.Board.Monsters.Count;
        if (monsters > 0) yield return ctx.GainLifePoints(ctx.Owner, 300 * monsters);
    }
}
