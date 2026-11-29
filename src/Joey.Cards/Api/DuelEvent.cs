namespace Joey.Cards;

/// <summary>
/// Events after which the original offers "activate a Quick-play Spell or Trap?".
/// Mirrors native dialog messages 0xA9-0xCB (see
/// docs/research/native-activation-prompt-events-2026-11-28.md). Only the kinds
/// the engine raises so far are listed; add others when a card needs them.
/// </summary>
public enum DuelEventKind
{
    /// <summary>A player's Life Points were reduced (0xB9 battle / 0xBD effect).</summary>
    DamageTaken,

    /// <summary>A monster on the field was sent to its owner's Graveyard (0xCB).</summary>
    MonsterSentToGraveyard,
}

/// <summary>An event as card code sees it. <see cref="Side"/> is the player it happened to
/// (for a monster, its owner); <see cref="Card"/> is the card involved, if any.</summary>
public sealed record DuelEventView(DuelEventKind Kind, int Side, int Amount, bool ByBattle, CardInfo? Card = null);
