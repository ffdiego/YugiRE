namespace Joey.Cards;

/// <summary>What a card effect knows when it triggers, plus helpers that build steps.</summary>
public sealed record EffectContext(CardInfo Self, int Owner, CardZone From, bool DestroyedByBattle)
{
    public BoardView Board { get; init; } = BoardView.Empty;

    public int Opponent => 1 - Owner;

    public EffectStep SearchDeckToHand(Func<CardInfo, bool> filter) => new SearchDeckToHand(filter);
    public EffectStep RecruitFromDeck(Func<CardInfo, bool> filter) => new RecruitFromDeck(filter);
    public EffectStep Draw(int side, int count = 1) => new Draw(side, count);
    public EffectStep GainLifePoints(int side, int amount) => new GainLifePoints(side, amount);
    public EffectStep Damage(int side, int amount) => new Damage(side, amount);
    public EffectStep Destroy(FieldMonster monster) => new Destroy(monster);
    public EffectStep FlipFaceUpAttack(FieldMonster monster) => new FlipFaceUpAttack(monster);
    public EffectStep RevealFaceUp(FieldMonster monster) => new RevealFaceUp(monster);
    public EffectStep DestroyInHandAndDeck(int side, Func<CardInfo, bool> filter) => new DestroyInHandAndDeck(side, filter);

    /// <summary>Let this card's owner pick cards from their own Graveyard.</summary>
    public ChooseFromZone ChooseFromGraveyard(Func<CardInfo, bool> filter, int min, int max, Func<CardInfo, int> cpuPrefers) =>
        new(Owner, Owner, CardZone.Graveyard, filter, min, max, cpuPrefers);

    public EffectStep AddToHand(ZoneCard card) => new AddToHand(card);
    public EffectStep Banish(ZoneCard card) => new Banish(card);

    /// <summary>Let this card's owner pick a monster; <paramref name="cpuPrefers"/> ranks options for the CPU.</summary>
    public ChooseMonster ChooseMonster(Func<FieldMonster, bool> filter, Func<FieldMonster, int> cpuPrefers) =>
        new(Owner, filter, cpuPrefers);

    /// <summary>Copies of this card in the owner's Graveyard other than this one (it is paid before its steps).</summary>
    public int AdditionalCopiesInGraveyard() =>
        Math.Max(0, Board.GraveyardOf(Owner).Count(card => card.Id == Self.Id) - 1);
    public EffectStep SkipNextDrawPhase(int side) => new SkipNextDrawPhase(side);
    public EffectStep ChangePosition(FieldMonster monster) => new ChangePosition(monster);
    public EffectStep ChangeStats(FieldMonster monster, int attack, int defense = 0, bool untilEndOfTurn = true) =>
        new ChangeStats(monster, attack, defense, untilEndOfTurn);
}
