namespace Joey.Cards;

// "When this card has been sent to the Graveyard, it is returned to the top of the Deck." From anywhere.
[CardId(478)]
public sealed class CockroachKnight : EffectMonster
{
    public override IEnumerable<EffectStep> OnArrivedInGraveyard(EffectContext ctx)
    {
        if (ctx.SelfInOwnGraveyard() is { } self) yield return ctx.PutInDeck(self, onTop: true);
    }
}

// "When this card is Summoned (excluding Special Summon), destroy 1 face-up Dragon-Type monster on the field."
// Mandatory; nothing happens without a face-up Dragon. The CPU picks the opponent's strongest.
[CardId(499)]
public sealed class DragonSeeker : EffectMonster
{
    private const int Dragon = 1;

    public override IEnumerable<EffectStep> OnSummoned(EffectContext ctx, DuelEventView e)
    {
        if (e.SpecialSummon || !ctx.Board.Monsters.Any(IsFaceUpDragon)) yield break;
        var pick = ctx.ChooseMonster(IsFaceUpDragon,
            monster => (monster.Side == ctx.Opponent ? 10000 : 0) + monster.Attack);
        yield return pick;
        if (pick.Chosen is { } dragon) yield return ctx.Destroy(dragon);
    }

    private static bool IsFaceUpDragon(FieldMonster monster) => !monster.FaceDown && monster.Card.MonsterType == Dragon;
}

// "When this card is changed from Attack Position to Defense Position, shuffle your own Deck."
[CardId(161)]
public sealed class TaintedWisdom : EffectMonster
{
    public override IEnumerable<EffectStep> OnChangedToDefense(EffectContext ctx)
    {
        yield return ctx.ShuffleDeck(ctx.Owner);
    }
}
