namespace Joey.Cards;

/// <summary>
/// One action a card asks the duel to perform. Card code never changes the
/// duel directly: the engine runs each step as queued commands, in order.
/// </summary>
public abstract record EffectStep;

/// <summary>The owner moves one matching card from their Deck to their hand, then shuffles.</summary>
public sealed record SearchDeckToHand(Func<CardInfo, bool> Filter) : EffectStep;
