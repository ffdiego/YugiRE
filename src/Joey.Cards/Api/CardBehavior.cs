namespace Joey.Cards;

/// <summary>
/// Base of every card. Hooks return the steps of the card's effect, in the
/// order of its text; the default is no effect. Override only what the card does.
/// </summary>
public abstract class CardBehavior
{
    /// <summary>This card was just sent to its owner's Graveyard.</summary>
    public virtual IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx) => [];

    /// <summary>This card just reached its owner's Graveyard from anywhere (field, hand or Deck); runs after
    /// <see cref="OnSentToGraveyard"/> for a monster leaving the field.</summary>
    public virtual IEnumerable<EffectStep> OnArrivedInGraveyard(EffectContext ctx) => [];

    /// <summary>A Normal Spell/Trap (DAT subtype) whose text keeps it on the field after it resolves
    /// (Nightmare's Steelcage); its own hooks then end it. Continuous cards stay without this.</summary>
    public virtual bool StaysFaceUpAfterResolving => false;
    /// <summary>After resolving, the card returns to its owner's Deck and the Deck is shuffled instead of going to the Graveyard (Bait Doll).</summary>
    public virtual bool ShufflesIntoDeckAfterResolving => false;

    /// <summary>Whether the card may be activated now (its own condition, not timing).</summary>
    public virtual bool CanActivate(EffectContext ctx) => false;

    /// <summary>Steps performed after the card is activated and paid for.</summary>
    public virtual IEnumerable<EffectStep> OnActivate(EffectContext ctx) => [];

    /// <summary>CPU hint: is activating this card worth it now? (Only asked when <see cref="CanActivate"/>.)</summary>
    public virtual bool CpuWantsToActivate(EffectContext ctx) => true;

    /// <summary>
    /// A Standby Phase begins (either player's: see <c>ctx.Board.ActivePlayer</c>) while this card
    /// is face-up on the field. A Continuous Spell/Trap (DAT subtype) stays face-up after it resolves.
    /// </summary>
    public virtual IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx) => [];

    /// <summary>This card was just drawn (<see cref="EffectContext.Owner"/> is the player who drew it): an effect that happens at once
    /// (Parasite Paracide).</summary>
    public virtual IEnumerable<EffectStep> OnDrawn(EffectContext ctx) => [];

    /// <summary>
    /// An End Phase begins (either player's: see <c>ctx.Board.ActivePlayer</c>) while this card is
    /// face-up on the field; it acts before the rest of the turn end.
    /// </summary>
    public virtual IEnumerable<EffectStep> OnEndPhase(EffectContext ctx) => [];

    /// <summary>While this card is face-up on the field (a Trap only while Traps are not negated),
    /// <paramref name="attacker"/> cannot attack.</summary>
    public virtual bool PreventsAttack(EffectContext ctx, FieldMonster attacker) => false;

    /// <summary>While this card is face-up on the field, an attack by <paramref name="attacker"/> must target the
    /// returned monster (Ring of Magnetism); null leaves the attacker free.</summary>
    public virtual FieldMonster? ForcedAttackTarget(EffectContext ctx, FieldMonster attacker) => null;

    /// <summary>While this card is face-up on the field, the battle position of the face-up <paramref name="monster"/>
    /// cannot be changed by its controller (Dragon Capture Jar, native 0056B5A0); effects may still change it.</summary>
    public virtual bool HoldsPosition(EffectContext ctx, FieldMonster monster) => false;

    /// <summary>While this card is face-up on the field, a monster just Flip Summoned for which this is true is
    /// destroyed at once: its FLIP effect is not activated and the summon gets no response window (Goblin Fan, native
    /// Flip Summon procedure 005AC990).</summary>
    public virtual bool DestroysFlipSummoned(EffectContext ctx, FieldMonster monster) => false;

    /// <summary>While this monster is face-down and its effects are not negated, a Spell that designates it alone
    /// (<see cref="EffectContext.SpellShield"/>) is cancelled and it turns face-up in Defense Position without a FLIP
    /// effect (Big Shield Gardna, native 00583510).</summary>
    public virtual bool CancelsDesignatingSpells => false;

    /// <summary>
    /// While this card is face-up on the field, each opponent's monster that declares an attack
    /// is linked to it as by <see cref="HalveAttack"/> (Mirror Wall, native 0058D860).
    /// </summary>
    public virtual bool HalvesOpponentAttackers => false;

    /// <summary>
    /// Life Points paid to declare an attack: a monster's for its own attacks (Dark Elf), a face-up
    /// Spell/Trap's for every attacker (Toll). A monster attacks only while the total is below its
    /// controller's LP (native gate 0056B7D0).
    /// </summary>
    public virtual int AttackLifePointCost(EffectContext ctx, FieldMonster attacker) => 0;

    /// <summary>Cards the attacker's controller must send from the top of their Deck to the Graveyard to attack
    /// (Gravekeeper's Servant); like the Life Point cost, paid before the declaration.</summary>
    public virtual int AttackDeckCost(EffectContext ctx, FieldMonster attacker) => 0;

    /// <summary>
    /// This monster attacks only after its controller Tributes another of their monsters
    /// (Insect Queen, Panther Warrior; native gate 0056B7D0/0056A290).
    /// </summary>
    public virtual bool TributesToAttack => false;

    /// <summary>An event happened while this card is face-up on the field (a mandatory continuous trigger).</summary>
    public virtual IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e) => [];

    /// <summary>
    /// Rules this card imposes on the field while it is face-up (Jinzo: Traps cannot be activated and
    /// their effects are negated). They are derived from the board, so they end with the card.
    /// </summary>
    public virtual IReadOnlyList<FieldRuleEffect> FieldRules => [];

    /// <summary>
    /// While this card is face-up on the field (owned by <paramref name="owner"/>), the ATK/DEF it adds
    /// to the face-up <paramref name="monster"/>. <paramref name="monsters"/> lists every monster on the
    /// field; <paramref name="self"/> is this card when it is a monster. Recalculated on demand: the bonus
    /// ends as soon as its condition does.
    /// </summary>
    public virtual (int Attack, int Defense) StatBonus(int owner, IReadOnlyList<StatTarget> monsters, StatTarget monster,
        StatTarget? self) => default;

    /// <summary>An Equip Card's battle rider: ATK the equipped monster gains while it attacks a monster whose
    /// current ATK is <paramref name="targetAttack"/>, during that damage calculation (Metalmorph).</summary>
    public virtual int EquippedAttackerBonus(int targetAttack) => 0;

    /// <summary>This Equip Spell was just activated and linked to <paramref name="target"/>: its own steps right after the
    /// target (the rest of the native target_preparation, e.g. 7 Completed's ATK/DEF window). Not a chain link.</summary>
    public virtual IEnumerable<EffectStep> OnEquipActivated(EffectContext ctx, FieldMonster target) => [];

    /// <summary>While this card is face-up, its controller takes no Battle Damage (Tornado Wall with Umi; the native
    /// battle damage calculation 005B8210 zeroes it like Waboku's flag).</summary>
    public virtual bool PreventsBattleDamageToController(EffectContext ctx) => false;

    /// <summary>An Equip Spell's battle rider: the monster that battles the equipped monster is destroyed
    /// at the end of that Battle Phase when this is true for it (Sword of Dragon's Soul). Damage is
    /// calculated normally.</summary>
    public virtual bool DestroysBattleOpponentAtBattlePhaseEnd(CardInfo opponent) => false;

    /// <summary>Its owner's Standby Phase begins while this card is in their Graveyard (<paramref name="self"/>).</summary>
    public virtual IEnumerable<EffectStep> OnStandbyPhaseInGraveyard(EffectContext ctx, ZoneCard self) => [];

    /// <summary>This face-up Spell/Trap left the field (destroyed, returned or removed); <c>ctx.Owner</c>
    /// is the player who controlled it.</summary>
    public virtual IEnumerable<EffectStep> OnLeftField(EffectContext ctx) => [];
}

