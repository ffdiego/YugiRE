namespace Joey.Cards;

/// <summary>
/// Events after which the original offers "activate a Quick-play Spell or Trap?".
/// Mirrors native dialog messages 0xA9-0xCB (see
/// RE/docs/research/native-activation-prompt-events-2026-11-28.md). Only the kinds
/// the engine raises so far are listed; add others when a card needs them.
/// </summary>
public enum DuelEventKind
{
    /// <summary>A player's Life Points were reduced by damage (0xB9 battle / 0xBD effect); Life Points paid as a cost are not damage.</summary>
    DamageTaken,

    /// <summary>A monster on the field was sent to its owner's Graveyard (0xCB).</summary>
    MonsterSentToGraveyard,

    /// <summary>A monster was Normal, Flip or Special Summoned (0xA9-0xAE).</summary>
    MonsterSummoned,

    /// <summary>A monster was Set face-down (0xAF/0xB0).</summary>
    MonsterSet,

    /// <summary>A face-up monster was changed from Attack to Defense Position (0xB2).</summary>
    MonsterChangedToDefense,

    /// <summary>A player's Life Points were increased (<see cref="DuelEventView.Amount"/>).</summary>
    LifePointsGained,

    /// <summary>A player drew <see cref="DuelEventView.Amount"/> card(s) in one draw (dlg 0xC5/0xC6).</summary>
    CardsDrawn,

    /// <summary>An Equip Card was attached to a monster (<see cref="DuelEventView.Monster"/>, <see cref="DuelEventView.SpellTrap"/>).
    /// Only the monster itself hears it; no response window is known.</summary>
    EquipmentAttached,

    /// <summary>A card was sent to its owner's Graveyard (from the field, hand or Deck); <see cref="DuelEventView.Side"/>
    /// is its owner. Monsters leaving the field also raise <see cref="MonsterSentToGraveyard"/>. No response window.</summary>
    CardSentToGraveyard,

    /// <summary>A face-up monster was changed from Defense to Attack Position.</summary>
    MonsterChangedToAttack,

    /// <summary>A monster changed controller; <see cref="DuelEventView.Side"/> is the new controller,
    /// <see cref="DuelEventView.FieldSide"/> the previous one and <see cref="DuelEventView.CardOwner"/> its owner.</summary>
    MonsterControlChanged,

    /// <summary>A monster declared an attack (<see cref="DuelEventView.Monster"/> is the attacker, <see cref="DuelEventView.Side"/>
    /// its controller). Heard only by face-up cards, as a trigger before the attack's response window (Fairy Box).</summary>
    AttackDeclared,

    /// <summary>A monster left the field for its owner's hand (dlg 0xC7); <see cref="DuelEventView.Side"/> is its owner,
    /// <see cref="DuelEventView.FieldSide"/> its controller then and <see cref="DuelEventView.EffectOfSide"/> who returned it.</summary>
    MonsterReturnedToHand,
}

/// <summary>
/// An event as card code sees it. <see cref="Side"/> is the player it happened to
/// (the damaged player, the monster's owner, or the summoning player).
/// </summary>
public sealed record DuelEventView(DuelEventKind Kind, int Side)
{
    public int Amount { get; init; }
    public bool ByBattle { get; init; }
    /// <summary>For a monster sent to the Graveyard: it was destroyed (by battle or by an effect),
    /// not Tributed, used as material or simply sent.</summary>
    public bool Destroyed { get; init; }
    /// <summary>Battle damage from a direct attack.</summary>
    public bool DirectAttack { get; init; }
    public bool SpecialSummon { get; init; }
    /// <summary>A summon event that was a Flip Summon.</summary>
    public bool FlipSummon { get; init; }
    /// <summary>For a monster leaving the field: it had been flipped face-up before.</summary>
    public bool WasFlipped { get; init; }
    /// <summary>For <see cref="DuelEventKind.CardsDrawn"/>: the normal draw of the Draw Phase.</summary>
    public bool DuringDrawPhase { get; init; }
    /// <summary>For a Special Summon: the zone the monster came from (null: the Fusion Deck).</summary>
    public CardZone? SummonedFrom { get; init; }
    /// <summary>For a monster sent to the Graveyard or returned to the hand: the field it was on (its controller then).</summary>
    public int? FieldSide { get; init; }
    /// <summary>For a monster sent to the Graveyard: it was in Defense Position when it left.</summary>
    public bool WasInDefense { get; init; }
    /// <summary>The card involved, when there is one.</summary>
    public CardInfo? Card { get; init; }
    /// <summary>The monster on the field, for summon and Set events.</summary>
    public FieldMonster? Monster { get; init; }
    /// <summary>The Spell/Trap involved, for <see cref="DuelEventKind.EquipmentAttached"/>.</summary>
    public FieldSpellTrap? SpellTrap { get; init; }
    /// <summary>For <see cref="DuelEventKind.CardSentToGraveyard"/>: the card was discarded from the hand.</summary>
    public bool Discarded { get; init; }
    /// <summary>For cards sent to a Graveyard or monsters returned to the hand: the side that controls the card whose effect did it (null: battle,
    /// a rule or a cost-free move). "By your opponent's card effect" is <c>EffectOfSide == ctx.Opponent</c>.</summary>
    public int? EffectOfSide { get; init; }
    /// <summary>For <see cref="DuelEventKind.CardSentToGraveyard"/>: the card came straight from a Deck.</summary>
    public bool FromDeck { get; init; }
    /// <summary>With <see cref="Discarded"/>: the discard was the End Phase hand limit, not an effect or cost.</summary>
    public bool ByHandLimit { get; init; }
    /// <summary>For <see cref="DuelEventKind.MonsterControlChanged"/>: the player who owns the card.</summary>
    public int? CardOwner { get; init; }
}
