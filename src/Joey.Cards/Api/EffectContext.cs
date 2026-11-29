namespace Joey.Cards;

/// <summary>What a card effect knows when it triggers, plus helpers that build steps.</summary>
public sealed record EffectContext(CardInfo Self, int Owner, CardZone From, bool DestroyedByBattle)
{
    public BoardView Board { get; init; } = BoardView.Empty;

    public int Opponent => 1 - Owner;

    public EffectStep SearchDeckToHand(Func<CardInfo, bool> filter) => new SearchDeckToHand(filter);
    public EffectStep Draw(int side, int count = 1) => new Draw(side, count);
    public EffectStep GainLifePoints(int side, int amount) => new GainLifePoints(side, amount);
    public EffectStep SkipNextDrawPhase(int side) => new SkipNextDrawPhase(side);
    public EffectStep ChangePosition(FieldMonster monster) => new ChangePosition(monster);
    public EffectStep ChangeStats(FieldMonster monster, int attack, int defense = 0, bool untilEndOfTurn = true) =>
        new ChangeStats(monster, attack, defense, untilEndOfTurn);
}