/// <summary>
/// A Normal Spell: activated from the hand, or after being Set, in its owner's Main Phase.
/// It goes to the Graveyard and its steps run.
/// </summary>
public abstract class SpellCard : CardBehavior
{
    public override bool CanActivate(EffectContext ctx) => true;

    /// <summary>While face-up on the field (an Equip Spell), its effect can be activated again in its owner's Main
    /// Phase (Magical Labyrinth), checked by <see cref="CardBehavior.CanActivate"/>.</summary>
    /// <summary>A Spell on the native list of cards that target exactly 1 monster (00567C90, Equip Spells via 00567B00):
    /// Fairy's Hand Mirror may switch its target. Equip Spells count without it.</summary>
    public virtual bool TargetsOneMonster => false;

    public virtual bool ActivatesAgainWhileFaceUp => false;
}

/// <summary>A monster without an effect, and the base of effect monsters.</summary>
public class MonsterCard : CardBehavior
{
    /// <summary>"This card cannot attack a player directly." (It then attacks only monsters.)</summary>
    public virtual bool CannotAttackDirectly => false;

    /// <summary>From the hand, the owner may discard this card to take no battle damage from one battle (Kuriboh).</summary>
    public virtual bool CancelsBattleDamageFromHand => false;

    /// <summary>While this card attacks, the monster it attacked loses this much ATK in that battle (Rocket Warrior).</summary>
    public virtual int AttackedMonsterAttackReduction => 0;

