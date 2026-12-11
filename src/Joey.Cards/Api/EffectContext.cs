namespace Joey.Cards;

/// <summary>What a card effect knows when it triggers, plus helpers that build steps.</summary>
public sealed record EffectContext(CardInfo Self, int Owner, CardZone From, bool DestroyedByBattle)
{
    public BoardView Board { get; init; } = BoardView.Empty;

    /// <summary>For a monster leaving the field: it had been flipped face-up before.</summary>
    public bool WasFlipped { get; init; }

    /// <summary>For a monster sent from the field to the Graveyard: it was destroyed (battle or effect).
    /// For a Spell/Trap leaving the field (<see cref="CardBehavior.OnLeftField"/>): it was destroyed.</summary>
    public bool Destroyed { get; init; }

    /// <summary>For <see cref="CardBehavior.OnLeftField"/>: the monster this card was linked to
    /// (<see cref="EquipSelf"/>), when it is still on the field.</summary>
    public FieldMonster? LinkedMonster { get; init; }
    /// <summary>The Spell/Trap this card was linked to by <see cref="Joey.Cards.LinkSelfToSpellTrap"/>, while it is on the field.</summary>
    public FieldSpellTrap? LinkedSpellTrap { get; init; }

    /// <summary>For <see cref="EffectMonster.OnAttacked"/>: the monster that attacked this card.</summary>
    public FieldMonster? BattleAttacker { get; init; }

    /// <summary>For <see cref="CardBehavior.OnDrawn"/>: the card just drawn, in its owner's hand.</summary>
    public ZoneCard? SelfInHand { get; init; }

    /// <summary>This card in its owner's Graveyard (the most recent copy), when it is there.</summary>
    public ZoneCard? SelfInOwnGraveyard()
    {
        var grave = Board.GraveyardOf(Owner);
        for (int i = grave.Count - 1; i >= 0; i--)
            if (grave[i].Id == Self.Id) return new(Owner, CardZone.Graveyard, i, grave[i]);
        return null;
    }

    /// <summary>This card on the field (FLIP and summon effects), when it is there.</summary>
    public FieldMonster? SelfOnField { get; init; }

    /// <summary>The turn this face-up Spell/Trap was first on the field (0: unknown or not there).</summary>
    public int SelfFaceUpSinceTurn { get; init; }

    /// <summary>How many turns of <paramref name="side"/> there have been since this card was face-up,
    /// the current one included (turns alternate; the active player owns the current turn).</summary>
    public int TurnsOf(int side)
    {
        if (SelfFaceUpSinceTurn <= 0) return 0;
        int count = 0;
        for (int turn = Board.Turn; turn >= SelfFaceUpSinceTurn; turn--)
            if (((Board.Turn - turn) % 2 == 0) == (Board.ActivePlayer == side)) count++;
        return count;
    }

    /// <summary>This Spell/Trap on the field (Set, or face-up as a chain link), when it is there.</summary>
    public FieldSpellTrap? SelfSpellTrap { get; init; }

    /// <summary>This face-up Spell/Trap was activated again (it was already face-up, not flipped from Set).</summary>
    public bool ActivatedWhileFaceUp { get; init; }

    /// <summary>The chain link this card answers: the last link while it may be activated,
    /// the link just below its own once it is part of the chain. Null outside a chain.</summary>
    public ChainLinkView? PreviousLink { get; init; }

    /// <summary>Ask this card's owner whether to apply an optional ("you can") effect.</summary>
    public Confirm Confirm() => new(Owner);
    public Announce Announce(string text) => new(Owner, text);
    public EffectStep SetFromHand(ZoneCard card) => new SetFromHand(card);
    public ReturnToHand ReturnToHand(FieldMonster monster) => new(monster);
    public ChooseSpellTrap ChooseSpellTrap(Func<FieldSpellTrap, bool> filter, Func<FieldSpellTrap, int> cpuPrefers) =>
        new(Owner, filter, cpuPrefers);
    public DestroySpellTrap Destroy(FieldSpellTrap card) => new(card);
    public ReturnSpellTrapToHand ReturnToHand(FieldSpellTrap card) => new(card);
    public LoseLifePoints LoseLifePoints(int amount) => new(Owner, amount);
    public DiscardHand DiscardHand(int side) => new(side);
    public ReturnHandToDeck ReturnHandToDeck(int side) => new(side);
    public MillDeck MillDeck(int side, int count) => new(side, count);
    public BanishTopOfDeck BanishTopOfDeck(int count) => new(Owner, count);
    public BanishRandomFromHand BanishRandomFromHand(int count) => new(Owner, count);
    public DiscardRandomFromHand DiscardRandomFromHand(int side, int count) => new(side, count);
    public SetAsideRandomFromHand SetAsideRandomFromHand(int side, int returnOnTurn) => new(side, returnOnTurn);
    public ReturnHandCardToDeck ReturnHandCardToDeck(ZoneCard card) => new(card);
    public ReturnToDeck ReturnToDeck(FieldMonster monster) => new(monster);
    public ReturnToDeck ReturnToOpponentDeck(FieldMonster monster) => new(monster) { ToOpponentDeck = true };
    public PreventAttack PreventAttack(FieldMonster target, bool whileSourceFaceUp = false) => new(target, whileSourceFaceUp);
    public HalveAttack HalveAttack(FieldMonster target) => new(target);

