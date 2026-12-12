using Joey.Cards;
namespace Joey.Core;

public enum DuelPhase { Main, Battle, End }

/// <summary>Explicit observed setup, not a gameplay action or full save-state.
/// Set cards here are assumed to have been set on an earlier turn.</summary>
public sealed record DuelCheckpoint(int Turn, DuelPhase Phase = DuelPhase.Main,
    bool DrawTaken = false, IReadOnlyList<Card?>? Side0SetSpells = null,
    IReadOnlyList<Card?>? Side1SetSpells = null);

public sealed record DuelMonsterDestruction(int Player, int Zone, Card Card, bool FaceDown, bool Defense)
{
    public RemovalCause Cause { get; init; } = RemovalCause.EffectDestruction;
}
/// <summary>A normal or ritual tribute, distinct from destruction.</summary>
public sealed record DuelMonsterTribute(int Player, int Zone, Card Card, bool FaceDown, bool Defense)
{
    public RemovalCause Cause { get; init; } = RemovalCause.Tribute;
}
/// <summary>Successfully destroyed S/T or FIELD; snapshot from before slot mutation.
/// Zone uses SpellTrapTargetRules.FieldZone for a Field Spell.</summary>
public sealed record DuelSpellTrapDestruction(int Player, int Zone, Card Card, bool FaceDown)
{
    public RemovalCause Cause => RemovalCause.EffectDestruction;
}
public sealed record DuelHandTransfer(int Player, int Index, Card Card, bool FromDeck);
/// <summary>Presentation-only notification, emitted after an effect places a monster.</summary>
public sealed record DuelSpecialSummon(int Player, int Zone, Card Card, bool FaceDownDefense,
    bool FaceUpDefense = false)
{
    public bool InDefense => FaceDownDefense || FaceUpDefense;
    // Snapshot only for presentation of a committed general Fusion.
    public IReadOnlyList<Card>? FusionMaterials { get; init; }
}
/// <summary>Committed normal summon or face-down Set; not a special summon or FLIP.</summary>
public sealed record DuelNormalSummon(int Player, int Zone, Card Card, bool FaceDown);
/// <summary>Observable Exodia win; five card snapshots in head, arms, legs order.</summary>
public sealed record DuelExodiaCompletion(int Player, IReadOnlyList<Card> Pieces);
/// <summary>Observed field placement of a Spirit Message during an opponent End Phase.</summary>
public sealed record DuelDestinyBoardMessagePlaced(int Player, int Zone, Card Card, bool FromDeck);
/// <summary>Five face-up field cards satisfy Destiny Board's F-I-N-A-L condition.</summary>
public sealed record DuelDestinyBoardCompletion(int Player, IReadOnlyList<Card> Pieces);

// Temporary local two-player turn engine. Deck order and progression are demo policy.
// Selected RE-backed battle/spell rules are marked individually; see src/README.md.
public sealed partial class Duel
{
    public event Action<DuelMonsterDestruction>? MonsterDestroyed;
    public event Action<DuelSpellTrapDestruction>? SpellTrapDestroyed;
    /// <summary>Fired once after a player completes all five unique Exodia pieces.</summary>
    public event Action<DuelExodiaCompletion>? ExodiaCompleted;
    public event Action<DuelDestinyBoardMessagePlaced>? DestinyBoardMessagePlaced;
    public event Action<DuelDestinyBoardCompletion>? DestinyBoardCompleted;
    /// <summary>Observational visual event after a valid tribute reaches the Graveyard.</summary>
    public event Action<DuelMonsterTribute>? MonsterTributed;
    public event Action<DuelHandTransfer>? HandTransferred;
    public event Action<DuelSpecialSummon>? MonsterSpecialSummoned;
    /// <summary>Presentation-only notice of a successful normal summon or Set.</summary>
    public event Action<DuelNormalSummon>? MonsterNormalSummoned;
    /// <summary>Committed manual position change, not an attack reveal.</summary>
    public event Action<DuelMonsterPositionChange>? MonsterPositionChanged;
    /// <summary>Presentation-only: an effect has already changed a deck's order.</summary>
    public event Action<int>? DeckShuffled;
    public event Action<int>? HandShuffled;
    /// <summary>A hand card was shown to both players (side, hand index, card): Crush Card checks.</summary>
    public event Action<int, int, Card>? HandCardRevealed;
    public event Action<int>? FieldShuffled;
    // A card was moved from a Deck into this side's hand by an effect: the hand shuffle follows the Deck shuffle.
    private readonly bool[] handShuffleAfterDeckShuffle = new bool[2];
    private readonly List<Card>[] hands = [[], []];
    private readonly Queue<Card>[] decks = [new(), new()];
    // Seeded sandbox-only effect shuffling; separate from initial deck randomization.
    private Random effectRandom = new(1979);
    /// <summary>Last P082/P088 deck-effect audit (sandbox, not native transcript).</summary>
    public DuelDeckFlowResult? LastDeckFlow { get; private set; }
    public MonsterWipeResult? LastMonsterWipe { get; private set; }
    // Keep Graveyard choices behind a complete board wipe or Fusion transaction.
    private bool deferringFieldRemovalTriggers;
    private readonly int[,] spellSetTurn = new int[2, 5];
    // Negate Attack ends the current Battle Phase; Main after Battle is
    // allowed but a second Battle Phase in the same turn is not.
    private bool battlePhaseEndedThisTurn;
    public IReadOnlyList<Card> DeckSnapshot(int player) => player is 0 or 1
        ? Array.AsReadOnly(decks[player].ToArray()) : throw new ArgumentOutOfRangeException(nameof(player));
    private readonly List<Card>[] graves = [[], []];
    // Serial choice resolution shared by post-graveyard effects and P165
    // Normal/Flip Summon triggers. Preserve provenance: battle and Graveyard
    // events must not be interpreted as a Summon, or vice versa.
    private readonly List<int> selectedBatchIndices = [];
    private readonly List<PendingDelayedRevival> delayedRevivals = [];
    // Crush Card: victim, first and last turn (Turn numbers) whose draws are checked, minimum ATK destroyed.
    private readonly List<(int Victim, int FirstTurn, int LastTurn, int MinAttack)> drawWatches = [];
    // Revivals declared when a monster was destroyed (Revival Jam), resolved after the response window.
    private readonly List<(int Side, Card Card, int Cost)> declaredRevivals = [];
    // Monster Card Zones a face-up Spell keeps unusable (Ground Collapse): the card, side and slot.
    private readonly List<(Card Source, int Side, int Slot)> blockedZones = [];
    // Hand cards kept face-down outside the field (Lightforce Sword): owner, card, Standby Phase turn they come back.
    private readonly List<(int Owner, Card Card, int DueTurn)> setAsideCards = [];
    private readonly List<EffectDecisionResolution> effectDecisionHistory = [];
    private long nextEffectDecisionId;
    public IReadOnlyList<PendingDelayedRevival> PendingDelayedRevivals => delayedRevivals.AsReadOnly();
    public IReadOnlyList<EffectDecisionResolution> EffectDecisionHistory => effectDecisionHistory.AsReadOnly();
    public record Equipment(Card Card, int Owner, int SourceZone, int TargetPlayer, int TargetZone, Card TargetCard)
    {
        /// <summary>A card-class link (Premature Burial, Call of the Haunted): no stat change of its own.</summary>
        public bool LinkOnly { get; init; }

        /// <summary>The turn the link was made.</summary>
        public int Turn { get; init; }