    /// <summary>Its controller takes no battle damage from battles this card is in (Rocket Warrior).</summary>
    public virtual bool TakesNoBattleDamage => false;

    /// <summary>May attack directly even though this opposing monster is on the field.</summary>
    public virtual bool AttacksDirectlyPast(FieldMonster opponentMonster) => false;

    /// <summary>A token: it exists only on the field and vanishes when it leaves (DAT 1920-1923).</summary>
    public virtual bool IsToken => false;

    /// <summary>"This card cannot be summoned unless [card] is on the field": it is Special Summoned from
    /// the hand, with the Tributes its Level asks for, only while its controller has this card face-up
    /// in a Spell/Trap Zone (Toons and Toon World, native 005AAE00/00570B70). It never consumes the
    /// Normal Summon and cannot be Set.</summary>
    public virtual string? SummonedFromHandOnlyWith => null;

    /// <summary>It cannot attack in the turn it was summoned.</summary>
    public virtual bool CannotAttackTurnSummoned => false;

    /// <summary>It may attack while in face-up Defense Position; battle uses its ATK (Total Defense Shogun).</summary>
    public virtual bool AttacksFromDefense => false;

    /// <summary>A Normal or Flip Summon places it in face-up Defense Position (Total Defense Shogun).</summary>
    public virtual bool SummonedInDefense => false;

    /// <summary>It is Special Summoned from the hand by offering these own monsters as Tributes, one of each
    /// (Gate Guardian); the summon goes through the Tribute choice of a Normal Summon without using it.</summary>
    public virtual IReadOnlyList<ushort> SpecialSummonTributes => [];

    /// <summary>While this monster is face-up on either side, this hand monster of either player may be Special
    /// Summoned from the hand like a Toon, without using the Normal Summon (Ancient Lamp and La Jinn, summon
    /// procedure 005AAE00 with 005699C0).</summary>
    public virtual bool LetsSpecialSummonFromHand(CardInfo handMonster) => false;

    /// <summary>While face-up, Spell Cards do not affect it (The Legendary Fisherman with Umi, native 0056C460): Spells
    /// cannot choose it, and their steps on it do nothing. <paramref name="spellTraps"/> are the Spell/Trap and Field
    /// Spell Zones of both players.</summary>
    public virtual bool UnaffectedBySpells(IReadOnlyList<FieldSpellTrap> spellTraps) => false;

    /// <summary>While face-up, the opponent's monsters cannot attack it (The Legendary Fisherman with Umi, 0056BD80).</summary>
    public virtual bool CannotBeAttacked(IReadOnlyList<FieldSpellTrap> spellTraps) => false;

    /// <summary>Whether this field monster, one of <see cref="SpecialSummonTributes"/>, may be offered now
    /// (Larvae Moth: a Petit Moth equipped with Cocoon of Evolution long enough).</summary>
    public virtual bool AcceptsNamedTribute(BoardView board, FieldMonster tribute) => true;

    /// <summary>At the end of a Battle Phase in which this monster destroyed <paramref name="victim"/> in battle, while
    /// this monster is still face-up on the field and the victim is in its owner's Graveyard (Red-Moon Baby).</summary>
    public virtual IEnumerable<EffectStep> OnBattleVictimAtBattlePhaseEnd(EffectContext ctx, ZoneCard victim) => [];

    /// <summary>Steps this monster runs when it declares an attack, before the declaration goes on (Jirai Gumo's
    /// coin). They resolve with the attack costs; the attack continues while this monster stays on the field.</summary>
    public virtual IEnumerable<EffectStep> OnDeclaringAttack(EffectContext ctx) => [];

    /// <summary>It may attack this opposing monster (Toons must target a Toon when there is one).</summary>
    public virtual bool MayAttack(FieldMonster target, BoardView board) => true;