    public int Opponent => 1 - Owner;

    public EffectStep Draw(int side, int count = 1) => new Draw(side, count);
    public EffectStep GainLifePoints(int side, int amount) => new GainLifePoints(side, amount);
    public EffectStep Damage(int side, int amount) => new Damage(side, amount);
    public EffectStep UnloggedDamage(int side, int amount) => new Damage(side, amount) { Unlogged = true };
    public EffectStep Destroy(FieldMonster monster) => new Destroy(monster);
    public EffectStep BanishUntilNextStandby(FieldMonster monster) => new BanishUntilNextStandby(monster);
    public EffectStep LinkSelfToSpellTrap(FieldSpellTrap target) => new LinkSelfToSpellTrap(target);
    public EffectStep AllowTributeOf(FieldMonster monster) => new AllowTributeOf(Owner, monster);
    public EffectStep DestroyAndBanish(FieldMonster monster) => new Destroy(monster) { Banish = true };
    public EffectStep DestroyAndBanish(FieldSpellTrap card) => new DestroySpellTrap(card) { Banish = true };
    public EffectStep BanishFromDecks(Func<CardInfo, bool> filter) => new BanishFromDecks(Owner, filter);
    public Tribute Tribute(FieldMonster monster) => new(monster);
    public NegateActivation NegateActivation(ChainLinkView link) => new(link);
    public Discard Discard(ZoneCard card) => new(card);
    public EffectStep SendFromDeckToGraveyard(ZoneCard card) => new SendFromDeckToGraveyard(card);
    public ChooseFromZone ChooseFromHand(Func<CardInfo, bool> filter, int min, int max, Func<CardInfo, int> cpuPrefers) =>
        new(Owner, Owner, CardZone.Hand, filter, min, max, cpuPrefers);
    /// <summary>Pick cards of the own hand to discard (the card then yields <see cref="Discard"/> for each).</summary>
    public ChooseFromZone ChooseDiscards(Func<CardInfo, bool> filter, int min, int max, Func<CardInfo, int> cpuPrefers) =>
        ChooseFromHand(filter, min, max, cpuPrefers) with { Discards = true };
    public ChooseFromZone ChooseFromHandOf(int side, Func<CardInfo, bool> filter, int min, int max,
        Func<CardInfo, int> cpuPrefers) => new(side, side, CardZone.Hand, filter, min, max, cpuPrefers);
    public PickAtRandom PickAtRandom(int count) => new(count);
    public EffectStep RedirectAttack(FieldMonster target) => new RedirectAttack(target);
    public EffectStep ReplaceAttacker(FieldMonster newAttacker) => new ReplaceAttacker(newAttacker);
    public EffectStep NegateAttack(bool endBattlePhase = false) => new NegateCurrentAttack(endBattlePhase);
    public EffectStep FlipFaceUpAttack(FieldMonster monster, bool activateFlip = false) =>
        new FlipFaceUpAttack(monster, activateFlip);
    public EffectStep RevealFaceUp(FieldMonster monster) => new RevealFaceUp(monster);
    /// <summary>Before a Spell acts on the one monster it designated (see <see cref="Joey.Cards.SpellShield"/>).</summary>
    public SpellShield SpellShield(FieldMonster monster) => new(monster);
    public EffectStep ShowMonster(FieldMonster monster) => new ShowMonster(monster);
    public EffectStep TurnFaceDown(FieldMonster monster) => new TurnFaceDown(monster);
    public EffectStep DestroyInHandAndDeck(int side, Func<CardInfo, bool> filter) => new DestroyInHandAndDeck(side, filter);

    /// <summary>Let this card's owner pick cards from their own Graveyard.</summary>
    public ChooseFromZone ChooseFromGraveyard(Func<CardInfo, bool> filter, int min, int max, Func<CardInfo, int> cpuPrefers) =>
        new(Owner, Owner, CardZone.Graveyard, filter, min, max, cpuPrefers);

    /// <summary>Let this card's owner pick cards from both Graveyards, their own listed first.</summary>
    public ChooseFromZone ChooseFromBothGraveyards(Func<CardInfo, bool> filter, int min, int max, Func<CardInfo, int> cpuPrefers) =>
        new(Owner, Owner, CardZone.Graveyard, filter, min, max, cpuPrefers) { BothSides = true };

