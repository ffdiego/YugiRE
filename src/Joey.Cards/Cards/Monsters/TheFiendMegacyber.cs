namespace Joey.Cards;

// "If your opponent has 2 or more monsters than you have on the field, you can summon this card without offering any Tributes."
// The original logs this summon as a special summon (E6 carta,0,5 + 070 + 092, no CE: jam/relinquished replays); here it is a
// Normal Summon without Tributes, as the text reads.
[CardId(1350)]
public sealed class TheFiendMegacyber : EffectMonster
{
    public override bool SummonsWithoutTribute(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Count() - ctx.Board.MonstersOf(ctx.Owner).Count() >= 2;
}
