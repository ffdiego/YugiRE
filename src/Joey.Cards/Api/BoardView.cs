namespace Joey.Cards;

/// <summary>A monster on the field, as card code sees it. Attack/Defense are current values.</summary>
public sealed record FieldMonster(int Side, int Slot, CardInfo Card, bool FaceDown, bool InDefensePosition, int Attack, int Defense)
{
    /// <summary>The turn it was Normal, Flip or Special Summoned (0: Set and never summoned, or placed by the lab).</summary>
    public int SummonedTurn { get; init; }

    /// <summary>It was summoned (Normal, Flip or Special) in the current turn.</summary>
    public bool SummonedThisTurn { get; init; }

    /// <summary>Counters this card has gathered on the field (<see cref="EffectContext.AddCounter"/>).</summary>
    public int Counters { get; init; }

    /// <summary>A field rule shields it from targeted cards (Lord of D. on a face-up Dragon, native 0056C510).
    /// Effect choices (<see cref="ChooseMonster"/>) leave it out unless they are costs.</summary>
    public bool Shielded { get; init; }

    /// <summary>Spell Cards do not affect it now (<see cref="MonsterCard.UnaffectedBySpells"/>).</summary>
    public bool UnaffectedBySpells { get; init; }

    /// <summary>It has been turned face-up (flipped) since it arrived on the field.</summary>
    public bool WasFlipped { get; init; }

    /// <summary>It was Special Summoned (tokens included) and has stayed on the field since.</summary>
    public bool SpecialSummoned { get; init; }

    /// <summary>The player who owns it: the hand, Deck or Graveyard it goes back to.</summary>
    public int Owner { get; init; }

    /// <summary>A token: it vanishes instead of going to a hand, Deck or Graveyard.</summary>
    public bool IsToken { get; init; }
}

/// <summary>
/// A monster as a continuous stat effect sees it: identity and position only. Its ATK/DEF
/// are what is being calculated, so they are not part of the view.
/// </summary>
public sealed record StatTarget(int Side, int Slot, CardInfo Card, bool FaceDown, bool InDefensePosition)
{
    /// <summary>Face-up Equip Cards currently linked to this monster.</summary>
    public int EquipCount { get; init; }

    /// <summary>Counters this card has gathered on the field.</summary>
    public int Counters { get; init; }
}

/// <summary>An attack being declared: the attacker and its target (null for a direct attack).</summary>
/// <summary>A card in a Spell/Trap Zone (Slot 0-4) or the Field Spell Zone (<see cref="IsFieldSpell"/>).</summary>
public sealed record FieldSpellTrap(int Side, int Slot, CardInfo Card, bool FaceDown, bool IsFieldSpell = false)
{
    /// <summary>The monster this card is linked to as an Equip Card (side, slot), if any.</summary>
    public (int Side, int Slot)? EquippedTo { get; init; }

    /// <summary>The turn it was linked to <see cref="EquippedTo"/>.</summary>
    public int EquippedTurn { get; init; }

    /// <summary>Its effects are negated now (Imperial Order, Jinzo, World Suppression...).</summary>
    public bool Negated { get; init; }
}

public sealed record AttackView(FieldMonster Attacker, FieldMonster? Target);

/// <summary>
/// A chain link as card code sees it: its number (1 = first), who activated it, the card,
/// whether it is a monster's effect, and the monsters its activation picked as targets.
/// </summary>
public sealed record ChainLinkView(int Number, int Side, CardInfo Card, bool IsMonsterEffect,
    IReadOnlyList<FieldMonster> TargetMonsters)
{
    /// <summary>For a Spell whose activation picked exactly 1 monster: the other monsters that Spell could target now
    /// (its own choice filter, not the current target); see <see cref="EffectContext.RedirectPreviousLink"/>.</summary>
    public IReadOnlyList<FieldMonster> OtherTargets { get; init; } = [];
}