        /// <summary>Standby Phases of the equipped monster counted by the card (Germ Infection, Stim-Pack).</summary>
        public int StandbyPhases { get; set; }
    }
    private readonly List<Equipment> equipment = [];
    public IReadOnlyList<Equipment> EquipmentCards => equipment.AsReadOnly();
    private readonly byte[,] attackDeclarations = new byte[2, 5];
    private Card? firstBattleAttacker;
    private readonly bool[,] changedPosition = new bool[2, 5];
    public bool[,] DefensePosition { get; } = new bool[2, 5];
    public bool[,] MonsterFaceDown { get; } = new bool[2, 5];
    /// <summary>Whether the current occupant has previously been flipped face-up.
    /// Cleared whenever an occupant leaves or a new monster is placed.</summary>
    public bool[,] MonsterWasFlipped { get; } = new bool[2, 5];
    /// <summary>Turn in which each monster was Normal, Flip or Special Summoned; 0 if it was not.</summary>
    public int[,] MonsterSummonTurn { get; } = new int[2, 5];
    public IReadOnlyList<int> SelectedBatchIndices => selectedBatchIndices.AsReadOnly();
    public bool[,] SpellFaceDown { get; } = new bool[2, 5];
    private bool summoned, drawn;
    public PendingCardSelection? PendingCardSelection { get; private set; }
    /// <summary>Live board predicate: a face-up card negates FLIP effects (Royal Command), for both players.</summary>
    public bool FlipEffectsNegated =>
        FieldRuleActive(Joey.Cards.FieldRule.NegateFlipEffects, 0) || FieldRuleActive(Joey.Cards.FieldRule.NegateFlipEffects, 1);

    /// <summary>
    /// Determined destroyed at damage calculation, but still present during FLIP resolution.
    /// Such monsters cannot be returned to the hand by Penguin Soldier.
    /// </summary>
    public bool IsMarkedForBattleDestruction(int player, int zone) => IsQueuedBattleMarked(player, zone);
    public bool IsDraw { get; private set; } // Both players lose at once (sandbox draw).
    public bool GameOver => Winner is not null || IsDraw;
    private bool ActionsBlocked => LegacyActionsBlocked || primitiveActionQueue.IsBusy;
    private bool LegacyActionsBlocked => GameOver || PendingCardChoice is not null ||
        PendingCardSelection is not null ||
        PendingFusionSummon is not null || deferringFieldRemovalTriggers;
    private bool equipmentContextResolved = true; // Closed sandbox: static properties, no generic blockers.
    public IReadOnlyList<Card> Hand => hands[ActivePlayer];
    public IReadOnlyList<Card> HandFor(int player) => player is 0 or 1
        ? hands[player].AsReadOnly() : throw new ArgumentOutOfRangeException(nameof(player));
    public IReadOnlyList<Card> Graveyard(int player) => graves[player].AsReadOnly();
    public int DeckCount(int player) => decks[player].Count;
    public Card?[,] Monsters { get; } = new Card?[2, 5];
    public Card?[,] Spells { get; } = new Card?[2, 5];
    // One dedicated field-spell zone per player; at most one is face-up.
    // These arrays are also writable by bounded sandbox fixtures, like Spells.
    public Card?[] FieldSpells { get; } = new Card?[2];
    public bool[] FieldSpellFaceDown { get; } = new bool[2];
    public Card? ActiveFieldSpell => Enumerable.Range(0, 2)
        .Where(p => !FieldSpellFaceDown[p] && !(FieldSpells[p] is Card placed && CardEffectsNegated(placed, p)))
        .Select(p => FieldSpells[p]).FirstOrDefault(card => card is not null);
    public int[] Life { get; } = [8000, 8000];
    public int Turn { get; private set; } = 1;
    /// <summary>Side that plays turn 1 (decided before the duel, e.g. by the App's rock-paper-scissors scene).</summary>
    public int FirstPlayer { get; private set; }
    private bool firstPlayerLocked;

    /// <summary>Sets the side that plays turn 1 when it is decided after the duel is built (the App's
    /// rock-paper-scissors scene runs after Joey's opening, as the original does). Allowed only before the first
    /// admitted intent or turn change; the opening hands are already dealt and do not depend on it.</summary>
    public void ChooseFirstPlayer(int side)
    {
        if (side is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(side));
        if (firstPlayerLocked || Turn != 1) throw new InvalidOperationException("The first player is fixed once the duel has started.");
        FirstPlayer = side;
    }
    public int ActivePlayer => (Turn - 1 + FirstPlayer) % 2;
    public DuelPhase Phase { get; private set; }
    public bool IsMainPhase2 => Phase == DuelPhase.Main && battlePhaseEndedThisTurn;
    public int? Winner { get; private set; }
    public int? ExodiaWinner { get; private set; }
    public int? DestinyBoardWinner { get; private set; }

    private void CheckDestinyBoard(int player)
    {
        if (GameOver) return;
        var complete = DestinyBoardRules.CompleteField(player, Spells, SpellFaceDown);
        if (complete is null) return;
        DestinyBoardWinner = Winner = player;
        DestinyBoardCompleted?.Invoke(new(player, complete));
    }

    private (DuelZone Source, int Index, int Slot)? FindEndPhaseMessage(int endingPlayer)
    {
        int owner = 1 - endingPlayer;
        if (TrapEffectsNegated(owner) || DestinyBoardRules.NextMessage(owner, Spells, SpellFaceDown) is not ushort resourceId)
            return null;
        int slot = Enumerable.Range(0, 5).FirstOrDefault(z => Spells[owner, z] is null, -1);
        if (slot < 0) return null;

        int index = hands[owner].FindIndex(card => card.Id == resourceId);
        if (index >= 0) return (DuelZone.Hand, index, slot);
        int deckIndex = 0;
        foreach (var card in decks[owner])
        {
            if (card.Id == resourceId) return (DuelZone.Deck, deckIndex, slot);
            deckIndex++;
        }
        return null;
    }

    private void PlaceEndPhaseMessage(int owner, DuelZone source, int index, int slot)
    {
        bool fromDeck = source == DuelZone.Deck;
        Card chosen;
        if (fromDeck)
        {
            // Keep the deck's relative order and consume no RNG.
            Card[] cards = decks[owner].ToArray();
            chosen = cards[index];
            decks[owner].Clear();
            for (int i = 0; i < cards.Length; i++)
                if (i != index) decks[owner].Enqueue(cards[i]);
        }
        else
        {
            chosen = hands[owner][index];
            hands[owner].RemoveAt(index);
        }
        Spells[owner, slot] = chosen;
        SpellFaceDown[owner, slot] = false;
        DestinyBoardMessagePlaced?.Invoke(new(owner, slot, chosen, fromDeck));
        CheckDestinyBoard(owner);
    }

