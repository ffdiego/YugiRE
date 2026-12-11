namespace Joey.Cards;

/// <summary>
/// One action a card asks the duel to perform. Card code never changes the
/// duel directly: the engine runs each step as queued commands, in order.
/// </summary>
public abstract record EffectStep
{
    /// <summary>
    /// Performed when the card is activated, before anyone may chain to it (a target,
    /// a cost); see <see cref="EffectStepTiming.OnActivation"/>. Only the leading steps
    /// of an activated card count; every other step is performed when its link resolves.
    /// </summary>
    public bool AtActivation { get; internal set; }
}

public static class EffectStepTiming
{
    /// <summary>
    /// Mark a step to happen on activation, before the chain question: a target picked
    /// on the field or in a Graveyard, or a cost. The marked steps must come first.
    /// </summary>
    public static T OnActivation<T>(this T step) where T : EffectStep
    {
        step.AtActivation = true;
        return step;
    }
}


/// <summary>A player draws cards, one command per card.</summary>
public sealed record Draw(int Side, int Count) : EffectStep;

/// <summary>A player gains Life Points.</summary>
public sealed record GainLifePoints(int Side, int Amount) : EffectStep;

/// <summary>A player takes direct damage.</summary>
public sealed record Damage(int Side, int Amount) : EffectStep
{
    /// <summary>The original writes no Life Points row for this damage.</summary>
    public bool Unlogged { get; init; }
}

/// <summary>
/// The chooser picks one monster on the field matching <see cref="Filter"/>. The
/// duel pauses until the player (or CPU, by <see cref="CpuPreference"/>, highest
/// first) answers; then <see cref="Chosen"/> holds the pick. Null when nothing matched.
/// </summary>
public sealed record ChooseMonster(int Chooser, Func<FieldMonster, bool> Filter, Func<FieldMonster, int> CpuPreference)
    : EffectStep
{
    public FieldMonster? Chosen { get; internal set; }

    /// <summary>The chooser may pick nothing ("you can", "up to").</summary>
    public bool Optional { get; init; }

    /// <summary>A cost (Tribute) rather than a target: shielded monsters (<see cref="FieldMonster.Shielded"/>)
    /// may be chosen. The native candidate filters of targeted cards call 0056C510; Tribute costs do not.</summary>
    public bool IgnoresShield { get; init; }

    /// <summary>The card's own native text (dlg table), shown with OK before the field pick; none keeps the
    /// card's 00593440 target text, when it has one. <see cref="SilentPick"/>: the original shows no text.</summary>
    public string? Prompt { get; init; }

    /// <summary>A <see cref="Prompt"/> for a pick the original makes with no text and no window.</summary>
    public const string SilentPick = "";
}

/// <summary>Let <paramref name="Chooser"/> pick one Spell/Trap on the field (pauses); see <see cref="Chosen"/>.</summary>
public sealed record ChooseSpellTrap(int Chooser, Func<FieldSpellTrap, bool> Filter, Func<FieldSpellTrap, int> CpuPreference)
    : EffectStep
{
    public FieldSpellTrap? Chosen { get; internal set; }
    public bool Optional { get; init; }

    /// <summary>The card's own native text, shown with OK before the field pick.</summary>
    public string? Prompt { get; init; }
}

/// <summary>Destroy / return to its owner's hand a Spell or Trap on the field.</summary>
public sealed record DestroySpellTrap(FieldSpellTrap Card) : EffectStep
{
    /// <summary>The destroyed card is removed from play instead of going to the Graveyard.</summary>
    public bool Banish { get; init; }
}
public sealed record ReturnSpellTrapToHand(FieldSpellTrap Card) : EffectStep;

/// <summary>A card in a Deck or Graveyard, as card code sees it.</summary>
public sealed record ZoneCard(int Side, CardZone Zone, int Index, CardInfo Card);