/// <summary>Read-only snapshot of the duel for deciding what an effect does.</summary>
public sealed record BoardView(IReadOnlyList<FieldMonster> Monsters, IReadOnlyList<int> DeckCounts,
    IReadOnlyList<IReadOnlyList<CardInfo>> Graveyards)
{
    public static readonly BoardView Empty = new([], [0, 0], [[], []]);

    /// <summary>Spell/Trap Zones and Field Spell Zones of both players.</summary>
    public IReadOnlyList<FieldSpellTrap> SpellTraps { get; init; } = [];
    public IReadOnlyList<int> LifePoints { get; init; } = [0, 0];
    public IReadOnlyList<int> HandCounts { get; init; } = [0, 0];
    public int ActivePlayer { get; init; }

    /// <summary>Per side: it Normal, Flip or Special Summoned a monster this turn.</summary>
    public IReadOnlyList<bool> SummonedThisTurn { get; init; } = [false, false];

    /// <summary>Per side: how many cards in its Graveyard were destroyed in battle during this turn.</summary>
    public IReadOnlyList<int> DestroyedInBattleThisTurn { get; init; } = [0, 0];

    /// <summary>Per side: Spell/Trap cards in its Graveyard sent there this turn by a card effect of its opponent.</summary>
    public IReadOnlyList<int> SpellsSentByOpponentEffectThisTurn { get; init; } = [0, 0];

    /// <summary>Per side: Graveyard cards that were sent there as Fusion Material for a Fusion Summon.</summary>
    public IReadOnlyList<int> FusionMaterialsInGraveyard { get; init; } = [0, 0];

    /// <summary>Per side: it cannot offer monsters as Tributes now (Mask of Restrict).</summary>
    public IReadOnlyList<bool> TributesForbidden { get; init; } = [false, false];

    /// <summary>Per side: it cannot Special Summon now (a summon lock this turn, or a face-up card's rule).</summary>
    public IReadOnlyList<bool> SummonsLocked { get; init; } = [false, false];

    /// <summary>Cards sent to the Graveyard are removed from play instead (Banisher of the Light is face-up).</summary>
    public bool GraveyardBanishes { get; init; }

    /// <summary>Per side: it cannot remove cards in either Graveyard from play now (Kycoo the Ghost Destroyer).</summary>
    public IReadOnlyList<bool> GraveyardBanishLocked { get; init; } = [false, false];

    public bool CanBanishFromGraveyards(int side) => !GraveyardBanishLocked[side];

    /// <summary>The active player is in Main Phase 1 (the Battle Phase is still ahead).</summary>
    public bool IsMainPhase1 { get; init; }

    /// <summary>The duel is in a Battle Phase.</summary>
    public bool IsBattlePhase { get; init; }

    /// <summary>The current turn number (the first turn is 1).</summary>
    public int Turn { get; init; }

    /// <summary>Cards removed from play, per owner.</summary>
    public IReadOnlyList<IReadOnlyList<CardInfo>> Banished { get; init; } = [[], []];
    public IReadOnlyList<CardInfo> BanishedOf(int side) => Banished[side];

    /// <summary>Fusion Monsters waiting in each side's Fusion Deck.</summary>
    public IReadOnlyList<IReadOnlyList<CardInfo>> FusionDecks { get; init; } = [[], []];
    public IReadOnlyList<CardInfo> FusionDeckOf(int side) => FusionDecks[side];

    /// <summary>Whether a side's Deck holds a matching card. For activation conditions that the native
    /// game checks against the Deck (Dark Magic Curtain 00581FC0); CPU preferences must not use it.</summary>
    public Func<int, Func<CardInfo, bool>, bool> DeckHas { get; init; } = (_, _) => false;

    /// <summary>Monster Card Zones a face-up card keeps from being used (Ground Collapse).</summary>
    public IReadOnlyList<(int Side, int Slot)> BlockedMonsterZones { get; init; } = [];

    /// <summary>Whether a side's hand holds a matching card, for the owner's activation conditions that the
    /// native game checks against the hand (The Flute of Summoning Dragon 00580360).</summary>
    public Func<int, Func<CardInfo, bool>, bool> HandHas { get; init; } = (_, _) => false;

    /// <summary>Whether this linked Equip Card could be switched to that face-up monster: a correct target for it other
    /// than the one it equips now (native 0056FC50). False for links that are not Equip Cards (Premature Burial).</summary>
    public Func<FieldSpellTrap, FieldMonster, bool> EquipFits { get; init; } = (_, _) => false;

    public IEnumerable<FieldSpellTrap> SpellTrapsOf(int side) => SpellTraps.Where(card => card.Side == side);

    /// <summary>A face-up Field Spell with this ID is on the field (the active field, native 0056B220).</summary>
    public static bool FieldIsActive(IReadOnlyList<FieldSpellTrap> spellTraps, ushort id) =>
        spellTraps.Any(card => card.IsFieldSpell && !card.FaceDown && !card.Negated && card.Card.Id == id);
    public int HandCount(int side) => HandCounts[side];

    public IReadOnlyList<CardInfo> GraveyardOf(int side) => Graveyards[side];

    public IEnumerable<FieldMonster> MonstersOf(int side) => Monsters.Where(monster => monster.Side == side);

    public int DeckCount(int side) => DeckCounts[side];
}