    private void CheckExodia(int player)
    {
        if (GameOver) return;
        var complete = ExodiaRules.CompleteHand(hands[player]);
        if (complete is null) return;
        ExodiaWinner = Winner = player;
        ExodiaCompleted?.Invoke(new(player, complete));
    }
    public const int EndTurnHandLimit = 6;
    // Native suppression/negation is not modeled; setting a spell does not activate it.
    public bool HandLimitDisabled => Enumerable.Range(0, 2).Any(p =>
        Enumerable.Range(0, 5).Any(z => Spells[p, z]?.Id == 0x593 && !SpellFaceDown[p, z]));
    public int PendingEndDiscards => Phase == DuelPhase.End && queuedEndReturn is null && !endPhaseEffectsRunning ? ExcessEndTurnCards : 0;
    private int ExcessEndTurnCards => HandLimitDisabled ? 0 : Math.Max(0, Hand.Count - EndTurnHandLimit);
    private Duel() { primitiveActionQueue = BuildActionQueue(); }
    // Demo orchestration: seeded shuffle and identical-deck local matches are not native RE claims.
    public static Duel FromDecks(IReadOnlyList<Card> first, IReadOnlyList<Card> second, int seed = 1979,
        IReadOnlyList<Card>? firstFusionDeck = null, IReadOnlyList<Card>? secondFusionDeck = null, bool shuffle = true,
        int firstPlayer = 0)
    {
        if (first.Count is < 40 or > 80 || second.Count is < 40 or > 80)
            throw new ArgumentException("Imported main decks must contain 40 to 80 cards");
        if (firstPlayer is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(firstPlayer));
        var duel = new Duel { effectRandom = new Random(unchecked(seed ^ 0x4D4A3220)), FirstPlayer = firstPlayer };
        duel.LoadFusionDeck(0, firstFusionDeck);
        duel.LoadFusionDeck(1, secondFusionDeck);
        var random = new Random(seed);
        for (int player = 0; player < 2; player++)
        {
            Card[] shuffled = (player == 0 ? first : second).ToArray();
            if (shuffle) random.Shuffle(shuffled); // shuffle=false: file order is draw order (first 5 = opening hand)
            duel.hands[player].AddRange(shuffled.Take(5).Select(card => duel.NewOccurrence(card, player)));
            foreach (var card in shuffled.Skip(5)) duel.decks[player].Enqueue(duel.NewOccurrence(card, player));
        }
        // Opening-hand win. Simultaneous Exodia opening hands are outside
        // the observed Joey replay corpus; the seeded sandbox resolves the
        // first player's hand first rather than claiming native priority.
        duel.CheckExodia(firstPlayer);
        duel.CheckExodia(1 - firstPlayer);
        return duel;
    }
    /// <summary>
    /// Minimal state hydration for differential tests against partially observed
    /// Joey snapshots. This is NOT a native save/load implementation: unknown
    /// deck/graveyard/flags/chain state is deliberately left at demo defaults.
    /// Only use fixtures that explicitly bound which fields are compared. Equipment
    /// context stays unknown unless the caller explicitly opts into closed sandbox policy.
    /// </summary>
    public static Duel FromPartialObservation(
        int activeSide,
        IReadOnlyList<Card> activeHand,
        IReadOnlyList<Card?> side0Monsters,
        IReadOnlyList<Card?> side1Monsters,
        int activeLifePoints,
        bool equipmentContextResolved = false,
        IReadOnlyList<Card>? side0Graveyard = null,
        IReadOnlyList<Card>? side1Graveyard = null,
        IReadOnlyList<Card>? side0Deck = null,
        IReadOnlyList<Card>? side1Deck = null,
        int effectShuffleSeed = 1979,
        IReadOnlyList<Card>? side0FusionDeck = null,
        IReadOnlyList<Card>? side1FusionDeck = null,
        DuelCheckpoint? checkpoint = null)
    {
        if (activeSide is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(activeSide));
        ArgumentNullException.ThrowIfNull(activeHand);
        ArgumentNullException.ThrowIfNull(side0Monsters);
        ArgumentNullException.ThrowIfNull(side1Monsters);
        if (side0Monsters.Count != 5 || side1Monsters.Count != 5)
            throw new ArgumentException("A partial observation must specify five monster slots per side.");
        if (activeLifePoints <= 0)
            throw new ArgumentOutOfRangeException(nameof(activeLifePoints),
                "This adapter only models an ongoing main phase.");
        if (activeHand.Any(card => card is null))
            throw new ArgumentException("Active hand must not contain null cards.", nameof(activeHand));

        int turn = checkpoint?.Turn ?? activeSide + 1;
        var phase = checkpoint?.Phase ?? DuelPhase.Main;
        if (turn < 1 || (turn - 1) % 2 != activeSide ||
            phase is not (DuelPhase.Main or DuelPhase.Battle) ||
            phase == DuelPhase.Battle && turn == 1)
            throw new ArgumentException("Checkpoint turn, side or phase is inconsistent.", nameof(checkpoint));
        var duel = new Duel
        {
            Turn = turn,
            Phase = phase,
            drawn = checkpoint?.DrawTaken ?? false,
            equipmentContextResolved = equipmentContextResolved,
            effectRandom = new Random(effectShuffleSeed)
        };
        duel.LoadFusionDeck(0, side0FusionDeck);
        duel.LoadFusionDeck(1, side1FusionDeck);
        duel.Life[activeSide] = activeLifePoints;
        duel.hands[activeSide].AddRange(activeHand.Select(card => duel.NewOccurrence(card, activeSide)));
        if (side0Graveyard is not null) duel.graves[0].AddRange(side0Graveyard.Select(card => duel.NewOccurrence(card, 0)));
        if (side1Graveyard is not null) duel.graves[1].AddRange(side1Graveyard.Select(card => duel.NewOccurrence(card, 1)));
        if (side0Deck is not null) foreach (var c in side0Deck) duel.decks[0].Enqueue(duel.NewOccurrence(c, 0));
        if (side1Deck is not null) foreach (var c in side1Deck) duel.decks[1].Enqueue(duel.NewOccurrence(c, 1));
        for (int slot = 0; slot < 5; slot++)
        {
            duel.Monsters[0, slot] = side0Monsters[slot] is Card a ? duel.NewOccurrence(a, 0) : null;
            duel.Monsters[1, slot] = side1Monsters[slot] is Card b ? duel.NewOccurrence(b, 1) : null;
        }
        void LoadSetSpells(int side, IReadOnlyList<Card?>? setSpells)
        {
            if (setSpells is null) return;
            if (setSpells.Count != 5 || setSpells.Any(c => c is not null && c.ClassCode is not (21 or 22 or 23)) ||
                turn == 1 && setSpells.Any(c => c is not null))
                throw new ArgumentException("Checkpoint requires five legal previously Set Spell/Trap slots.", nameof(checkpoint));
            for (int slot = 0; slot < 5; slot++)
            {
                if (setSpells[slot] is not Card spell) continue;
                duel.Spells[side, slot] = duel.NewOccurrence(spell, side);
                duel.SpellFaceDown[side, slot] = true;
                duel.spellSetTurn[side, slot] = turn - 1;
            }
        }
        LoadSetSpells(0, checkpoint?.Side0SetSpells);
        LoadSetSpells(1, checkpoint?.Side1SetSpells);
        duel.CheckExodia(activeSide);
        return duel;
    }

    public Duel(IEnumerable<Card> cards) : this()
    {
        var all = cards.Where(c => c.Name.Length > 0).ToList();
        var monsters = all.Where(c => c.IsMonster).Take(12).ToList();
        var warrior = all.FirstOrDefault(c => c.ClassCode == 15);
        if (warrior != null && !monsters.Take(3).Contains(warrior)) monsters.Insert(0, warrior);
        // Prioritize featured FLIP monsters in the local demo's opening hand.
        foreach (ushort id in new ushort[] { 601, 590,
                                             500, 540,
                                             1163,
                                              427, 101 })
        {
            var flip = all.FirstOrDefault(c => c.Id == id);
            if (flip is null) continue;
            monsters.Remove(flip);
            monsters.Insert(0, flip);
        }
        var spells = all.Where(c => EquipmentRules.Supports(c.Id) ||
            LifePointSpellRules.Supports(c.Id) || FieldSpellRules.Supports(c.Id) ||
            (c.ClassCode == 22 && (MonsterWipeRules.Scope(c.Id) is not null ||
                SpellTrapWipeRules.Supports(c.Id) || SpellTrapTargetRules.Supports(c.Id))))
            .OrderBy(c => c.Id == 300 ? 1 : 0).ToList();
        // Fixed reproducible fixture; both players have an opening hand and a small deck.
        for (int p = 0; p < 2; p++)
        {
            hands[p].AddRange(monsters.Take(3).Select(card => NewOccurrence(card, p)));
            hands[p].AddRange(spells.Select(card => NewOccurrence(card, p)));
            foreach (var c in monsters.Skip(3).Concat(spells)) decks[p].Enqueue(NewOccurrence(c, p));
        }
        CheckExodia(0);
        CheckExodia(1);
    }
    public static int NormalTributes(Card card) => card.Level <= 4 ? 0 : card.Level <= 6 ? 1 : 2;

    /// <summary>The Tributes <paramref name="side"/> must offer for this card now: a card may waive them (The Fiend Megacyber).</summary>
    internal int NormalTributesFor(int side, Card card) =>
        NamedTributes(card) is { } named ? named.Count :
        NormalTributes(card) > 0 && card.IsMonster && CardRegistry.For(card.Id) is MonsterCard monster &&
        monster.SummonsWithoutTribute(ActivationContext(card, side)) ? 0 : NormalTributes(card);
    private bool CanAttemptNormalSummon(int index, bool forSet = false) => !ActionsBlocked && Phase == DuelPhase.Main &&
        !SummonsLocked(ActivePlayer, null, forSet) && index >= 0 && index < Hand.Count && Hand[index].IsMonster &&
        (SummonsAsSpecial(index) || !summoned && !NormalSummonRules.RequiresSpecialSummon(Hand[index]));