/// <summary>
/// The chooser picks between <see cref="Min"/> and <see cref="Max"/> matching cards from a
/// player's Deck or Graveyard, in the shared selection window. The duel pauses until the
/// answer; then <see cref="Chosen"/> holds the picks (empty when fewer than Min matched).
/// </summary>
public sealed record ChooseFromZone(int Chooser, int Side, CardZone Zone, Func<CardInfo, bool> Filter,
    int Min, int Max, Func<CardInfo, int> CpuPreference) : EffectStep
{
    public IReadOnlyList<ZoneCard> Chosen { get; internal set; } = [];

    /// <summary>The card whose effect asks is not offered (e.g. it just arrived in the Graveyard).</summary>
    public bool ExcludeSource { get; init; }

    /// <summary>Only Graveyard cards destroyed in battle during this turn are offered.</summary>
    public bool OnlyDestroyedInBattleThisTurn { get; init; }

    /// <summary>Only Graveyard cards sent there this turn by a card effect of the owner's opponent are offered.</summary>
    public bool OnlySentByOpponentEffectThisTurn { get; init; }

    /// <summary>Only Graveyard cards that were sent there as Fusion Material for a Fusion Summon are offered (Supply).</summary>
    public bool OnlySentAsFusionMaterial { get; init; }

    /// <summary>Both Graveyards in one list: <see cref="Side"/>'s first, then the other (Monster Reborn,
    /// native 00599E30 case 0x3F0). Each pick's <see cref="ZoneCard.Side"/> says where it lies.</summary>
    public bool BothSides { get; init; }

    /// <summary>From the hand: the Deck's matching cards follow in the same list (Elegant Egotist, native 005846B0
    /// with 00599E30 case 0x13D). Each pick's <see cref="ZoneCard.Zone"/> says where it lies.</summary>
    public bool AlsoFromDeck { get; init; }

    /// <summary>The chooser also picks face-up Attack or face-down Defense; see <see cref="FaceDownDefense"/>.</summary>
    public bool OffersFaceDownDefense { get; init; }
    public bool FaceDownDefense { get; internal set; }

    /// <summary>The picks are discarded from the hand: the native discard window (005BCC70 kinds 1/2 →
    /// 005A90E0/005A91F0, type 8) presents the pick, not a list.</summary>
    public bool Discards { get; init; }

    /// <summary>The native text the human is shown with OK before picking (005BF800 without a window type).</summary>
    public string? Prompt { get; init; }

    /// <summary>Only these earlier picks are offered (Painful Choice: the opponent picks among the 5 shown cards).</summary>
    public IReadOnlyList<ZoneCard>? Among { get; init; }

    /// <summary>How many cards the CPU picks (null: <see cref="Max"/>), when the card decides the count itself.</summary>
    public int? CpuCount { get; init; }
}

/// <summary>The link below this card's own now targets <see cref="NewTarget"/> instead (Fairy's Hand Mirror),
/// when it is still one of that link's <see cref="ChainLinkView.OtherTargets"/>.</summary>
public sealed record RedirectPreviousLink(FieldMonster NewTarget) : EffectStep;

/// <summary>Move a card from a Deck or Graveyard to its owner's hand.</summary>
public sealed record AddToHand(ZoneCard Card) : EffectStep;

/// <summary>Move the first matching card of a side's Deck to its hand, without a selection window (native
/// 00576050). <see cref="Added"/> says whether one was there; <see cref="Remaining"/> counts the matching cards
/// still in that Deck afterwards.</summary>
public sealed record AddFirstFromDeck(int Side, Func<CardInfo, bool> Filter) : EffectStep
{
    public bool Added { get; internal set; }
    public int Remaining { get; internal set; }
}

/// <summary>Take a card from the other player's Graveyard into <paramref name="Borrower"/>'s hand for the rest of the turn (Graverobber).
/// It keeps its owner: it goes back to that Graveyard when used, or at the end of the turn.</summary>
public sealed record BorrowSpell(ZoneCard Card, int Borrower) : EffectStep;

