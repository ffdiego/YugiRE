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

// "When this card is sent directly from your hand to the Graveyard by your opponent's card effect, ..."
// The shared native callback 00584E60 (Minar: 1000 damage) and 005859C0 (Electric Snake: draw 2). A discard is a
// card sent from the hand; other hand-to-Graveyard moves (Chain Destruction) are not counted yet.
public abstract class DiscardedByOpponentTrigger : EffectMonster
{
    public override IEnumerable<EffectStep> OnArrivedInGraveyard(EffectContext ctx) =>
        ctx.Arrival is { Discarded: true, ByHandLimit: false } arrival && arrival.EffectOfSide == ctx.Opponent
            ? Effect(ctx) : [];

    protected abstract IEnumerable<EffectStep> Effect(EffectContext ctx);
}

// "... inflict 1000 points of Direct Damage to your opponent's Life Points."
[CardId(533)]
public sealed class Minar : DiscardedByOpponentTrigger
{
    protected override IEnumerable<EffectStep> Effect(EffectContext ctx) => [ctx.Damage(ctx.Opponent, 1000)];
}

// "... you can draw 2 cards from your Deck." The native callback draws without asking.
[CardId(462)]
public sealed class ElectricSnake : DiscardedByOpponentTrigger
{
    protected override IEnumerable<EffectStep> Effect(EffectContext ctx) => [ctx.Draw(ctx.Owner, 2)];
}

// "When this card is face-up on the field and control shifts to your opponent, ..." The trigger is its owner losing
// it face-up to the other player. No native callback is catalogued for these two. "Only once as long as this card
// remains face-up" is approximated: control coming back to the owner and going again triggers again.
public abstract class ControlShiftTrigger : EffectMonster
{
    public override IEnumerable<EffectStep> OnControlChanged(EffectContext ctx, DuelEventView e) =>
        e is { Monster.FaceDown: false, CardOwner: int owner } && e.FieldSide == owner && ctx.Owner != owner
            ? Effect(ctx, owner) : [];

    protected abstract IEnumerable<EffectStep> Effect(EffectContext ctx, int owner);
}

// "... inflict 2000 points of Direct Damage to your opponent's Life Points. This effect can only be used once ..."
[CardId(483)]
public sealed class Ameba : ControlShiftTrigger
{
    protected override IEnumerable<EffectStep> Effect(EffectContext ctx, int owner) => [ctx.Damage(1 - owner, 2000)];
}

// "... you gain 3000 Life Points. This effect can only be used once ..."
[CardId(546)]
public sealed class Griggle : ControlShiftTrigger
{
    protected override IEnumerable<EffectStep> Effect(EffectContext ctx, int owner) => [ctx.GainLifePoints(owner, 3000)];
}

// "When this card is sent directly from your Deck to the Graveyard by an opponent's card effect, combine your Graveyard
// cards with your own Deck, shuffle them and form a new Deck."
// Native primary 00584440 (RE/docs/evidence/c-batch-1211b.txt): state 0x7F issues command 0xD6 (the Graveyard into the
// Deck), state 0x7E command 0x60 (shuffle).
[CardId(198)]
public sealed class PenguinKnight : EffectMonster
{
    public override IEnumerable<EffectStep> OnArrivedInGraveyard(EffectContext ctx)
    {
        if (ctx.Arrival is not { FromDeck: true } arrival || arrival.EffectOfSide != ctx.Opponent) yield break;
        yield return ctx.ReturnGraveyardToDeck(ctx.Owner);
        yield return ctx.ShuffleDeck(ctx.Owner);
    }
}