    /// <summary>Let this card's owner pick cards from their own Deck.</summary>
    public ChooseFromZone ChooseFromDeck(Func<CardInfo, bool> filter, int min, int max, Func<CardInfo, int> cpuPrefers) =>
        new(Owner, Owner, CardZone.Deck, filter, min, max, cpuPrefers);

    public EffectStep SpecialSummon(ZoneCard card, bool faceDownDefense = false) => new SpecialSummon(card, faceDownDefense);

    /// <summary>Special Summon in face-up Attack or Defense chosen by the summoning player (native 005ADB10);
    /// with <paramref name="defenseFaceDown"/> the Defense option is face-down; <paramref name="toSide"/>
    /// is the field it lands on (default: the side it is taken from).</summary>
    public EffectStep SpecialSummonAskingPosition(ZoneCard card, bool defenseFaceDown = false, int? toSide = null) =>
        new SpecialSummon(card) { AsksPosition = true, DefenseFaceDown = defenseFaceDown, ToSide = toSide };

    /// <summary>Special Summon face-up to a given field, in Attack or Defense Position.</summary>
    public EffectStep SpecialSummonTo(ZoneCard card, int side, bool defense) =>
        new SpecialSummon(card) { ToSide = side, FaceUpDefense = defense };
    public EffectStep ShuffleDeck(int side) => new ShuffleDeck(side);
    public EffectStep ReturnGraveyardToDeck(int side) => new ReturnGraveyardToDeck(side);

    public OfferToPayLifePoints OfferToPayLifePoints(int amount) => new(Owner, amount);
    public ReviveAtNextStandby ReviveAtNextStandby() => new(Owner);

    /// <summary>Free Monster Zones on this card's owner's side.</summary>
    public int FreeMonsterZones => FreeMonsterZonesOf(Owner);
    public int FreeMonsterZonesOf(int side) => 5 - Board.MonstersOf(side).Count();
    public int FreeSpellTrapZonesOf(int side) => 5 - Board.SpellTrapsOf(side).Count(card => !card.IsFieldSpell);
    public EffectStep EquipFromGraveyard(ZoneCard card, FieldMonster monster) => new EquipFromGraveyard(card, monster, Owner);
    public EffectStep EquipFromField(FieldMonster card, FieldMonster monster) => new EquipFromField(card, monster, Owner);

    /// <summary>Let <paramref name="side"/> pick cards from their own Graveyard.</summary>
    public ChooseFromZone ChooseFromGraveyardOf(int side, Func<CardInfo, bool> filter, int min, int max,
        Func<CardInfo, int> cpuPrefers) => new(side, side, CardZone.Graveyard, filter, min, max, cpuPrefers);

    public EffectStep AddToHand(ZoneCard card) => new AddToHand(card);
    public EffectStep RedirectPreviousLink(FieldMonster newTarget) => new RedirectPreviousLink(newTarget);
    public AddFirstFromDeck AddFirstFromDeck(Func<CardInfo, bool> filter) => new(Owner, filter);
    public EffectStep BorrowSpell(ZoneCard card) => new BorrowSpell(card, Owner);
    /// <summary>Let this card's owner pick cards from the opponent's Graveyard.</summary>
    public ChooseFromZone ChooseFromOpponentGraveyard(Func<CardInfo, bool> filter, int min, int max, Func<CardInfo, int> cpuPrefers) =>
        new(Owner, Opponent, CardZone.Graveyard, filter, min, max, cpuPrefers);
    public EffectStep Banish(ZoneCard card) => new Banish(card);
    /// <summary>Let this card's owner pick Fusion Monsters from their own Fusion Deck.</summary>
    public ChooseFromZone ChooseFromFusionDeck(Func<CardInfo, bool> filter, int min, int max, Func<CardInfo, int> cpuPrefers) =>
        new(Owner, Owner, CardZone.FusionDeck, filter, min, max, cpuPrefers);
    public EffectStep ReturnBanishedToGraveyard(ZoneCard card) => new ReturnBanishedToGraveyard(card);
    /// <summary>Let <paramref name="side"/> pick cards from their own removed-from-play pile.</summary>
    public ChooseFromZone ChooseFromBanishedOf(int side, Func<CardInfo, bool> filter, int min, int max,
        Func<CardInfo, int> cpuPrefers) => new(side, side, CardZone.Banished, filter, min, max, cpuPrefers);

    /// <summary>Let this card's owner pick a monster; <paramref name="cpuPrefers"/> ranks options for the CPU.</summary>
    /// <summary>This Spell/Trap stays on the field, linked to the monster like an Equip Card.</summary>
    public EquipSelf EquipSelfTo(FieldMonster monster) => new(monster);
    public MoveEquipment MoveEquipment(FieldSpellTrap equip, FieldMonster monster) => new(equip, monster);