/// <summary>Remove a card from play (banish) from a Deck, hand or Graveyard.</summary>
public sealed record Banish(ZoneCard Card) : EffectStep;

/// <summary>Return a card removed from play to its owner's Graveyard (Miracle Dig).</summary>
public sealed record ReturnBanishedToGraveyard(ZoneCard Card) : EffectStep;

/// <summary>
/// Special Summon a monster from a Deck or Graveyard to the first free zone of <see cref="ToSide"/>
/// (default: the side it is taken from).
/// </summary>
public sealed record SpecialSummon(ZoneCard Card, bool FaceDownDefense = false) : EffectStep
{
    /// <summary>The summoning player picks Attack or Defense (native 005ADB10 → window 0xF7, CPU 005AE270).</summary>
    public bool AsksPosition { get; init; }
    /// <summary>With <see cref="AsksPosition"/>: the Defense option is face-down (Cyber Jar, Insect Imitation).</summary>
    public bool DefenseFaceDown { get; init; }
    public int? ToSide { get; init; }
    public bool FaceUpDefense { get; init; }
    /// <summary>Filled by the duel once the monster is on the field; null when the summon did not happen.</summary>
    public FieldMonster? Summoned { get; set; }
}

/// <summary>
/// The activating Spell/Trap stays on the field linked to <see cref="Monster"/> like an Equip Card with
/// no stat change (Premature Burial, Call of the Haunted): it is destroyed when the monster leaves the
/// field, and its own leaving is seen by <see cref="CardBehavior.OnLeftField"/> with the monster in
/// <see cref="EffectContext.LinkedMonster"/>.
/// </summary>
public sealed record EquipSelf(FieldMonster Monster) : EffectStep;

/// <summary>
/// A card in a Graveyard is treated as an Equip Card: it goes face-up to a free Spell &amp; Trap Zone of
/// <see cref="Controller"/>, linked to the face-up <see cref="Monster"/> (Beast of Gilfer). Its stat change comes
/// from <see cref="EquipmentEffects"/>; it leaves the field like any Equip Card (to its owner's Graveyard).
/// </summary>
public sealed record EquipFromGraveyard(ZoneCard Card, FieldMonster Monster, int Controller) : EffectStep;

/// <summary>A monster on the field is treated as an Equip Card on <see cref="Monster"/>, like <see cref="EquipFromGraveyard"/>
/// (Kiseitai, Blast Sphere); with no free Spell &amp; Trap Zone of <see cref="Controller"/> it is destroyed instead (native 00577840).</summary>
public sealed record EquipFromField(FieldMonster Card, FieldMonster Monster, int Controller) : EffectStep;

/// <summary>A face-up Equip Card already linked to a monster switches to <see cref="Monster"/>, which must be a correct
/// target for it (<see cref="BoardView.EquipFits"/>); the card stays in its zone (native 00574AC0).</summary>
public sealed record MoveEquipment(FieldSpellTrap Equip, FieldMonster Monster) : EffectStep;

/// <summary>Put every card of a player's Graveyard into that player's Deck, read when the step runs (shuffle with
/// <see cref="ShuffleDeck"/>; native command 0xD6).</summary>
public sealed record ReturnGraveyardToDeck(int Side) : EffectStep;

/// <summary>Shuffle a player's Deck.</summary>
public sealed record ShuffleDeck(int Side) : EffectStep;

/// <summary>Destroy a monster on the field (it goes to its owner's Graveyard).</summary>
public sealed record Destroy(FieldMonster Monster) : EffectStep
{
    /// <summary>The destroyed monster is removed from play instead of going to the Graveyard.</summary>
    public bool Banish { get; init; }
}

/// <summary>Remove from play every matching card of both Decks (the opponent's first), then shuffle both.</summary>
public sealed record BanishFromDecks(int Side, Func<CardInfo, bool> Filter) : EffectStep;