    /// <summary>The hand monster is summoned by its own Special Summon with Tributes (a Toon while its
    /// controller's Toon World is face-up): the summon and Tribute choice of a Normal Summon, without
    /// using the Normal Summon of the turn, never Set.</summary>
    public bool SummonsAsSpecial(int index) =>
        index >= 0 && index < Hand.Count && HandSpecialSummonAllowed(ActivePlayer, Hand[index]);

    internal bool HandSpecialSummonAllowed(int side, Card card) =>
        CardEffects.Behavior(card).SummonedFromHandOnlyWith is { } needed && !SpecialSummonsLocked(side) &&
        Enumerable.Range(0, 5).Any(zone => Spells[side, zone] is { } spell && !SpellFaceDown[side, zone] && spell.Name == needed) ||
        NamedTributes(card) is not null && !SpecialSummonsLocked(side) && NamedTributeZones(side, card) is not null ||
        !SpecialSummonsLocked(side) && SummonedFromHandByFaceUpMonster(card);

    private bool SummonedFromHandByFaceUpMonster(Card card) =>
        Enumerable.Range(0, 2).Any(owner => Enumerable.Range(0, 5).Any(slot =>
            Monsters[owner, slot] is { } monster && !MonsterFaceDown[owner, slot] &&
            CardEffects.Behavior(monster) is MonsterCard enabler && enabler.LetsSpecialSummonFromHand(CardEffects.Info(card))));

    /// <summary>The Tributes this hand monster needs now (its named Tributes, a waived Tribute, or by Level).</summary>
    public int SummonTributesFor(int index) =>
        index >= 0 && index < Hand.Count ? NormalTributesFor(ActivePlayer, Hand[index]) : 0;

    private static IReadOnlyList<ushort>? NamedTributes(Card card) =>
        CardEffects.Behavior(card) is MonsterCard { SpecialSummonTributes: { Count: > 0 } names } ? names : null;

    /// <summary>For a monster Special Summoned by offering named monsters (Gate Guardian): one own zone holding each
    /// of them that can be Tributed, or null when one is missing.</summary>
    public int[]? NamedTributeZones(int side, Card card)
    {
        if (NamedTributes(card) is not { } names) return null;
        var zones = new List<int>();
        foreach (ushort name in names)
        {
            int zone = Enumerable.Range(0, 5).FirstOrDefault(z => !zones.Contains(z) && Monsters[side, z]?.Id == name &&
                CanTributeForSummon(side, z) && NamedTributeAccepted(card, side, z), -1);
            if (zone < 0) return null;
            zones.Add(zone);
        }
        return [.. zones];
    }

    private bool NamedTributeAccepted(Card card, int side, int zone) =>
        Monsters[side, zone] is not { } tribute || CardEffects.Behavior(card) is not MonsterCard monster ||
        monster.AcceptsNamedTribute(Board(), Monster(side, zone, tribute));

    // The chosen Tributes are exactly the named monsters (any order); always true for other monsters.
    internal bool NamedTributesMatch(Card card, IEnumerable<CardTarget> tributes)
    {
        if (NamedTributes(card) is not { } names) return true;
        var ids = new List<ushort>();
        foreach (var target in tributes)
        {
            if (!TryResolveCardTarget(target, out int at, out var tribute) ||
                target.Zone == DuelZone.Monster && !NamedTributeAccepted(card, target.Side, at)) return false;
            ids.Add(tribute.Id);
        }
        return ids.Order().SequenceEqual(names.Order());
    }

    private int AvailableNormalTributes() =>
        Enumerable.Range(0, 5).Count(z => CanTributeForSummon(ActivePlayer, z)) + (LentTributeSlot(ActivePlayer) is null ? 0 : 1);

    public bool CanSummonFromHand(int index) => CanPlaceFromHand(index, false);

    internal bool CanPlaceFromHand(int index, bool forSet) => CanAttemptNormalSummon(index, forSet) && HandPlayAffordable(ActivePlayer) &&
        AvailableNormalTributes() >= NormalTributesFor(ActivePlayer, Hand[index]) &&
        (NormalTributesFor(ActivePlayer, Hand[index]) > 0 || FirstFreeMonsterZone() >= 0);

    // Read-only reason from the same normal-placement eligibility checks.
    // Does not admit a command or duplicate the summon rule in presentation.
    public bool HasInsufficientNormalSummonTributes(int index) =>
        CanAttemptNormalSummon(index) && AvailableNormalTributes() < NormalTributesFor(ActivePlayer, Hand[index]);
    /// <summary>Inherent Special Summon: P252 cost only. This does not grant
    /// the delayed Equip/control effect or model summon negation chains.</summary>
    public bool CanSpecialSummonByGraveyardBanish(int handIndex) =>
        !ActionsBlocked && Phase == DuelPhase.Main && !SpecialSummonsLocked(ActivePlayer) && !GraveyardBanishLocked(ActivePlayer) &&
        handIndex >= 0 && handIndex < Hand.Count &&
        Hand[handIndex].IsMonster &&
        GraveyardBanishSummonRules.RequiredCount(Hand[handIndex].Id) is int required &&
        required > 0 && FirstFreeMonsterZone() >= 0 &&
        GraveyardBanishSummonRules.Candidates(Hand[handIndex].Id, graves[ActivePlayer]).Count >= required;

    public IReadOnlyList<CardSelectionCandidate> GraveyardBanishSummonCandidates(int handIndex) =>
        CanSpecialSummonByGraveyardBanish(handIndex)
            ? GraveyardBanishSummonRules.Candidates(Hand[handIndex].Id, graves[ActivePlayer])
            : Array.Empty<CardSelectionCandidate>();

    internal bool SpecialSummonByGraveyardBanish(int handIndex, int zone,
        Card expectedHandCard, IReadOnlyList<CardSelectionCandidate> cost,
        bool defense, out string message)
    {
        message = "Choose a valid Special Summon, three distinct Fiends in own Graveyard and a free zone.";
        int owner = ActivePlayer;
        if (!CanSpecialSummonByGraveyardBanish(handIndex) ||
            !ReferenceEquals(Hand[handIndex], expectedHandCard) ||
            zone is < 0 or >= 5 || Monsters[owner, zone] is not null || ZoneBlocked(owner, zone) ||
            !GraveyardBanishSummonRules.CanPay(expectedHandCard.Id, graves[owner], cost))
            return false;
        // Commit after the full cost, source and destination are checked.
        // This does not consume the normal summon allowance.
        foreach (var candidate in cost.OrderByDescending(c => c.SourceIndex))
            graves[owner].RemoveAt(candidate.SourceIndex);
        foreach (var candidate in cost)
            banished[owner].Add(candidate.Card);
        hands[owner].RemoveAt(handIndex);
        PlaceSelectedMonster(owner, zone, expectedHandCard, false, defense, from: Joey.Cards.CardZone.Hand);
        message = $"{expectedHandCard.Name}: banished {cost.Count} Graveyard monsters and Special Summoned.";
        return true;
    }

