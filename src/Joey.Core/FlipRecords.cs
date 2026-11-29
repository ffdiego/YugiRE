namespace Joey.Core;

public sealed record DemoSelectedMonster(int Player, int Zone, Card Card);

    
/// <summary>
/// Audit of a Morphing Jar #2 sandbox effect: counts are per player's own Main Deck.
/// Excavate is not drawing, so deck exhaustion here does not automatically lose LP.
/// Extra Deck, tokens and control changes are not modeled.
/// </summary>
public sealed record DemoExcavationResult(
    int Player, int ReturnedToDeck, int Excavated, int MonstersFound,
    int SpecialSummoned, int SentToGraveyard, bool DeckExhausted);