/// <summary>Offer a monster on the field as a Tribute for an effect (a cost: mark it OnActivation).</summary>
public sealed record Tribute(FieldMonster Monster) : EffectStep;

/// <summary>Negate the activation of a chain link and destroy its card: the link does not resolve.</summary>
public sealed record NegateActivation(ChainLinkView Link) : EffectStep;

/// <summary>Discard a card from the hand to the Graveyard.</summary>
public sealed record Discard(ZoneCard Card) : EffectStep;

/// <summary>Send a picked card from a Deck to its owner's Graveyard (not a discard).</summary>
public sealed record SendFromDeckToGraveyard(ZoneCard Card) : EffectStep;

/// <summary>Turn a face-down monster face-up in Attack Position; its FLIP effect is activated
/// immediately only when <paramref name="ActivateFlip"/> is set.</summary>
public sealed record FlipFaceUpAttack(FieldMonster Monster, bool ActivateFlip = false) : EffectStep
{
    /// <summary>The monster must keep this position for the rest of the turn.</summary>
    public bool LocksForTurn { get; init; }
}

/// <summary>Turn a face-down monster face-up in its current position; its FLIP effect is activated immediately
/// only when <paramref name="ActivateFlip"/> is set (Swords of Revealing Light).</summary>
public sealed record RevealFaceUp(FieldMonster Monster, bool ActivateFlip = false) : EffectStep;

/// <summary>Hold the duel while a monster is shown to the players (native opcode 0x75 then a wait).</summary>
public sealed record ShowMonster(FieldMonster Monster) : EffectStep;

/// <summary>Turn a face-up monster face-down in its current position.</summary>
public sealed record TurnFaceDown(FieldMonster Monster) : EffectStep;

/// <summary>Send every matching card in a player's hand and Deck to the Graveyard, then shuffle that Deck.</summary>
public sealed record DestroyInHandAndDeck(int Side, Func<CardInfo, bool> Filter) : EffectStep;

/// <summary>A player skips the Draw Phase of their next turn.</summary>
public sealed record SkipNextDrawPhase(int Side) : EffectStep;

/// <summary>A player skips their next turn: the opponent takes the following turn too (Gamble).</summary>
public sealed record SkipNextTurn(int Side) : EffectStep;

/// <summary>Special Summon token monsters (a DAT token card) to <paramref name="Side"/>'s free Monster
/// Zones, one command each: <paramref name="Count"/> of them, or one per free zone when null.</summary>
public sealed record SummonTokens(int Side, ushort Token, int? Count = null, bool Defense = true) : EffectStep;

/// <summary><paramref name="Side"/> cannot Normal Summon, Set, Flip Summon or Special Summon for the rest of the turn.</summary>
public sealed record LockSummonsThisTurn(int Side) : EffectStep;
/// <summary>Neither player can Set or activate Spell/Trap Cards until <paramref name="Side"/>'s next Draw Phase (Cold Wave).</summary>
public sealed record LockSpellTrapsUntilNextDrawPhase(int Side) : EffectStep;
/// <summary>A player skips the Standby Phase of their next turn (no Standby effects resolve).</summary>
public sealed record SkipNextStandbyPhase(int Side) : EffectStep;
/// <summary><paramref name="Side"/> skips the Battle Phase of the current turn (Makiu): when it is that
/// side's Main Phase 1, the Battle Phase can no longer be entered.</summary>
public sealed record SkipBattlePhase(int Side) : EffectStep;
/// <summary>For the rest of the turn every ATK/DEF increase and decrease applies reversed (Reverse Trap, native flag 0x100000
/// read by the stat calculation 0056DD30).</summary>
public sealed record ReverseStatChangesThisTurn(int Side) : EffectStep;

/// <summary>A kind of Spell/Trap whose effects a card negates for a turn (native P171 flags 0x15-0x18).</summary>
public enum NegatedCardKind { EquipCards, FieldSpells, ContinuousSpells, ContinuousTraps }