    public int FirstFreeMonsterZone(IReadOnlyList<int>? tributes = null) => Enumerable.Range(0, 5)
        .FirstOrDefault(z => (Monsters[ActivePlayer, z] == null && !ZoneBlocked(ActivePlayer, z)) || tributes?.Contains(z) == true, -1);
    public int FirstFreeSpellZone() => Enumerable.Range(0, 5).FirstOrDefault(z => Spells[ActivePlayer, z] == null, -1);
    public bool CanSetFromHand(int index) => index >= 0 && index < Hand.Count && (Hand[index].IsMonster
        ? CanPlaceFromHand(index, true) && !SummonsAsSpecial(index)
        : !ActionsBlocked && Phase == DuelPhase.Main && !SpellTrapsLocked && Hand[index].ClassCode is 21 or 22 or 23 &&
           HandPlayAffordable(ActivePlayer) &&
           !DestinyBoardRules.IsMessage(Hand[index].Id) &&
          (FieldSpellRules.Supports(Hand[index].Id) ? FieldSpells[ActivePlayer] is null : FirstFreeSpellZone() >= 0));
    public bool CanActivateFromHand(int index) => !ActionsBlocked && Phase == DuelPhase.Main && !SpellTrapsLocked &&
        HandPlayAffordable(ActivePlayer) &&
        index >= 0 && index < Hand.Count &&
        (FieldSpellRules.Supports(Hand[index].Id) && !HandSpellsMustBeSet ||
        (HandSpellZone() >= 0 && ((Hand[index].ClassCode == 22 && EquipmentRules.Supports(Hand[index].Id)) ||
            (FusionRules.Supports(Hand[index]) && HasFusionCombination()) ||
            Hand[index].Id == 0x593 || LifePointSpellRules.Supports(Hand[index].Id) ||
            (DrawSpellRules.Effect(Hand[index]) is { } draw && DeckCount(ActivePlayer) >= draw.Cards) ||
            (Hand[index].ClassCode == 22 && SpellTrapWipeRules.Supports(Hand[index].Id) &&
                HasSpellTrapWipeTargets(Hand[index].Id)) ||
            (Hand[index].ClassCode == 22 && SpellTrapTargetRules.Supports(Hand[index].Id) &&
                SpellTrapTargets(Hand[index].Id).Any()) ||
            (Hand[index].ClassCode == 22 && MonsterWipeRules.Targets(
                Hand[index].Id, ActivePlayer, Monsters, MonsterFaceDown).Count > 0))));
    private static bool SummonedInDefense(Card monster) =>
        CardEffects.Behavior(monster) is MonsterCard { SummonedInDefense: true };

    private void CommitNormalPlacement(int index, int player, int zone, bool faceDown, bool defense = false)
    {
        Monsters[player, zone] = hands[player][index];
        hands[player].RemoveAt(index);
        summoned = true;
        DefensePosition[player, zone] = faceDown || defense || SummonedInDefense(Monsters[player, zone]!);
        MonsterFaceDown[player, zone] = faceDown;
        MonsterWasFlipped[player, zone] = false;
        MonsterSummonTurn[player, zone] = faceDown ? 0 : Turn;
        MonsterNormalSummoned?.Invoke(new(player, zone, Monsters[player, zone]!, faceDown));
        RaiseMonsterEvent(faceDown ? DuelEventKind.MonsterSet : DuelEventKind.MonsterSummoned, player, zone);
        // Native placement 0x00568610 sets the same turn lock read by 0x0056B5A0.
        changedPosition[player, zone] = true;
    }

    private void FinishNormalPlacement(int player, int zone, bool faceDown, ref string message)
    {
        if (!faceDown)
        {
            if (PendingCardSelection is not null)
                message += " Resolve the pending card search.";
        }
    }
    public bool CanDraw => !ActionsBlocked && AllowsTurnDraw;
    private bool AllowsTurnDraw => Phase == DuelPhase.Main && !battlePhaseEndedThisTurn && !drawn;
    /// <summary>The Battle Phase can be entered only when one of the active player's monsters could attack in it
    /// (face-up, in Attack Position, not barred by a card, with its cost payable). Main Phase 2 is reachable
    /// only from the Battle Phase, so without an attacker neither phase is offered.</summary>
    public bool CanBeginBattle => !ActionsBlocked && AllowsBattlePhaseChange(enterBattle: true);
    public bool CanChangePosition(int zone) => !ActionsBlocked && Phase == DuelPhase.Main &&
        zone is >= 0 and < 5 && Monsters[ActivePlayer, zone] is { } card &&
        !IsManualPositionLocked(ActivePlayer, zone, card) &&
        !(MonsterFaceDown[ActivePlayer, zone] && SummonsLocked(ActivePlayer)); // Flip Summon
    public bool CanAttack(int zone) => !ActionsBlocked && Phase == DuelPhase.Battle && MayAttackInBattle(zone);
    /// <summary>The Battle Phase's ready-to-attack mark (004142C0 via 0056B730): the active player's monster may still
    /// declare an attack. Unlike <see cref="CanAttack"/> it ignores whether input is blocked, so it stays while other
    /// things animate, and goes once the monster has attacked.</summary>
    public bool ShowsAttackReady(int zone) => Phase == DuelPhase.Battle && !GameOver && MayAttackInBattle(zone);

    // Whether the monster could declare an attack in a Battle Phase, whatever the current phase.
    private bool MayAttackInBattle(int zone) =>
        zone is >= 0 and < 5 && Monsters[ActivePlayer, zone] is { } attacker &&
        !BlockedByDefense(ActivePlayer, zone, attacker) && !MonsterFaceDown[ActivePlayer, zone] &&
        (!HasDeclaredAttack(ActivePlayer, zone) ||
            AllowsQueuedAttackUse(ActivePlayer, zone, attacker, declared: false)) &&
        (!CardEffects.Behavior(attacker).CannotAttackDirectly || CountOccupiedMonsters(1 - ActivePlayer) > 0) &&
        !AttackRestrictedByContinuousSpells(ActivePlayer, attacker) && !CannotAttack(attacker) &&
        !AttacksTooSoon(attacker) && CanPayAttackCost(ActivePlayer, zone, attacker);
    // A monster in Defense Position cannot attack, unless its card says it can (Total Defense Shogun).
    private bool BlockedByDefense(int side, int slot, Card attacker) =>
        DefensePosition[side, slot] && !(CardEffects.Behavior(attacker) is MonsterCard { AttacksFromDefense: true });

    public bool CanAttackDirectly(int zone) => CanAttack(zone) &&
        DirectAttackAllowed(ActivePlayer, Monsters[ActivePlayer, zone]!);
    /// <summary>For a plan made before the Battle Phase: <see cref="CanAttack"/> and <see cref="CanAttackDirectly"/>
    /// without the phase and input conditions (the CPU looks ahead from its Main Phase 1).</summary>
    public bool CouldAttackInBattle(int zone) => MayAttackInBattle(zone);
    public bool CouldAttackDirectlyInBattle(int zone) => MayAttackInBattle(zone) &&
        DirectAttackAllowed(ActivePlayer, Monsters[ActivePlayer, zone]!);

    // A face-up Toon (any monster that "cannot attack in the same turn that it is summoned") summoned this turn.
    private bool AttacksTooSoon(Card attacker) =>
        CardEffects.Behavior(attacker).CannotAttackTurnSummoned && Enumerable.Range(0, 2).Any(side =>
            Enumerable.Range(0, 5).Any(zone => ReferenceEquals(Monsters[side, zone], attacker) && MonsterSummonTurn[side, zone] == Turn));

    private bool MayAttackTarget(int side, int slot, Card attacker, int targetSide, int targetSlot) =>
        Monsters[targetSide, targetSlot] is not Card target ||
        !CannotBeAttacked(targetSide, targetSlot) &&
        CardEffects.Behavior(attacker).MayAttack(Monster(targetSide, targetSlot, target), Board()) &&
        ForcedAttackTargetsAllow(side, attacker, targetSide, targetSlot);

    private bool DirectAttackAllowed(int player, Card attacker)
    {
        var behavior = CardEffects.Behavior(attacker);
        if (behavior.CannotAttackDirectly) return false;
        int opponent = 1 - player;
        for (int zone = 0; zone < 5; zone++)
            if (Monsters[opponent, zone] is Card defender && !behavior.AttacksDirectlyPast(Monster(opponent, zone, defender)))
                return false;
        return true;
    }

    private bool TakeTurnDraw(out bool skipped)
    {
        skipped = ConsumeDueDrawPhaseSkip();
        if (skipped)
        {
            drawn = true; // the turn-draw opportunity is consumed, without movement
            return true;
        }
        if (decks[ActivePlayer].Count == 0)
        {
            Winner = 1 - ActivePlayer;
            return false;
        }
        DrawToHand(ActivePlayer);
        drawn = true;
        return true;
    }

