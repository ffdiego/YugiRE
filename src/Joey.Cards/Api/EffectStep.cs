namespace Joey.Cards;

/// <summary>
/// One action a card asks the duel to perform. Card code never changes the
/// duel directly: the engine runs each step as queued commands, in order.
/// </summary>
public abstract record EffectStep;

/// <summary>The owner moves one matching card from their Deck to their hand, then shuffles.</summary>
public sealed record SearchDeckToHand(Func<CardInfo, bool> Filter) : EffectStep;

/// <summary>A player draws cards, one command per card.</summary>
public sealed record Draw(int Side, int Count) : EffectStep;

/// <summary>A player gains Life Points.</summary>
public sealed record GainLifePoints(int Side, int Amount) : EffectStep;

/// <summary>A player takes direct damage.</summary>
public sealed record Damage(int Side, int Amount) : EffectStep;

/// <summary>A player skips the Draw Phase of their next turn.</summary>
public sealed record SkipNextDrawPhase(int Side) : EffectStep;

/// <summary>Change a monster's ATK/DEF, until the end of the turn or while it stays on the field.</summary>
public sealed record ChangeStats(FieldMonster Monster, int Attack, int Defense, bool UntilEndOfTurn) : EffectStep;

/// <summary>Switch a face-up monster between Attack and Defense Position.</summary>
public sealed record ChangePosition(FieldMonster Monster) : EffectStep;
