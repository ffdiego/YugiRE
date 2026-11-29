namespace Joey.Cards;

/// <summary>
/// One action a card asks the duel to perform. Card code never changes the
/// duel directly: the engine runs each step as queued commands, in order.
/// </summary>
public abstract record EffectStep;

/// <summary>The owner moves one matching card from their Deck to their hand, then shuffles.</summary>
public sealed record SearchDeckToHand(Func<CardInfo, bool> Filter) : EffectStep;

/// <summary>The owner may Special Summon one matching monster from their Deck in face-up Attack Position.</summary>
public sealed record RecruitFromDeck(Func<CardInfo, bool> Filter) : EffectStep;

/// <summary>A player draws cards, one command per card.</summary>
public sealed record Draw(int Side, int Count) : EffectStep;

/// <summary>A player gains Life Points.</summary>
public sealed record GainLifePoints(int Side, int Amount) : EffectStep;

/// <summary>A player takes direct damage.</summary>
public sealed record Damage(int Side, int Amount) : EffectStep;

/// <summary>
/// The chooser picks one monster on the field matching <see cref="Filter"/>. The
/// duel pauses until the player (or CPU, by <see cref="CpuPreference"/>, highest
/// first) answers; then <see cref="Chosen"/> holds the pick. Null when nothing matched.
/// </summary>
public sealed record ChooseMonster(int Chooser, Func<FieldMonster, bool> Filter, Func<FieldMonster, int> CpuPreference)
    : EffectStep
{
    public FieldMonster? Chosen { get; internal set; }
}

/// <summary>Destroy a monster on the field (it goes to its owner's Graveyard).</summary>
public sealed record Destroy(FieldMonster Monster) : EffectStep;

/// <summary>Turn a face-down monster face-up in Attack Position; its FLIP effect is not activated.</summary>
public sealed record FlipFaceUpAttack(FieldMonster Monster) : EffectStep;

/// <summary>Turn a face-down monster face-up in its current position; its FLIP effect is not activated.</summary>
public sealed record RevealFaceUp(FieldMonster Monster) : EffectStep;

/// <summary>Send every matching card in a player's hand and Deck to the Graveyard, then shuffle that Deck.</summary>
public sealed record DestroyInHandAndDeck(int Side, Func<CardInfo, bool> Filter) : EffectStep;

/// <summary>A player skips the Draw Phase of their next turn.</summary>
public sealed record SkipNextDrawPhase(int Side) : EffectStep;

/// <summary>Change a monster's ATK/DEF, until the end of the turn or while it stays on the field.</summary>
public sealed record ChangeStats(FieldMonster Monster, int Attack, int Defense, bool UntilEndOfTurn) : EffectStep;

/// <summary>Switch a face-up monster between Attack and Defense Position.</summary>
public sealed record ChangePosition(FieldMonster Monster) : EffectStep;