    internal IEnumerable<DuelSpellTrapTarget> SpellTrapTargets(ushort resourceId, int sourceZone = -1)
    {
        for (int player = 0; player < 2; player++)
        for (int zone = 0; zone <= SpellTrapTargetRules.FieldZone; zone++)
        {
            if (player == ActivePlayer && zone == sourceZone) continue;
            if (SpellTrapCardAt(player, zone) is Card card &&
                SpellTrapTargetRules.Accepts(resourceId, card, IsSpellTrapFaceDown(player, zone)))
                yield return new(player, zone, card);
        }
    }


    /// <summary>Unlike RemoveEquipmentCore, a bounced equip does not enter Graveyard.</summary>
    private void ReturnSpellTrapCardToOwnerHand(int player, int zone)
    {
        Card? card = SpellTrapCardAt(player, zone);
        if (card is null) return;
        if (zone == SpellTrapTargetRules.FieldZone)
        {
            NoteSpellTrapLeaving(card);
            FieldSpells[player] = null;
            FieldSpellFaceDown[player] = false;
        }
        else
        {
            var link = equipment.SingleOrDefault(e => e.Owner == player &&
                e.SourceZone == zone && ReferenceEquals(e.Card, card));
            if (link is not null) equipment.Remove(link);
            leavingLinkedMonster = link?.TargetCard;
            ClearSpellTrapSlot(player, zone);
        }
        hands[player].Add(card);
    }

    private Card? SpellTrapCardAt(int player, int zone) => zone == SpellTrapTargetRules.FieldZone
        ? FieldSpells[player] : Spells[player, zone];

    private bool IsSpellTrapFaceDown(int player, int zone) => zone == SpellTrapTargetRules.FieldZone
        ? FieldSpellFaceDown[player] : SpellFaceDown[player, zone];




    private static bool IsDestinyBoardPiece(Card card) =>
        card.Id == DestinyBoardRules.BoardResourceId || DestinyBoardRules.IsMessage(card.Id);

    private bool HasSpellTrapWipeTargets(ushort resourceId, int sourceZone = -1)
    {
        int caster = ActivePlayer;
        return SpellTrapWipeRules.CountOnSide(1 - caster, Spells, FieldSpells) > 0 ||
            SpellTrapWipeRules.HitsOwnSide(resourceId) &&
            SpellTrapWipeRules.CountOnSide(caster, Spells, FieldSpells, sourceZone) > 0;
    }



    private void DestroySpellTrapCard(int owner, int zone, bool banish = false)
    {
        if (zone == SpellTrapTargetRules.FieldZone)
        {
            SendFieldSpellToGraveyard(owner);
            return;
        }
        if (Spells[owner, zone] is not Card card) return;
        destroyingSpellTrap = true;
        try
        {
            RemoveEquipmentCore(owner, zone);
            if (Spells[owner, zone] is null) return;
            ClearSpellTrapSlot(owner, zone);
        }
        finally { destroyingSpellTrap = false; }
        (banish ? banished : graves)[OwnerOr(card, owner)].Add(card);
        if (banish) CardBanished?.Invoke(new(OwnerOr(card, owner), DuelZone.SpellTrap, card));
    }

    // The monster a leaving Spell/Trap was linked to, and whether it is being destroyed (OnLeftField).
    private Card? leavingLinkedMonster;
    private bool destroyingSpellTrap;

    private void ClearSpellTrapSlot(int owner, int zone)
    {
        // Links it made end with it, also if the same card comes back later.
        if (Spells[owner, zone] is Card leaving)
        {
            NoteSpellTrapLeaving(leaving);
            RemoveModifiers(modifier => ReferenceEquals(modifier.Source, leaving));
            modifiers.Remove(leaving);
            if (!SpellFaceDown[owner, zone] && Overrides(leaving, nameof(CardBehavior.OnLeftField)))
                leftField.Add((leaving, owner, leavingLinkedMonster, destroyingSpellTrap));
        }
        leavingLinkedMonster = null;
        Spells[owner, zone] = null;
        SpellFaceDown[owner, zone] = false;
        spellSetTurn[owner, zone] = 0;
    }




    /// <summary>Banisher of the Light: every card sent to a Graveyard is removed from play instead.</summary>
    private bool GraveyardBanishes => FieldRuleActive(FieldRule.BanishInsteadOfGraveyard, 0);

    // A card (not a monster leaving the field with its own events) goes to its owner's Graveyard, or is
    // removed from play while Banisher of the Light is face-up. Raises the generic "card sent" event.
    private void SendToOwnerGraveyard(int owner, Card card, DuelZone from, bool discarded = false, bool byHandLimit = false)
    {
        if (GraveyardBanishes)
        {
            banished[owner].Add(card);
            CardBanished?.Invoke(new(owner, from, card));
            return;
        }
        graves[owner].Add(card);
        RaiseCardSentEvent(owner, card, discarded, byHandLimit, fromDeck: from == DuelZone.Deck);
    }

    // The side whose card effect issued the command being executed (null otherwise).
    internal int? currentEffectSide;

    private void RaiseCardSentEvent(int owner, Card card, bool discarded = false, bool byHandLimit = false, bool fromDeck = false)
    {
        if (currentEffectSide is int actor && actor != owner) sentByOpponentEffectTurn[card] = Turn;
        sentAsFusionMaterial.Remove(card); // a new arrival; a Fusion payment marks it again right after
        RaiseCardSentEventCore(owner, card, discarded, byHandLimit, fromDeck);
    }

    private void RaiseCardSentEventCore(int owner, Card card, bool discarded, bool byHandLimit, bool fromDeck = false) =>
        RaiseEvent(new(Joey.Cards.DuelEventKind.CardSentToGraveyard, owner)
        {
            Card = CardEffects.Info(card), Discarded = discarded, ByHandLimit = byHandLimit, EffectOfSide = currentEffectSide,
            FromDeck = fromDeck,
        }, card);

    private void SendFieldSpellToGraveyard(int owner)
    {
        if (FieldSpells[owner] is not Card field) return;
        NoteSpellTrapLeaving(field);
        FieldSpells[owner] = null;
        SendToOwnerGraveyard(owner, field, DuelZone.FieldSpell);
        FieldSpellFaceDown[owner] = false;
    }

    /// <summary>Sandbox removal hook; not a claim about native destruction timing.</summary>
    internal bool RemoveFieldSpell(int owner)
    {
        if (ActionsBlocked || owner is < 0 or > 1 || FieldSpells[owner] is null) return false;
        SendFieldSpellToGraveyard(owner);
        return true;
    }