    /// <summary>It cannot be offered as a Tribute for a Tribute Summon (Sheep and Kuriboh Tokens).</summary>
    public virtual bool CannotBeTributedForSummon => false;

    /// <summary>After damage calculation of a battle it takes part in, both battlers are removed from play; a destroyed
    /// one instead of going to the Graveyard (Dimensional Warrior 0058CC00).</summary>
    public virtual bool BanishesBattlersAfterDamage => false;

    /// <summary>The monster may be Normal Summoned without Tributes right now (The Fiend Megacyber: the opponent has 2 or more
    /// monsters than you).</summary>
    public virtual bool SummonsWithoutTribute(EffectContext ctx) => false;

    /// <summary>The token this monster Special Summons in the End Phase after it destroys a monster in
    /// battle, while it stays face-up and its controller has a free zone (Insect Queen).</summary>
    public virtual ushort? EndPhaseTokenAfterBattleWin => null;

    /// <summary>Lasting ATK/DEF change of the monster that destroys this card in battle.</summary>
    public virtual (int Attack, int Defense) StatChangeForDestroyer => default;

    /// <summary>Lasting ATK/DEF change of this card each time it destroys a monster in battle.</summary>
    public virtual (int Attack, int Defense) StatChangeOnDestroying => default;
}

/// <summary>A monster whose text has an effect.</summary>
public abstract class EffectMonster : MonsterCard
{
    // An effect the player starts from this face-up monster in their Main Phase
    // (an ignition effect) uses CanActivate / OnActivate / CpuWantsToActivate.

    /// <summary>
    /// The effect has Spell Speed 2: it may be activated as a chain link, also in the
    /// opponent's turn, when CanActivate allows (native list in 0057E0C0).
    /// </summary>
    public virtual bool QuickEffect => false;

    /// <summary>The effect is activated from the hand in its controller's Main Phase, discarding this card as the
    /// cost (Thunder Dragon 0057F930); <see cref="CardBehavior.OnActivate"/> holds the effect.</summary>
    public virtual bool ActivatesFromHand => false;

    /// <summary>"Once per turn": the effect can be started only once per turn by this card.</summary>
    public virtual bool OncePerTurn => false;

    /// <summary>This card was just summoned (Normal, Flip or Special; see <c>e.SpecialSummon</c>).</summary>
    public virtual IEnumerable<EffectStep> OnSummoned(EffectContext ctx, DuelEventView e) => [];

    /// <summary>This card was changed from Attack Position to Defense Position.</summary>
    public virtual IEnumerable<EffectStep> OnChangedToDefense(EffectContext ctx) => [];

    /// <summary>This face-up monster was changed from Defense to Attack Position (Crass Clown).</summary>
    public virtual IEnumerable<EffectStep> OnChangedToAttack(EffectContext ctx) => [];

    /// <summary>This monster changed controller; <c>ctx.Owner</c> is the new controller (see <c>e.CardOwner</c>).</summary>
    public virtual IEnumerable<EffectStep> OnControlChanged(EffectContext ctx, DuelEventView e) => [];

    /// <summary>An Equip Card was just attached to this monster (<c>e.SpellTrap</c>).</summary>
    public virtual IEnumerable<EffectStep> OnEquipped(EffectContext ctx, DuelEventView e) => [];

    /// <summary>This monster was attacked and the battle damage has been applied (also when it was Set and just revealed):
    /// its effect on <see cref="EffectContext.BattleAttacker"/> runs before any battle removal. Not used when the attacker
    /// itself is destroyed by the battle.</summary>
    public virtual IEnumerable<EffectStep> OnAttacked(EffectContext ctx) => [];

    /// <summary>This face-down Defense Position monster is being attacked by <see cref="EffectContext.BattleAttacker"/>,
    /// before it is revealed. Returned steps replace the battle: no reveal and no damage calculation (native P190
    /// availability 00582140, Kiseitai and Blast Sphere). With none, the battle goes on.</summary>
    public virtual IEnumerable<EffectStep> OnAttackedFaceDown(EffectContext ctx) => [];

    /// <summary>This face-up monster's battle just inflicted battle damage to its controller's opponent
    /// (<c>e.Amount</c>; native 00578540 hands it to the monster's trigger).</summary>
    public virtual IEnumerable<EffectStep> OnBattleDamageInflicted(EffectContext ctx, DuelEventView e) => [];