    public ChooseMonster ChooseMonster(Func<FieldMonster, bool> filter, Func<FieldMonster, int> cpuPrefers) =>
        new(Owner, filter, cpuPrefers);

    /// <summary>Whether this card has already been paid into the Graveyard (a chain link
    /// resolves from the field and is sent there afterwards).</summary>
    public bool SelfInGraveyard { get; init; } = true;

    /// <summary>Copies of this card in the owner's Graveyard other than this one.</summary>
    public int AdditionalCopiesInGraveyard() =>
        Math.Max(0, Board.GraveyardOf(Owner).Count(card => card.Id == Self.Id) - (SelfInGraveyard ? 1 : 0));
    public EffectStep SkipNextDrawPhase(int side) => new SkipNextDrawPhase(side);
    public EffectStep SkipNextTurn(int side) => new SkipNextTurn(side);
    public EffectStep SummonTokens(ushort token, int? count = null, bool defense = true) =>
        new SummonTokens(Owner, token, count, defense);
    public EffectStep LockSummonsThisTurn() => new LockSummonsThisTurn(Owner);
    public EffectStep LockSpellTrapsUntilNextDrawPhase() => new LockSpellTrapsUntilNextDrawPhase(Owner);
    public EffectStep PutInDeck(ZoneCard card, bool onTop) => new PutInDeck(card, onTop);

    /// <summary>The owner Normal, Flip or Special Summoned a monster this turn.</summary>
    public bool SummonedThisTurn => Board.SummonedThisTurn[Owner];

    /// <summary>The owner may offer monsters as Tributes now.</summary>
    public bool CanTribute => !Board.TributesForbidden[Owner];

    /// <summary>The owner may Special Summon now (no summon lock applies to them).</summary>
    public bool CanSpecialSummon => !Board.SummonsLocked[Owner];
    public EffectStep SkipNextStandbyPhase(int side) => new SkipNextStandbyPhase(side);
    public EffectStep SkipBattlePhase() => new SkipBattlePhase(Owner);
    public EffectStep ReverseStatChangesThisTurn() => new ReverseStatChangesThisTurn(Owner);
    public EffectStep NegateCardsThisTurn(NegatedCardKind kind) => new NegateCardsThisTurn(Owner, kind);
    public EffectStep EndBattlePhase() => new EndBattlePhase(Owner);
    public EffectStep LockPositionsThroughNextTurn(int side) => new LockPositionsThroughNextTurn(side);
    public EffectStep PreventBattleDamageThisTurn() => new PreventBattleDamageThisTurn(Owner);

    /// <summary>For <see cref="CardBehavior.OnArrivedInGraveyard"/>: the event of this arrival (discard, the side whose effect did it).</summary>
    public DuelEventView? Arrival { get; init; }
    public EffectStep AdvanceEquipStandby(FieldSpellTrap equip) => new AdvanceEquipStandby(equip);
    public RollDie RollDie() => new(Owner);

    /// <summary>This card's owner calls a coin toss; see <see cref="CallCoinToss.CalledRight"/>.</summary>
    public CallCoinToss CallCoinToss() => new(Owner);

    /// <summary>Toss coins without a call; see <see cref="TossCoins.Heads"/>.</summary>
    public TossCoins TossCoins(int count) => new(Owner, count);
    public EffectStep ChangePosition(FieldMonster monster) => new ChangePosition(monster);
    public EffectStep TakeControlUntilEndOfTurn(FieldMonster monster) => new TakeControlUntilEndOfTurn(monster, Owner);
    public EffectStep GiveControl(FieldMonster monster, int side) => new GiveControl(monster, side);
    public EffectStep DestroyAtEndOfTurn(FieldMonster monster) => new DestroyAtEndOfTurn(monster);
    public EffectStep DestroyAtEndOfTurnAfter(FieldMonster monster, int turnsLater) =>
        new DestroyAtEndOfTurn(monster) { TurnsLater = turnsLater };
    public EffectStep BarAttackNextTurn(FieldMonster monster) => new BarAttackNextTurn(monster);
    public EffectStep AddCounter(FieldMonster monster) => new AddCounter(monster);
    /// <summary>ATK/DEF change that lasts through the End Phase of the next turn ("until the end of your opponent's next turn").</summary>
    public EffectStep ChangeStatsThroughNextTurn(FieldMonster monster, int attack, int defense = 0) =>
        new ChangeStats(monster, attack, defense, UntilEndOfTurn: false) { UntilEndOfOpponentNextTurn = true };
    public EffectStep ChangeStats(FieldMonster monster, int attack, int defense = 0, bool untilEndOfTurn = true) =>
        new ChangeStats(monster, attack, defense, untilEndOfTurn);
}