    private void ChangeLife(int player, int delta, bool deferDuelResult = false)
    {
        // Demo policy: LP cannot be negative; safe int ceiling for repeated healing.
        Life[player] = (int)Math.Clamp((long)Life[player] + delta, 0L, int.MaxValue);
        if (!deferDuelResult && Life[player] == 0 && delta < 0) Winner = 1 - player;
    }
    public int AttackValue(int p, int z) => EquipmentStats(p, z).Attack;
    public int DefenseValue(int p, int z) => EquipmentStats(p, z).Defense;
    private NativeAiStats EquipmentStats(int p, int z, NativeAiAttributeDelta battleBonus = default)
    {
        if (Monsters[p, z] is not Card monster) return default;
        // This sandbox uses DAT attributes. Field, equipment and aura contributions
        // are recalculated on demand before the final clamp.
        var stats = new NativeAiStats((ushort)monster.Index, (byte)(MonsterFaceDown[p, z] ? monster.ClassCode : EffectiveMonsterType(p, monster)),
            (byte)(monster.Properties >> 29), monster.Attack, monster.Defense);
        if (MonsterFaceDown[p, z]) return stats; // Native calculation returns before equipment deltas.
        var sum = CountedMonsterAttributes(p, monster.Id);
        foreach (var e in equipment.Where(e => e.TargetPlayer == p && e.TargetZone == z))
        {
            // A sandbox identity check, not a reconstruction of the native selection key.
            if (!ReferenceEquals(e.TargetCard, monster) || !ReferenceEquals(Spells[e.Owner, e.SourceZone], e.Card) ||
                SpellFaceDown[e.Owner, e.SourceZone] || e.LinkOnly && Joey.Cards.EquipmentEffects.For(e.Card.Id) is null ||
                CardEffectsNegated(e.Card, e.Owner)) continue;
            if (DynamicEquipmentRules.Supports(e.Card.Id))
            {
                int faceUpMonsters = Enumerable.Range(0, 5).Count(slot =>
                    Monsters[e.Owner, slot] is not null && !MonsterFaceDown[e.Owner, slot]);
                int spellTraps = Enumerable.Range(0, 5).Count(slot => Spells[e.Owner, slot] is not null)
                    + (FieldSpells[e.Owner] is null ? 0 : 1);
                var contribution = DynamicEquipmentRules.Evaluate(e.Card.Id, monster.Attack,
                    Life[e.Owner], Life[1 - e.Owner], faceUpMonsters, spellTraps);
                if (contribution.BaseAttack is int replacement) stats = stats with { Attack = replacement };
                sum = new(unchecked(sum.Attack + contribution.Delta.Attack),
                    unchecked(sum.Defense + contribution.Delta.Defense));
                continue;
            }
            if (Joey.Cards.EquipmentEffects.For(e.Card.Id) is { } definition)
            {
                if (definition.SetsOwnStats) stats = stats with { Attack = e.Card.Attack, Defense = e.Card.Defense };
                bool defenseChosen = definition.AttackOrDefense && Modifier<ChosenOptionModifier>(e.Card)?.Option == 1;
                int attackBonus = definition.AttackOrDefense && defenseChosen ? 0 : definition.Attack;
                int defenseBonus = definition.AttackOrDefense && !defenseChosen ? 0 : definition.Defense;
                sum = new(sum.Attack + attackBonus + definition.AttackPerStandby * e.StandbyPhases, sum.Defense + defenseBonus);
                continue;
            }
            if (e.Card.Id == EquipmentRules.FairyMeteorCrush) continue;
            var delta = NativeAiAttributes.EquipmentDelta(e.Card.Id, stats, monster.Id);
            if (!delta.IsSupported) throw new InvalidOperationException("Unsupported equipment in demo link list");
            sum = new(unchecked(sum.Attack + delta.Value.Attack), unchecked(sum.Defense + delta.Value.Defense));
        }
        // Global effects are derived from live links, never from a detached
        // card or a cached modifier. This includes the equipped WATER monster.
        foreach (var e in equipment)
        {
            if (!ReferenceEquals(Spells[e.Owner, e.SourceZone], e.Card) ||
                SpellFaceDown[e.Owner, e.SourceZone] ||
                !ReferenceEquals(Monsters[e.TargetPlayer, e.TargetZone], e.TargetCard) ||
                MonsterFaceDown[e.TargetPlayer, e.TargetZone]) continue;
            sum = new(sum.Attack + Joey.Cards.EquipmentEffects.GlobalAttackDelta(
                e.Card.Id, stats.AttributeCode), sum.Defense);
        }
        // The active Field Spell adds its bonus through the continuous stat bonuses below.
        for (int side = 0; side < 2; side++)
        for (int zone = 0; zone < 5; zone++)
        {
            if (Monsters[side, zone] is Card source && !MonsterFaceDown[side, zone])
                sum = new(sum.Attack + MonsterAuraRules.AttackDelta(source.Id, stats.AttributeCode), sum.Defense);
        }
        // Native 0056DD30: phase-dependent elemental summon effects.
        int opposingSouls = Enumerable.Range(0,5).Count(slot =>
            Monsters[1-p,slot]?.Id == ElementalBattleAttributeRules.SoulOfPurityAndLight &&
            !MonsterFaceDown[1-p,slot] && !IsMarkedForBattleDestruction(1-p,slot));
        sum = new(sum.Attack + ElementalBattleAttributeRules.AttackDelta(
            monster.Id, p, ActivePlayer, Phase == DuelPhase.Battle, opposingSouls), sum.Defense);
        var continuous = ContinuousStatBonus(p, z);
        sum = new(sum.Attack + continuous.Attack, sum.Defense + continuous.Defense);
        var modified = StatDelta(monster);
        sum = new(sum.Attack + modified.Attack + battleBonus.Attack,
            sum.Defense + modified.Defense + battleBonus.Defense);
        // Reverse Trap (0056DD30, flag 0x100000): the summed changes are subtracted from the base instead.
        if (StatChangesReversed) sum = new(-sum.Attack, -sum.Defense);
        // Accumulate all contributions and clamp once. Other native stages are absent.
        return NativeAiAttributes.ApplyResolvedTail(stats, sum, 0, AttackHalvings(monster));
    }
    private EquipmentTargetContext DuelEquipmentTarget(int player, int zone)
    {
        if (player is < 0 or > 1 || zone is < 0 or >= 5)
            return new(Player: player, Zone: zone);
        var card = Monsters[player, zone];
        return new(player, zone, card?.Index ?? 0, card?.Id ?? 0, !MonsterFaceDown[player, zone],
            // The Type it is treated as (DNA Surgery, Dragonic Attack), as a face-up monster.
            equipmentContextResolved ? (byte)(card is null ? 0 : MonsterFaceDown[player, zone] ? card.ClassCode : EffectiveMonsterType(player, card)) : null,
            equipmentContextResolved ? (byte)((card?.Properties ?? 0) >> 29) : null,
            equipmentContextResolved ? !TargetShielded(player, zone) : null);
    }
    public NativeAiResult<bool> EquipmentEligibility(int index, int targetPlayer, int targetZone)
    {
        if (ActionsBlocked || Phase != DuelPhase.Main || index < 0 || index >= Hand.Count ||
            targetPlayer is < 0 or > 1 || targetZone is < 0 or >= 5 || HandSpellZone() < 0 ||
            Hand[index].ClassCode != 22 || Monsters[targetPlayer,targetZone] is not { IsMonster: true })
            return NativeAiResult<bool>.Supported(false);
        return EquipmentRules.Eligibility(Hand[index].Id, DuelEquipmentTarget(targetPlayer, targetZone));
    }
    /// <summary>Explicit sandbox removal, not an activation, native movement rule or trigger.</summary>
    internal bool RemoveEquipment(int owner, int sourceZone) =>
        !ActionsBlocked && RemoveEquipmentCore(owner, sourceZone);

    // Cleanup from combat/returns is mandatory even while a duel is ending
    // or a FLIP is pending. Only external actions use the interaction guard.
    private bool RemoveEquipmentCore(int owner, int sourceZone)
    {
        if (owner is < 0 or > 1 || sourceZone is < 0 or >= 5) return false;
        var e = equipment.SingleOrDefault(e => e.Owner == owner && e.SourceZone == sourceZone);
        if (e is null) return false;
        equipment.Remove(e);
        // Preserve an unrelated occupant if a caller directly replaced a public fixture slot.
        if (ReferenceEquals(Spells[owner, sourceZone], e.Card))
        {
            leavingLinkedMonster = e.TargetCard;
            ClearSpellTrapSlot(owner, sourceZone);
        }
        SendToOwnerGraveyard(owner, e.Card, DuelZone.SpellTrap);
        return true;
    }

    private DuelMonsterPositionChange CommitManualPosition(int owner, int zone, bool countsAsManualChange = true)
    {
        var monster = Monsters[owner, zone]!;
        bool flipped = MonsterFaceDown[owner, zone];
        bool oldDefense = DefensePosition[owner, zone];
        // A Flip Summon of a card summoned in Defense Position keeps it there.
        DefensePosition[owner, zone] = flipped && SummonedInDefense(monster) || !oldDefense;
        MonsterFaceDown[owner, zone] = false;
        if (countsAsManualChange) changedPosition[owner, zone] = true;
        if (flipped) MonsterWasFlipped[owner, zone] = true;
        var change = new DuelMonsterPositionChange(owner, zone, monster,
            flipped, oldDefense, false, DefensePosition[owner, zone]);
        MonsterPositionChanged?.Invoke(change);
        return change;
    }