/// <summary>Until the end of the turn the effects of every card of <paramref name="Kind"/> on the field are negated
/// (Armored Glass, World Suppression, Mystic Probe, Metal Detector).</summary>
public sealed record NegateCardsThisTurn(int Side, NegatedCardKind Kind) : EffectStep;
/// <summary>The current Battle Phase ends now (The Unhappy Maiden, native opcode 0x37); nothing happens outside it.</summary>
public sealed record EndBattlePhase(int Side) : EffectStep;
/// <summary><paramref name="Side"/> cannot change its monsters' battle positions through its next turn
/// (Mesmeric Control, native 00579790 flags |3).</summary>
public sealed record LockPositionsThroughNextTurn(int Side) : EffectStep;
/// <summary><paramref name="Side"/> takes no Battle Damage for the rest of the turn (Waboku, native flag 0x16 via 00579930).</summary>
public sealed record PreventBattleDamageThisTurn(int Side) : EffectStep;
/// <summary>One more Standby Phase has passed for the monster this Equip Card is linked to; the card's
/// <c>AttackPerStandby</c> (EquipmentEffects) applies once more. The count lives on the link, so it ends with it.</summary>
public sealed record AdvanceEquipStandby(FieldSpellTrap Equip) : EffectStep;

/// <summary>
/// Roll one six-sided die over the source's zone (the native dice bank). The die lands
/// before any later step runs; then <see cref="Face"/> holds the result (1-6).
/// </summary>
public sealed record RollDie(int Side) : EffectStep
{
    public int Face { get; internal set; }
}

/// <summary>Pick one of <paramref name="Count"/> options at random (no animation); <see cref="Index"/> is 0-based.</summary>
public sealed record PickAtRandom(int Count) : EffectStep
{
    public int Index { get; internal set; }
}

/// <summary>
/// <paramref name="Side"/> calls Heads or Tails (pauses; native dlg 0x38), then one coin is tossed
/// over the source's zone (native coin bank 0xE0). After it lands, <see cref="CalledRight"/> holds
/// whether the call was right.
/// </summary>
public sealed record CallCoinToss(int Side) : EffectStep
{
    public bool CalledRight { get; internal set; }
}

/// <summary>Toss <paramref name="Count"/> coins with no call over the source's zone (native coin bank 0xE1 for 3,
/// as Barrel Dragon 005871A0); <see cref="Heads"/> is how many landed heads.</summary>
public sealed record TossCoins(int Side, int Count) : EffectStep
{
    public int Heads { get; internal set; }
}

/// <summary>
/// Ask <paramref name="Side"/> whether to pay <paramref name="Amount"/> Life Points (pauses).
/// Not offered when the payment would leave them at 0 or less; see <see cref="Accepted"/>.
/// </summary>
public sealed record OfferToPayLifePoints(int Side, int Amount) : EffectStep
{
    public bool Accepted { get; internal set; }
}

/// <summary>Special Summon this card from the Graveyard in face-up Defense at its owner's next Standby Phase.</summary>
public sealed record ReviveAtNextStandby(int Side) : EffectStep
{
    /// <summary>Life Points paid when the revival happens (the Standby Phase), not when it is declared (Revival Jam, chainlink 377-416).</summary>
    public int Cost { get; init; }
}

/// <summary>Ask <paramref name="Side"/> "Activate the effect of [card]?" (pauses); see <see cref="Accepted"/>.</summary>
/// <summary>Show <see cref="Side"/> a card's native text with OK (005BF800 without a window type), then go on.</summary>
public sealed record Announce(int Side, string Text) : EffectStep;

public sealed record Confirm(int Side) : EffectStep
{
    public bool Accepted { get; internal set; }

    /// <summary>The native question, when it is not "Activate the effect of [card]?" (dlg 0xFA).</summary>
    public string? Question { get; init; }

    /// <summary>The CPU's answer (the native CPU often skips an optional part).</summary>
    public bool CpuAccepts { get; init; } = true;
}