    /// <summary>CPU hint: change this face-up Attack Position card to Defense now for its effect?</summary>
    public virtual bool CpuWantsToChangeToDefense(EffectContext ctx) => false;
}

/// <summary>
/// A monster with a "FLIP:" effect. <see cref="OnFlip"/> runs when it is flipped face-up
/// by a Flip Summon (after the summon response window) or by being attacked (after damage).
/// </summary>
public abstract class FlipMonster : EffectMonster
{
    public abstract IEnumerable<EffectStep> OnFlip(EffectContext ctx);

    /// <summary>CPU hint: is flipping this card worth it now? (ctx.Self is in hand or Set.)</summary>
    public virtual bool CpuWantsToFlip(EffectContext ctx) => true;
}

/// <summary>
/// A Normal Trap: Set first, then activated; it goes to the Graveyard and its
/// steps run. Sandbox timing: the owner's Main Phase, from a later turn than the Set.
/// </summary>
public abstract class TrapCard : CardBehavior
{
    public override bool CanActivate(EffectContext ctx) => true;

    /// <summary>A Continuous Trap whose effect may be activated again while it stays face-up.</summary>
    public virtual bool ActivatesAgainWhileFaceUp => false;
}

/// <summary>
/// A Trap that is activated only in response to an opponent's attack
/// declaration. After its steps, the attack continues and battle is calculated
/// with the values current at that point.
/// </summary>
public abstract class AttackResponseTrap : TrapCard, IAttackResponse
{
    public sealed override bool CanActivate(EffectContext ctx) => false;

    /// <summary>Whether this Trap may answer this attack (its own condition; default: any attack).</summary>
    public virtual bool RespondsToAttack(EffectContext ctx, AttackView attack) => true;

    public abstract IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack);
}

/// <summary>A card activated only in response to a duel event (the native "activate a card?" prompt).</summary>
public interface IEventResponse
{
    bool RespondsTo(EffectContext ctx, DuelEventView e);

    IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e);

    /// <summary>The CPU's wish to answer this event (default: <see cref="CardBehavior.CpuWantsToActivate"/>).</summary>
    bool CpuWantsToRespond(EffectContext ctx, DuelEventView e) => ((CardBehavior)this).CpuWantsToActivate(ctx);
}

/// <summary>
/// A Trap activated in response to a duel event (the native "activate a card?"
/// prompt). The engine asks its owner after the event; on yes the card is paid
/// and its steps run.
/// </summary>
public abstract class EventResponseTrap : TrapCard, IEventResponse
{
    public sealed override bool CanActivate(EffectContext ctx) => false;

    public abstract bool RespondsTo(EffectContext ctx, DuelEventView e);

    public abstract IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e);

    public virtual bool CpuWantsToRespond(EffectContext ctx, DuelEventView e) => CpuWantsToActivate(ctx);
}

/// <summary>
/// A Quick-Play Spell (subtype 5 in the card data) activated only in response to a
/// duel event: from the hand in its owner's turn, or Set from an earlier turn. Like
/// a Trap, it becomes a chain link and the other player may chain to it.
/// </summary>
public abstract class EventResponseSpell : SpellCard, IEventResponse
{
    public sealed override bool CanActivate(EffectContext ctx) => false;

    public abstract bool RespondsTo(EffectContext ctx, DuelEventView e);

    public abstract IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e);

    public virtual bool CpuWantsToRespond(EffectContext ctx, DuelEventView e) => CpuWantsToActivate(ctx);
}

/// <summary>A card offered in the window after an opponent's attack declaration (Traps and monster effects).</summary>
public interface IAttackResponse
{
    bool RespondsToAttack(EffectContext ctx, AttackView attack);

    IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack);
}

/// <summary>
/// A face-up monster whose effect is offered when the opponent attacks it (Kazejin): it becomes a chain link in the
/// attack window, and the attack continues with the values current after it. With <see cref="OnceWhileOnField"/>
/// the effect is used up until the monster leaves the field.
/// </summary>
public abstract class AttackedMonsterEffect : EffectMonster, IAttackResponse
{
    public virtual bool OnceWhileOnField => false;

    public virtual bool RespondsToAttack(EffectContext ctx, AttackView attack) =>
        ctx.SelfOnField is { FaceDown: false } self && attack.Target is { } target &&
        target.Side == self.Side && target.Slot == self.Slot;

    public abstract IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack);
}
