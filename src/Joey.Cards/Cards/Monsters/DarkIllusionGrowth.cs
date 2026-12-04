namespace Joey.Cards;

// "FLIP: Increases the ATK and DEF of all Zombie-Type monsters by 200 points. As long as this card remains face-up
// on the field, the ATK and DEF of Zombie-Type monsters continues to increase by 200 points during each of your
// Standby Phases. This effect continues until your 4th turn after the card is activated."
// Native 00584040 (each of its owner's Standby Phases while face-up) shows the effect and raises every face-up
// Zombie. Here the growth is a counter on this card: 1 when the FLIP resolves, +1 at each of its owner's next four
// Standby Phases; every face-up Zombie gets 200 per counter while this card stays face-up. The cap of four
// Standby Phases is read from the text.
[CardId(82)]
public sealed class CastleOfDarkIllusions : FlipMonster
{
    private const int Zombie = 2, MaxCounters = 5;

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        if (ctx.SelfOnField is { Counters: 0 } self) yield return ctx.AddCounter(self);
    }

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer == ctx.Owner && ctx.SelfOnField is { FaceDown: false, Counters: > 0 and < MaxCounters } self)
            yield return ctx.AddCounter(self);
    }

    public override (int Attack, int Defense) StatBonus(int owner, IReadOnlyList<StatTarget> monsters, StatTarget monster,
        StatTarget? self) =>
        self is { Counters: > 0 } castle && !monster.FaceDown && monster.Card.MonsterType == Zombie
            ? (200 * castle.Counters, 200 * castle.Counters) : default;
}

// "If "Castle of Dark Illusions" is face-up on the field, increase the ATK and DEF of this card by 100 points. As
// long as this "Castle of Dark Illusions" remains face-up on the field, the ATK and DEF of this card continues to
// increase by 100 points during each of your Standby Phases. This effect continues until your 4th turn after the
// card is activated." No native callback is catalogued. Its own counters (+1 at each of its owner's Standby Phases
// with a face-up Castle, up to four) add 100 each on top of the first 100, only while a Castle is face-up.
[CardId(98)]
public sealed class PumpkingTheKingOfGhosts : EffectMonster
{
    private const ushort Castle = 82;
    private const int MaxCounters = 4;

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer == ctx.Owner && CastleFaceUp(ctx.Board.Monsters.Select(m => (m.Card.Id, m.FaceDown))) &&
            ctx.SelfOnField is { FaceDown: false, Counters: < MaxCounters } self)
            yield return ctx.AddCounter(self);
    }

    public override (int Attack, int Defense) StatBonus(int owner, IReadOnlyList<StatTarget> monsters, StatTarget monster,
        StatTarget? self) =>
        self is { } me && monster.Side == me.Side && monster.Slot == me.Slot &&
        CastleFaceUp(monsters.Select(m => (m.Card.Id, m.FaceDown)))
            ? (100 * (1 + me.Counters), 100 * (1 + me.Counters)) : default;

    private static bool CastleFaceUp(IEnumerable<(ushort Id, bool FaceDown)> monsters) =>
        monsters.Any(m => m.Id == Castle && !m.FaceDown);
}