/// <summary>
/// <see cref="Chooser"/> picks one of <see cref="Count"/> options listed on the last lines of <see cref="Text"/> (the native
/// window type 3, 0043FD20: one button per option line, no cancel). <see cref="Chosen"/> is the 0-based option; the CPU takes
/// <see cref="CpuOption"/>.
/// </summary>
public sealed record ChooseOption(int Chooser, string Text, int Count) : EffectStep
{
    public int CpuOption { get; init; }

    /// <summary>The option the window's cancel (right button) gives; null: no cancel (native default answer -1).</summary>
    public int? CancelOption { get; init; }

    /// <summary>Keep the choice on the source card while it stays on the field (<see cref="EquipmentEffect.AttackOrDefense"/>).</summary>
    public bool Remember { get; init; }
    public int Chosen { get; internal set; }
}

/// <summary>Set a Spell/Trap from its owner's hand on their field (by an effect, in any phase).</summary>
public sealed record SetFromHand(ZoneCard Card) : EffectStep;

/// <summary>Return a monster on the field to its owner's hand.</summary>
public sealed record ReturnToHand(FieldMonster Monster) : EffectStep;

/// <summary>Discard a player's whole hand.</summary>
public sealed record DiscardHand(int Side) : EffectStep;

/// <summary>Return a player's whole hand to the bottom of their Deck, one card at a time (Monster Recovery);
/// <see cref="Count"/> is how many cards it held.</summary>
public sealed record ReturnHandToDeck(int Side) : EffectStep
{
    public int Count { get; internal set; }
}

/// <summary>Send the top <paramref name="Count"/> cards of a Deck to the Graveyard.</summary>
public sealed record MillDeck(int Side, int Count) : EffectStep;

/// <summary>Remove from play the top cards of a Deck / random cards from a hand.</summary>
public sealed record BanishTopOfDeck(int Side, int Count) : EffectStep;
public sealed record BanishRandomFromHand(int Side, int Count) : EffectStep;
/// <summary>Discard <paramref name="Count"/> cards picked at random from <paramref name="Side"/>'s hand.</summary>
public sealed record DiscardRandomFromHand(int Side, int Count) : EffectStep;

/// <summary>Take 1 random card from a player's hand, keep it face-down outside the field, and return it to that hand in
/// the Standby Phase of that player's <paramref name="ReturnOnTurn"/>-th turn (counting the current one when it is theirs).</summary>
public sealed record SetAsideRandomFromHand(int Side, int ReturnOnTurn) : EffectStep;
/// <summary>Put a card from a hand on its owner's Deck (shuffle with <see cref="ShuffleDeck"/>).</summary>
public sealed record ReturnHandCardToDeck(ZoneCard Card) : EffectStep;

/// <summary>Put a Graveyard card on the top or at the bottom of its owner's Deck, without shuffling.</summary>
public sealed record PutInDeck(ZoneCard Card, bool OnTop) : EffectStep;

/// <summary>Draw cards, then discard those of them that match (all players see them).</summary>
public sealed record DrawAndDiscard(int Side, int Count, Func<CardInfo, bool> DiscardIf) : EffectStep;

/// <summary>Return a monster on the field to its owner's Deck. <see cref="Owner"/> and
/// <see cref="ToMainDeck"/> are known as soon as the step is yielded.</summary>
public sealed record ReturnToDeck(FieldMonster Monster) : EffectStep
{
    /// <summary>Put it in the other player's Deck instead (Parasite Paracide).</summary>
    public bool ToOpponentDeck { get; init; }
    public int Owner { get; internal set; }
    public bool ToMainDeck { get; internal set; }
}

/// <summary>
/// Pick up cards from the top of a Deck until <paramref name="Monsters"/> monsters were found
/// (or the Deck ends). Those matching <paramref name="SummonIf"/> are Special Summoned in
/// face-down Defense while zones remain; every other picked card goes to the Graveyard.
/// </summary>
public sealed record ExcavateUntilMonsters(int Side, int Monsters, Func<CardInfo, bool> SummonIf) : EffectStep;