    private void FinishManualPosition(DuelMonsterPositionChange change, out string message)
    {
        int owner = change.Player, zone = change.Zone;
        Card monster = change.Card;
        message = "";
        if (change.FlipSummoned)
        {
            MonsterSummonTurn[owner, zone] = Turn;
            RaiseMonsterEvent(DuelEventKind.MonsterSummoned, owner, zone, flipSummon: true);
            if (PendingCardSelection is not null)
                message = $"{monster.Name} Flip Summoned: resolve its pending effect.";
            else if (message.Length == 0)
                message = "Flip Summon: face-up attack position.";
        }
        else
        {
            if (change.FaceUpAttackToDefense) RaiseMonsterEvent(DuelEventKind.MonsterChangedToDefense, owner, zone);
            if (change.FaceUpDefenseToAttack) RaiseMonsterEvent(DuelEventKind.MonsterChangedToAttack, owner, zone);
            message = DefensePosition[owner, zone] ?
                "Monster in face-up defense (demo)." : "Monster in attack position (demo).";
        }
    }
    private bool AllowsBattlePhaseChange(bool enterBattle) => enterBattle
        ? Turn > 1 && Phase == DuelPhase.Main && !battlePhaseEndedThisTurn && Enumerable.Range(0, 5).Any(MayAttackInBattle)
        : Phase == DuelPhase.Battle;

    private void ApplyBattlePhaseChange(bool enterBattle)
    {
        if (enterBattle) Phase = DuelPhase.Battle;
        else EnterMainPhase2();
    }

    private void EnterMainPhase2()
    {
        Phase = DuelPhase.Main;
        battlePhaseEndedThisTurn = true;
        firstBattleAttacker = null;
    }

    private void DrawToHand(int player, bool checkExodia = true)
    {
        Card card = decks[player].Dequeue();
        int index = hands[player].Count;
        hands[player].Add(card);
        HandTransferred?.Invoke(new(player, index, card, FromDeck: true));
        if (checkExodia) CheckExodia(player);
    }







    private void PlaceSelectedMonster(int owner, int zone, Card card, bool faceDownDefense, bool faceUpDefense = false,
        IReadOnlyList<Card>? fusionMaterials = null, Joey.Cards.CardZone? from = null)
    {
        // Light of Intervention (005ADB10): a face-down Special Summon lands face-up in Defense Position.
        if (faceDownDefense && FaceDownForbidden(owner)) (faceDownDefense, faceUpDefense) = (false, true);
        Monsters[owner, zone] = card;
        MonsterFaceDown[owner, zone] = faceDownDefense;
        DefensePosition[owner, zone] = faceDownDefense || faceUpDefense;
        MonsterWasFlipped[owner, zone] = false;
        changedPosition[owner, zone] = true;
        attackDeclarations[owner, zone] = 0;
        MonsterSummonTurn[owner, zone] = Turn;
        SetModifier(card, new SpecialSummonedModifier());
        MonsterSpecialSummoned?.Invoke(new(owner, zone, card, faceDownDefense, faceUpDefense) { FusionMaterials = fusionMaterials });
        RaiseMonsterEvent(DuelEventKind.MonsterSummoned, owner, zone, specialSummon: true, summonedFrom: from);
    }










    private void RemoveMonster(int p, int z, bool destroyedByBattle = false, bool isTribute = false,
        bool isFusionMaterial = false, bool queueLinkedConsequences = false,
        RemovalCause? removalCause = null, bool banish = false)
    {
        Card removed = Monsters[p, z]!;
        bool faceDown = MonsterFaceDown[p, z];
        bool defense = DefensePosition[p, z];
        bool previouslyFlipped = MonsterWasFlipped[p, z];
        int owner = OwnerOr(removed, p);
        if (IsToken(removed)) { } // a token leaving the field goes nowhere
        else if (banish || GraveyardBanishes)
        {
            banished[owner].Add(removed); // removed from play: no Graveyard event
            CardBanished?.Invoke(new(owner, DuelZone.Monster, removed));
        }
        else
        {
            graves[owner].Add(removed);
            if (destroyedByBattle) battleDestroyedTurn[removed] = Turn;
            RaiseEvent(new(DuelEventKind.MonsterSentToGraveyard, owner)
                {
                    ByBattle = destroyedByBattle, Card = CardEffects.Info(removed), WasFlipped = MonsterWasFlipped[p, z],
                    Destroyed = destroyedByBattle || removalCause is RemovalCause.EffectDestruction or RemovalCause.BattleDestruction,
                    FieldSide = p, WasInDefense = defense, EffectOfSide = currentEffectSide,
                }, removed);
            RaiseCardSentEvent(owner, removed);
        }
        ClearMonsterSlot(p, z, removeEquipment: !queueLinkedConsequences);

        // A separate sent-from-field-to-Graveyard effect. The legacy P065
        // description conditions this on the same card having been flipped.
        // Never apply it to a normal face-up summon, an unflipped Set card,
        // bounce to hand, or Fusion Gate's banishment.


        if (isTribute)
            MonsterTributed?.Invoke(new(p, z, removed, faceDown, defense)
                { Cause = removalCause ?? RemovalCause.Tribute });
        else if (!isFusionMaterial)
            MonsterDestroyed?.Invoke(new(p, z, removed, faceDown, defense)
                { Cause = destroyedByBattle ? RemovalCause.BattleDestruction :
                    removalCause ?? RemovalCause.EffectDestruction });
    }

    private void ReturnMonsterToHand(int player, int zone, bool removeEquipment = true)
    {
        Card card = Monsters[player, zone]!;
        ClearMonsterSlot(player, zone, removeEquipment);
        int owner = OwnerOr(card, player);
        if (IsToken(card)) return;
        if (FusionRules.IsFusionMonster(card)) fusionDecks[owner].Add(card);
        else
        {
            hands[owner].Add(card);
            CheckExodia(owner);
            RaiseEvent(new(DuelEventKind.MonsterReturnedToHand, owner)
                { Card = CardEffects.Info(card), FieldSide = player, EffectOfSide = currentEffectSide }, card);
        }
    }

    private void ClearMonsterSlot(int player, int zone, bool removeEquipment = true)
    {
        if (Monsters[player, zone] is Card departing)
        {
            ClearModifiers(departing);
        }
        ResetMonsterSlot(player, zone);
        // Attached equips go to their owners' Graveyards when the monster leaves.
        if (removeEquipment)
            foreach (var e in equipment.Where(e => e.TargetPlayer == player && e.TargetZone == zone).ToArray())
                RemoveEquipmentCore(e.Owner, e.SourceZone);
    }

    private void ResetMonsterSlot(int player, int zone)
    {
        Monsters[player, zone] = null;
        DefensePosition[player, zone] = MonsterFaceDown[player, zone] = false;
        MonsterWasFlipped[player, zone] = false;
        MonsterSummonTurn[player, zone] = 0;
        changedPosition[player, zone] = false;
        attackDeclarations[player, zone] = 0;
    }
    private void AdvanceTurn()
    {
        ExpireDrawPhaseSkipOnTurnExit();
        ExpireStandbyPhaseSkipOnTurnExit();
        ExpireTurnModifiers();
        Turn++;
        // A skipped turn passes at once: the player who ended the turn takes the next one too.
        if (skipNextTurn[ActivePlayer])
        {
            skipNextTurn[ActivePlayer] = false;
            ExpireTurnModifiers();
            Turn++;
        }
        Phase = DuelPhase.Main; summoned = drawn = false;
        battlePhaseEndedThisTurn = false;
        firstBattleAttacker = null;
        Array.Clear(attackDeclarations); Array.Clear(changedPosition);
        // A Standby opportunity follows the turn-draw opportunity (including a skipped Draw Phase); see
        // ExecuteQueuedTurnDraw, not the turn increment itself.
    }



}