/// <summary>The first <paramref name="Count"/> empty Monster Card Zones of a side, in the order the game fills them for
/// summons, cannot be used while the source stays face-up (Ground Collapse). Nobody picks them.</summary>
public sealed record BlockFreeMonsterZones(int Side, int Count) : EffectStep;

/// <summary>The given Monster Card Zones cannot be used while the source card stays face-up on the field.</summary>
/// <summary>Special Summon the first card with <paramref name="ResourceId"/> from a Deck to the first free zone (no selection
/// window). With <paramref name="ProbeOnly"/> nothing moves: <see cref="Available"/> says whether a copy and a free zone exist
/// now (Giant Germ, Nimble Momonga).</summary>
public sealed record SummonSameNameFromDeck(int Side, ushort ResourceId, bool FaceDownDefense) : EffectStep
{
    public bool ProbeOnly { get; init; }
    public bool Available { get; internal set; }
    public bool Summoned { get; internal set; }
}

/// <summary>Destroy (send to the Graveyard) every monster in a hand whose ATK is at least <paramref name="MinAttack"/> (Crush Card).</summary>
public sealed record DestroyHandMonsters(int Side, int MinAttack) : EffectStep;

/// <summary>For that player's next <paramref name="Turns"/> turns, every card drawn is checked and a monster with ATK of at least
/// <paramref name="MinAttack"/> is destroyed; the hand is shuffled after each check (Crush Card).</summary>
public sealed record WatchDraws(int Side, int Turns, int MinAttack) : EffectStep;

/// <summary>The chooser picks a Monster Type for the source card (DNA Surgery); its <see cref="FieldRule.TreatMonstersAsType"/> uses it.
/// Until the App has a Type menu the duel picks one unless a chooser was installed (<c>Duel.UseTypeChooser</c>).</summary>
public sealed record ChooseFieldMonsterType(int Chooser) : EffectStep;

/// <summary>Shuffle the zones of a player's face-down monsters (native 0xAE); nothing happens with fewer than two.</summary>
public sealed record ShuffleFaceDownMonsters(int Side) : EffectStep;

/// <summary>Shuffle a player's hand (native 0xC6): the opponent cannot track positions.</summary>
public sealed record ShuffleHand(int Side) : EffectStep;

/// <summary>Pick up (not Draw) the top card of a Deck: no draw event. A card for which <paramref name="SummonIf"/> holds,
/// with a free monster zone, is left on the Deck for the effect to Special Summon (<see cref="Candidate"/>); any other
/// goes to the hand (native 0x61 record, no Solemn Wishes). Cyber Jar.</summary>
public sealed record PickUpTopCard(int Side, Func<CardInfo, bool> SummonIf) : EffectStep
{
    /// <summary>Set by the duel: the picked card still on top of the Deck, to be summoned; null when it went to the hand.</summary>
    public ZoneCard? Candidate { get; set; }
}

/// <summary>The target cannot attack while the source stays on the field (or face-up).</summary>
public sealed record PreventAttack(FieldMonster Target, bool WhileSourceFaceUp) : EffectStep;

/// <summary>
/// Link the monster to the source card: its ATK is halved, after every other change, while
/// the source stays face-up on the field (native link type 6 counted by 0056D740/0056DD30).
/// </summary>
public sealed record HalveAttack(FieldMonster Target) : EffectStep;

/// <summary>Damage to both players at once; the duel result is checked after both (a draw if both reach 0).</summary>
public sealed record SimultaneousDamage(int FirstSide, int FirstAmount, int SecondSide, int SecondAmount) : EffectStep;

/// <summary>Lose Life Points (a cost or a penalty, not damage).</summary>
public sealed record LoseLifePoints(int Side, int Amount) : EffectStep;

/// <summary>Change a monster's ATK/DEF, until the end of the turn or while it stays on the field.</summary>
public sealed record ChangeStats(FieldMonster Monster, int Attack, int Defense, bool UntilEndOfTurn) : EffectStep
{
    /// <summary>Lasts through the End Phase of the next turn (the opponent's, when used in the owner's turn);
    /// <see cref="UntilEndOfTurn"/> must be false.</summary>
    public bool UntilEndOfOpponentNextTurn { get; init; }
}

/// <summary>Switch a face-up monster between Attack and Defense Position.</summary>
public sealed record ChangePosition(FieldMonster Monster) : EffectStep
{
    /// <summary>The monster must keep this position for the rest of the turn.</summary>
    public bool LocksForTurn { get; init; }
}

/// <summary>Move a monster to the first free Monster Zone of <paramref name="Side"/>; it returns
/// to its previous controller at the end of this turn.</summary>
public sealed record TakeControlUntilEndOfTurn(FieldMonster Monster, int Side) : EffectStep;

/// <summary>Move a monster to the first free Monster Zone of <paramref name="Side"/> for good.</summary>
public sealed record GiveControl(FieldMonster Monster, int Side) : EffectStep;

/// <summary>The monster is destroyed in the End Phase of this turn, if it is still on the field.</summary>
public sealed record DestroyAtEndOfTurn(FieldMonster Monster) : EffectStep
{
    /// <summary>The End Phase this many turns after the current one (0: this turn's).</summary>
    public int TurnsLater { get; init; }
}
/// <summary>The monster cannot attack during its controller's next turn (Electric Lizard).</summary>
public sealed record BarAttackNextTurn(FieldMonster Monster) : EffectStep;
/// <summary>Add one counter to the monster; its counters are lost when it leaves the field.</summary>
public sealed record AddCounter(FieldMonster Monster) : EffectStep;

/// <summary>Negate the attack being declared (it does not resolve); optionally end the Battle Phase.</summary>
/// <summary>The attack being answered now aims at <paramref name="Target"/> instead (Shift, Magic-Arm Shield).
/// Only in an attack response; the battle is then calculated against the new target.</summary>
public sealed record RedirectAttack(FieldMonster Target) : EffectStep;

/// <summary>The attack being answered is made by <paramref name="NewAttacker"/> instead, against the same target (Dark Spirit of
/// the Silent): the first attacker's attack ends and the new one counts as having attacked. Only in an attack response.</summary>
public sealed record ReplaceAttacker(FieldMonster NewAttacker) : EffectStep;

/// <summary>Remove the monster from play until its controller's next Standby Phase, keeping its Monster Card Zone in use;
/// it then returns to that zone in the same position (Dimensionhole).</summary>
public sealed record BanishUntilNextStandby(FieldMonster Monster) : EffectStep;

/// <summary>Link the resolving face-up Spell/Trap to another face-up Spell/Trap (Mask of Dispel): the linked card is
/// <see cref="EffectContext.LinkedSpellTrap"/> afterwards, and the source is destroyed when it leaves the field.</summary>
public sealed record LinkSelfToSpellTrap(FieldSpellTrap Target) : EffectStep;

/// <summary>For the rest of the turn, <paramref name="Side"/> may offer this opponent's monster as one Tribute for a
/// Normal Summon or Set (Soul Exchange).</summary>
public sealed record AllowTributeOf(int Side, FieldMonster Monster) : EffectStep;

/// <summary>A Spell about to act on the one monster it designated: if that monster is a face-down card that cancels
/// such Spells (<see cref="CardBehavior.CancelsDesignatingSpells"/>), it turns face-up in Defense Position and
/// <see cref="Cancelled"/> is set; the Spell then does nothing more.</summary>
public sealed record SpellShield(FieldMonster Monster) : EffectStep
{
    public bool Cancelled { get; internal set; }
}

public sealed record NegateCurrentAttack(bool EndBattlePhase = false) : EffectStep;
