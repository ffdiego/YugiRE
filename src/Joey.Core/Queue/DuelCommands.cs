namespace Joey.Core;

// These are logical operations, not native opcode numbers. Admission (player,
// CPU, effect, lab) is separate from execution; a queue accepts admitted commands.
public enum ActionOrigin { Player, Cpu, Effect, Console, Test }
public enum DuelZone { Deck, Hand, Monster, SpellTrap, FieldSpell, Graveyard, Banished, FusionDeck }

// Reason for the movement, independent of its destination and presentation.
// The same fusion-material cause can use a graveyard or banishment command.
public enum RemovalCause
{
    EffectDestruction, BattleDestruction, Tribute, RitualMaterial, FusionMaterial,
    Banish, SendToGraveyard, Discard, ReturnToHand, ReturnToDeck, LinkedCleanup
}

public interface ICardRemovalCommand
{
    RemovalCause Cause { get; }
}

// The state adapter owns allocation and resolution of occurrence IDs. Never use
// resource ID, catalogue object reference, or current slot as an occurrence ID.
public readonly record struct CardOccurrenceId(long Value);
public readonly record struct CardTarget(CardOccurrenceId Occurrence, int Side, DuelZone Zone);

public abstract record DuelCommand(int Side)
{
    /// <summary>The side that controls the card whose effect issued this command (null: not an effect).
    /// Events it raises carry it, so cards can tell "by your opponent's card effect".</summary>
    public int? EffectOfSide { get; init; }
}

// Laboratory result reports, not random decisions or card rule producers.
// Region 0..10 is a field anchor; bits and highlight are constructor inputs.
public sealed record LabCoinResult(int Side, int Region, int Count, uint Bits, int Highlight);
public sealed record LabDiceResult(int Side, int Region, int Index);
public readonly record struct DiceRollPresentation(int Side, int Region, int Face);
internal sealed record LabCoinResultCommand(LabCoinResult Result) : DuelCommand(Result.Side);
internal sealed record LabDiceResultCommand(LabDiceResult Result) : DuelCommand(Result.Side);
public sealed record DeclareDirectAttackCommand(int Side, CardTarget Attacker) : DuelCommand(Side);
public sealed record DeclareTargetedAttackCommand(int Side, CardTarget Attacker, CardTarget Defender) : DuelCommand(Side);
internal sealed record RevealBattleDefenderCommand(int Side, CardTarget Attacker, CardTarget Defender) : DuelCommand(Side);
internal sealed record ResolveRevealedBattleCommand(int Side, CardTarget Attacker, CardTarget Defender) : DuelCommand(Side);
internal sealed record FinishBattleFlipCommand(int Side, CardTarget Defender) : DuelCommand(Side);
internal sealed record RunBattleFlipCommand(int Side, CardTarget Defender) : DuelCommand(Side);
/// <summary>A face-up monster's effect begins: no state change, only its activation is shown
/// before the effect's own commands run.</summary>
internal sealed record ShowCardEffectCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record SnapshotBattleRemovalCommand(int Side, CardTarget Target, int Role) : DuelCommand(Side), ICardRemovalCommand
{
    public RemovalCause Cause => RemovalCause.BattleDestruction;
    /// <summary>Only the native 03C record: the monster stays on the field until a <see cref="DetachBattleRemovalCommand"/>
    /// (an attacked FLIP monster is snapshotted before its effect but leaves the field after it).</summary>
    public bool RecordOnly { get; init; }
}
internal sealed record DetachBattleRemovalCommand(int Side, CardTarget Target, int Role) : DuelCommand(Side);
/// <summary>Drill Bug: take 1 Parasite Paracide from the Deck, shuffle the Deck and put it face-down on top.</summary>
internal sealed record ResolveBattleParasiteSearchCommand(int Side) : DuelCommand(Side);
internal sealed record ResolveBattleDamageDrawCommand(int Side, BattleDamageEffectIntent Intent) : DuelCommand(Side);
internal sealed record ResolveBattleDamageDiscardCommand(int Side, int DamagedSide) : DuelCommand(Side);
internal sealed record FinishBattleDamageDrawCommand(int Side, BattleDamageEffectIntent Intent, int Drawn) : DuelCommand(Side);
internal sealed record FinishBattleRemovalCommand(int Side, CardTarget Target, int Role) : DuelCommand(Side), ICardRemovalCommand
{
    public RemovalCause Cause => RemovalCause.BattleDestruction;
    /// <summary>Only the native 07C record, for a defender whose own FLIP effect already took it off the field
    /// (Morphing Jar #2 returns itself to the Deck): no state changes. Slot and resource come from the reservation.</summary>
    public (int Slot, ushort ResourceId)? RecordOnly { get; init; }
    /// <summary>The destroyed monster is removed from play instead of going to the Graveyard (Dimensional Warrior).</summary>
    public bool Banish { get; init; }
}
internal sealed record ApplyBattleDestructionStatChangeCommand(int Side, CardTarget Survivor, CardTarget Destroyed) : DuelCommand(Side);
public sealed record ChangeBattlePhaseCommand(int Side, int ExpectedTurn, bool EnterBattle) : DuelCommand(Side);
internal sealed record FinishBattlePhaseCommand(int Side, int ExpectedTurn) : DuelCommand(Side);
internal sealed record GoblinAttackForceDefenseCommand(int Side, int ExpectedTurn, CardTarget Source) : DuelCommand(Side);
public sealed record TransferMonsterControlCommand(int Side, CardTarget Source, int Destination,
    int? ReturnTurn = null) : DuelCommand(Side);
internal sealed record ReturnMonsterControlCommand(int Side, CardTarget Source, int ExpectedTurn) : DuelCommand(Side);
public sealed record EndTurnCommand(int Side, int ExpectedTurn) : DuelCommand(Side);
internal sealed record FinishEndPhaseReturnCommand(int Side, int ExpectedTurn, CardTarget Source) : DuelCommand(Side);
public sealed record EndTurnDiscardCommand(int Side, int ExpectedTurn, CardTarget Target) : DuelCommand(Side), ICardRemovalCommand
{
    public RemovalCause Cause => RemovalCause.Discard;
}
internal sealed record PlaceEndPhaseMessageCommand(int Side, int ExpectedTurn, CardTarget Source, int Slot) : DuelCommand(Side);
internal sealed record AdvanceTurnCommand(int Side, int ExpectedTurn) : DuelCommand(Side);
/// <summary>The End Phase effects of face-up cards have run: continue ending the turn.</summary>
internal sealed record ContinueEndPhaseCommand(int Side, int ExpectedTurn) : DuelCommand(Side);
public sealed record TurnDrawCommand(int Side, int ExpectedTurn) : DuelCommand(Side);
/// <summary>Native 0x51: the Standby Phase opens after the draw and its triggers, before any Standby effect.</summary>
public sealed record BeginStandbyPhaseCommand(int Side, int ExpectedTurn) : DuelCommand(Side);
internal sealed record ResolveStandbyRevivalCommand(int Side, int ExpectedTurn) : DuelCommand(Side);
/// <summary>A hand card goes face-down outside the field until the Standby Phase of turn <paramref name="DueTurn"/>.</summary>
internal sealed record SetAsideFromHandCommand(int Side, CardTarget Target, int DueTurn) : DuelCommand(Side);
internal sealed record ReturnSetAsideCommand(int Side, int ExpectedTurn) : DuelCommand(Side);
/// <summary>Dimensionhole: the monster is removed from play and its zone held until its controller's next Standby Phase.</summary>
internal sealed record BanishUntilStandbyCommand(int Side, CardTarget Target) : DuelCommand(Side), ICardRemovalCommand
{
    public RemovalCause Cause => RemovalCause.Banish;
}
internal sealed record ReturnHeldMonsterCommand(int Side, int ExpectedTurn) : DuelCommand(Side);
internal sealed record LinkSpellTrapCommand(int Side, CardTarget Source, CardTarget Target) : DuelCommand(Side);
internal sealed record AllowTributeCommand(int Side, CardTarget Target) : DuelCommand(Side);
internal sealed record StandbyDefenseCommand(int Side, int ExpectedTurn, CardTarget Source) : DuelCommand(Side);
public sealed record DrawCommand(int Side) : DuelCommand(Side); // exactly one card
internal sealed record FinishCardDestructionCommand(int Side, bool OpponentDeckOut) : DuelCommand(Side);
public sealed record SummonCommand(int Side, CardTarget Source, int Slot) : DuelCommand(Side)
{
    /// <summary>A Normal Summon in face-up Defense Position: a Set under Light of Intervention ("considered summoned").</summary>
    public bool Defense { get; init; }
}
public sealed record SetCommand(int Side, CardTarget Source, DuelZone Destination, int Slot) : DuelCommand(Side)
{
    /// <summary>Set by a card's effect (Dust Tornado): allowed outside its owner's Main Phase.</summary>
    public bool ByCardEffect { get; init; }
}
public sealed record SendToGraveyardCommand(int Side, CardTarget Target) : DuelCommand(Side), ICardRemovalCommand
{
    public RemovalCause Cause { get; internal init; } = RemovalCause.SendToGraveyard;
    /// <summary>A resolved Spell goes back to its owner's Deck instead (Bait Doll); a shuffle follows.</summary>
    internal bool ToOwnerDeck { get; init; }
}
public sealed record BanishCommand(int Side, CardTarget Target) : DuelCommand(Side), ICardRemovalCommand
{
    public RemovalCause Cause { get; internal init; } = RemovalCause.Banish;
}
public sealed record DiscardCommand(int Side, CardTarget Target) : DuelCommand(Side), ICardRemovalCommand
{
    public RemovalCause Cause => RemovalCause.Discard;
}
public sealed record DestroyCommand(int Side, CardTarget Target) : DuelCommand(Side), ICardRemovalCommand
{
    // Battle uses its own reserved snapshot/finish commands. Explicit
    // destruction is by effect unless it is dependent equipment cleanup.
    public RemovalCause Cause { get; internal init; } = RemovalCause.EffectDestruction;
    /// <summary>The destroyed card is removed from play instead of going to the Graveyard.</summary>
    public bool Banish { get; init; }
}
public sealed record DamageCommand(int Side, int Amount) : DuelCommand(Side)
{
    public int? AffectedCombatantSlot { get; internal init; }
    internal bool DeferDuelResult { get; init; }
    /// <summary>Life Points paid as a cost or upkeep (native 043 argument 3 is 0 for these, 1 for damage).</summary>
    internal bool Paid { get; init; }
    /// <summary>The original records no 043 for this damage (a drawn Parasite Paracide: its 072 is followed by 04D and 079 only).</summary>
    internal bool Unlogged { get; init; }
    /// <summary>Battle damage (0xB9), and whether it came from a direct attack.</summary>
    internal bool Battle { get; init; }
    internal bool DirectAttack { get; init; }
    /// <summary>For battle damage: the monster whose battle inflicted it (it hears <c>OnBattleDamageInflicted</c>).</summary>
    internal Card? Inflictor { get; init; }
}
internal sealed record FinishJointDamageCommand(int Side) : DuelCommand(Side);
/// <summary>Runs after the damage response window it follows: schedules the commands that must come after that window
/// (the battle explosion 07C), because a continuation scheduled at admission would run before the window's own.</summary>
internal sealed record ContinueAfterResponsesCommand(int Side, IReadOnlyList<DuelCommand> Rest) : DuelCommand(Side);
/// <summary>Opens the response window for the events raised so far, then schedules <paramref name="Then"/> (a FLIP effect whose targets were
/// picked at its declaration: esgota-cartas 358-364).</summary>
internal sealed record OfferRaisedEventsCommand(int Side, ActionContinuation Then, (Joey.Cards.DuelEventView View, Card? Card)[] Held) : DuelCommand(Side);
public sealed record HealCommand(int Side, int Amount) : DuelCommand(Side);
public sealed record FlipCommand(int Side, CardTarget Target) : DuelCommand(Side);
public sealed record ChangePositionCommand(int Side, CardTarget Target, bool Defense) : DuelCommand(Side);
internal sealed record ChangePositionByFlipCommand(int Side, CardTarget Target, bool Defense,
    bool FromPositionSpell = false) : DuelCommand(Side)
{
    /// <summary>The monster keeps this position for the rest of the turn (Aqua Spirit).</summary>
    public bool LocksForTurn { get; init; }
}
public sealed record SpecialSummonCommand(int Side, CardTarget Source, int Slot, bool FaceDownDefense = false, bool FaceUpDefense = false) : DuelCommand(Side)
{
    /// <summary>Planned by a card class's effect step: the effect itself authorises a summon from the hand.</summary>
    internal bool ByCardEffect { get; init; }
}
public sealed record ShuffleDeckCommand(int Side) : DuelCommand(Side);
/// <summary>The hand is shuffled after an effect put a card back into it, so the opponent cannot track positions
/// (native 0xC6: its first argument is the seed the original shuffled with).</summary>
public sealed record ShuffleHandCommand(int Side) : DuelCommand(Side);
/// <summary>A hand card is shown to both players (native 075 then 01F; the card pops up face-up, highlighted, with its text in the side panel).</summary>
internal sealed record RevealHandCardCommand(int Side, CardTarget Target) : DuelCommand(Side);
/// <summary>Monster Card Zones become unusable while the source stays face-up (Ground Collapse).</summary>
internal sealed record BlockZonesCommand(int Side, CardTarget Source, (int Side, int Slot)[] Zones) : DuelCommand(Side);
/// <summary>The face-down monsters of one side swap zones at random (native 0xAE: first argument is the seed), so the
/// opponent cannot follow which Set monster is which after a Special Summon in face-down Defense (Cyber Jar).</summary>
public sealed record ShuffleFieldCommand(int Side) : DuelCommand(Side);
public sealed record MoveToHandCommand(int Side, CardTarget Source) : DuelCommand(Side);
/// <summary>A card of <paramref name="Side"/>'s Graveyard goes to <paramref name="Borrower"/>'s hand until the end of the turn (Graverobber).</summary>
internal sealed record BorrowFromGraveyardCommand(int Side, CardTarget Source, int Borrower) : DuelCommand(Side);
public sealed record ReturnToDeckCommand(int Side, CardTarget Target) : DuelCommand(Side), ICardRemovalCommand
{
    /// <summary>The monster goes to the other player's Deck (Parasite Paracide).</summary>
    public bool ToOpponentDeck { get; init; }
    public RemovalCause Cause => RemovalCause.ReturnToDeck;
}
public sealed record ReturnToHandCommand(int Side, CardTarget Target) : DuelCommand(Side), ICardRemovalCommand
{
    public RemovalCause Cause => RemovalCause.ReturnToHand;
}
public sealed record EquipCommand(int Side, CardTarget Source, CardTarget Target, int SpellSlot) : DuelCommand(Side);

// Explicit setup edits, separate from gameplay commands.
internal sealed record LabResetSummonCommand(int Side, int ExpectedTurn) : DuelCommand(Side);
internal sealed record LabSpawnCommand(int Side, Card Template, DuelZone Destination, int Slot, bool FaceDown, bool Defense) : DuelCommand(Side);
internal sealed record LabMoveCommand(int Side, CardTarget Source, DuelZone Destination, int Slot, bool FaceDown, bool Defense) : DuelCommand(Side);

// Pilot orchestration only; A08 moves card-specific producers out of Core.
// Neither of these stages claims a one-to-one native opcode mapping.
internal sealed record PrepareFusionSummonCommand(int Side, PendingFusionSummon Request, int DeckIndex,
    IReadOnlyList<FusionMaterial> Materials, CardTarget Source, CardTarget Result,
    IReadOnlyList<CardTarget> Payments, int Slot, bool? Defense) : DuelCommand(Side);
internal sealed record FinishFusionSummonCommand(int Side) : DuelCommand(Side);
internal sealed record PrepareRitualSummonCommand(int Side, CardTarget Spell, CardTarget Monster,
    int Slot, bool Defense, IReadOnlyList<CardTarget> Materials) : DuelCommand(Side);
internal sealed record FinishRitualSummonCommand(int Side) : DuelCommand(Side);
internal sealed record BeginRitualSummonCommand(int Side, CardTarget Spell, CardTarget Monster) : DuelCommand(Side);
internal sealed record PrepareGraveyardBanishSummonCommand(int Side, CardTarget Source, int Slot, bool Defense, CardTarget First, CardTarget? Second, CardTarget? Third) : DuelCommand(Side);
internal sealed record FinishGraveyardBanishSummonCommand(int Side) : DuelCommand(Side);
internal sealed record ResolveDeckSearchCommand(int Side, PendingCardSelection Request, CardTarget? Target) : DuelCommand(Side);
internal sealed record FinishDeckSearchCommand(int Side) : DuelCommand(Side);
internal sealed record ActivateTemporaryStatCommand(int Side, CardTarget Source, CardTarget Target,
    int ExpectedTurn) : DuelCommand(Side);
internal sealed record ResolveTemporaryStatCommand(int Side, CardTarget Source, CardTarget Target) : DuelCommand(Side);
internal sealed record ActivateDrawSpellCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record ActivateHandManipulationSpellCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record AdvanceHandManipulationCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record ResolveHandManipulationCommand(int Side, PendingCardSelection Request, CardTarget Target) : DuelCommand(Side);
internal sealed record ActivateDeckSearchSpellCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record OpenDeckSearchSpellCommand(int Side, CardTarget Source, ushort ResourceId) : DuelCommand(Side);
internal sealed record ActivateLifePointSpellCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record ActivateTargetedSpellTrapCommand(int Side, CardTarget Source, CardTarget Target) : DuelCommand(Side);
internal sealed record ActivateSpellTrapWipeCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record PrepareFieldSpellActivationCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record ActivateFieldSpellCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record ActivateContinuousSpellCommand(int Side, CardTarget Source, int Slot) : DuelCommand(Side);
internal sealed record ActivateFinalDestinyCommand(int Side, CardTarget Source, CardTarget First,
    CardTarget Second, CardTarget Third, CardTarget Fourth, CardTarget Fifth) : DuelCommand(Side)
{
    public CardTarget[] Costs => [First,Second,Third,Fourth,Fifth];
}
internal sealed record ResolveFinalDestinyCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record ActivateMonsterWipeCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record ActivateDiscardMonsterSpellCommand(int Side, CardTarget Source, CardTarget Cost, CardTarget Target) : DuelCommand(Side);
internal sealed record ActivateConditionalMonsterSpellCommand(int Side, CardTarget Source, CardTarget Target) : DuelCommand(Side);
internal sealed record ResolveTargetedMonsterSpellCommand(int Side, CardTarget Source, CardTarget Target) : DuelCommand(Side);
internal sealed record ActivateRaigekiCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record FinishFieldRemovalCommand(int Side) : DuelCommand(Side);
internal sealed record PrepareNormalPlacementCommand(int Side, CardTarget Source, int Slot, bool FaceDown,
    CardTarget? FirstTribute, CardTarget? SecondTribute) : DuelCommand(Side)
{
    /// <summary>The monster's own Special Summon from the hand with Tributes (Toons), not a Normal Summon.</summary>
    public bool Special { get; init; }

    /// <summary>For <see cref="Special"/>: face-up Defense Position instead of Attack (native dlg 0xF7).</summary>
    public bool Defense { get; init; }

    /// <summary>Tributes beyond the second (Gate Guardian offers three).</summary>
    public IReadOnlyList<CardTarget> MoreTributes { get; init; } = [];
}
internal sealed record TributeCommand(int Side, CardTarget Target) : DuelCommand(Side), ICardRemovalCommand
{
    public RemovalCause Cause { get; internal init; } = RemovalCause.Tribute;
}
internal sealed record FinishNormalPlacementCommand(int Side, CardTarget Target, bool FaceDown) : DuelCommand(Side);
internal sealed record ApplyStatChangeCommand(int Side, CardTarget Target, int Attack, int Defense, bool UntilEndOfTurn, int? ThroughTurn = null) : DuelCommand(Side);
/// <summary>
/// The Set card a player picked in an "activate a card?" window turns face-up as
/// an activation (presentation only); paying and its steps follow as commands.
/// </summary>
internal sealed record RevealResponseActivationCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record ResolvePositionCommand(int Side, CardTarget Target, bool WasFaceDown, bool WasInDefense) : DuelCommand(Side);

internal static class DuelCommandValidation
{
    public static void Validate(DuelCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Side is not (0 or 1))
            throw new ArgumentOutOfRangeException(nameof(command), "Invalid side.");
        switch (command)
        {
            case LabCoinResultCommand coin when coin.Result.Region is >= 0 and <= 10 &&
                coin.Result.Count is 1 or 3 && coin.Result.Bits < (1u << coin.Result.Count) &&
                coin.Result.Highlight is 0 or 1:
            case LabDiceResultCommand die when die.Result.Region is >= 0 and <= 10 &&
                die.Result.Index is >= 1 and <= 6:
                break;
            case ResolveBattleDamageDiscardCommand discard when discard.DamagedSide == 1 - discard.Side:
                break;
            case ResolveBattleParasiteSearchCommand:
                break;
            case ResolveBattleDamageDrawCommand battleDraw when IsValidBattleDamageDraw(battleDraw.Intent, battleDraw.Side):
            case FinishBattleDamageDrawCommand finishDraw when IsValidBattleDamageDraw(finishDraw.Intent, finishDraw.Side) &&
                finishDraw.Drawn >= 0 && finishDraw.Drawn <= finishDraw.Intent.MaximumCount:
                break;
            case OfferAttackResponsesCommand response:
                Target(response.Attacker, response.Side, DuelZone.Monster);
                if (response.Defender is { } attackDefender)
                    Target(attackDefender, 1 - response.Side, DuelZone.Monster);
                break;
            case NegateAttackCommand:
            case RedirectAttackCommand:
            case ReplaceAttackerCommand:
                break;
            case ShowChainLinksCommand show when show.Links.Count >= 2:
                break;
            case ReleaseChainLinkCommand release when release.Number >= 1:
                break;
            case ContinueAttackCommand continued:
                Target(continued.Attacker, continued.Side, DuelZone.Monster);
                break;
            case ApplyStatChangeCommand stat:
                Target(stat.Target, stat.Target.Side, DuelZone.Monster);
                break;
            case RevealResponseActivationCommand reveal:
                Target(reveal.Source, reveal.Side, DuelZone.SpellTrap, DuelZone.Hand, DuelZone.Monster);
                break;
            case LabResetSummonCommand { ExpectedTurn: > 0 }:
                break;
            case LabSpawnCommand spawn when spawn.Template is not null:
                LabDestination(spawn.Destination, spawn.Slot, spawn.FaceDown, spawn.Defense);
                break;
            case LabMoveCommand move:
                Target(move.Source, move.Side, DuelZone.Hand, DuelZone.Deck, DuelZone.Graveyard, DuelZone.Banished,
                    DuelZone.Monster, DuelZone.SpellTrap, DuelZone.FieldSpell);
                LabDestination(move.Destination, move.Slot, move.FaceDown, move.Defense);
                if (move.Source.Zone == move.Destination) throw new ArgumentException("Move requires distinct zones.");
                break;
            case TransferMonsterControlCommand transfer:
                Target(transfer.Source, transfer.Source.Side, DuelZone.Monster);
                if (transfer.Destination is not (0 or 1) || transfer.Destination == transfer.Source.Side ||
                    transfer.ReturnTurn is <= 0)
                    throw new ArgumentException("Invalid control transfer.");
                break;
            case ReturnMonsterControlCommand restore when restore.ExpectedTurn > 0:
                Target(restore.Source, restore.Source.Side, DuelZone.Monster);
                break;
            case ScheduleEndPhaseDestructionCommand scheduled:
                Target(scheduled.Target, scheduled.Target.Side, DuelZone.Monster);
                break;
            case AddCounterCommand counter:
                Target(counter.Target, counter.Target.Side, DuelZone.Monster);
                break;
            case BarAttackNextTurnCommand barred:
                Target(barred.Target, barred.Target.Side, DuelZone.Monster);
                break;
            case EndPhaseDestroyCommand endDestroy when endDestroy.ExpectedTurn > 0:
                Target(endDestroy.Target, endDestroy.Target.Side, DuelZone.Monster);
                break;
            case EndPhaseTokenCommand endToken when endToken.ExpectedTurn > 0:
                Target(endToken.Source, endToken.Source.Side, DuelZone.Monster);
                break;
            case DeclareDirectAttackCommand attack:
                Target(attack.Attacker, attack.Side, DuelZone.Monster);
                break;
            case DeclareTargetedAttackCommand attack:
                Target(attack.Attacker, attack.Side, DuelZone.Monster);
                Target(attack.Defender, 1-attack.Side, DuelZone.Monster);
                break;
            case RevealBattleDefenderCommand reveal:
                Target(reveal.Attacker,1-reveal.Side,DuelZone.Monster);
                Target(reveal.Defender,reveal.Side,DuelZone.Monster);
                break;
            case ResolveRevealedBattleCommand resolve:
                Target(resolve.Attacker,resolve.Side,DuelZone.Monster);
                Target(resolve.Defender,1-resolve.Side,DuelZone.Monster);
                break;
            case RunBattleFlipCommand runBattleFlip:
                Target(runBattleFlip.Defender, runBattleFlip.Side, DuelZone.Monster);
                break;
            case FinishBattleFlipCommand finishBattleFlip:
                Target(finishBattleFlip.Defender,finishBattleFlip.Side,DuelZone.Monster);
                break;
            case ShowCardEffectCommand showEffect:
                Target(showEffect.Source, showEffect.Side, DuelZone.Monster, DuelZone.Graveyard, DuelZone.SpellTrap, DuelZone.FieldSpell);
                break;
            case SnapshotBattleRemovalCommand snapshot when snapshot.Role is 0 or 1:
                Target(snapshot.Target,snapshot.Side,DuelZone.Monster);
                break;
            case DetachBattleRemovalCommand detach when detach.Role is 0 or 1:
                Target(detach.Target,detach.Side,DuelZone.Monster);
                break;
            case FinishBattleRemovalCommand finishBattle when finishBattle.Role is 0 or 1:
                Target(finishBattle.Target,finishBattle.Side,DuelZone.Monster);
                break;
            case ApplyBattleDestructionStatChangeCommand statChange:
                Target(statChange.Survivor, statChange.Side, DuelZone.Monster);
                Target(statChange.Destroyed, 1 - statChange.Side, DuelZone.Graveyard);
                break;
            case GoblinAttackForceDefenseCommand forcedDefense when forcedDefense.ExpectedTurn > 0:
                Target(forcedDefense.Source, forcedDefense.Side, DuelZone.Monster);
                break;
            case ChangeBattlePhaseCommand { ExpectedTurn: > 0 }:
            case FinishBattlePhaseCommand { ExpectedTurn: > 0 }:
            case EndTurnCommand { ExpectedTurn: > 0 }:
            case AdvanceTurnCommand { ExpectedTurn: > 0 }:
            case ContinueEndPhaseCommand { ExpectedTurn: > 0 }:
            case TurnDrawCommand { ExpectedTurn: > 0 }:
            case BeginStandbyPhaseCommand { ExpectedTurn: > 0 }:
            case ResolveStandbyRevivalCommand { ExpectedTurn: > 0 }:
            case ReturnSetAsideCommand { ExpectedTurn: > 0 }:
            case ReturnHeldMonsterCommand { ExpectedTurn: > 0 }:
            case DrawCommand:
            case FinishFieldRemovalCommand:
                break;
            case StandbyDefenseCommand position when position.ExpectedTurn > 0:
                Target(position.Source, position.Side, DuelZone.Monster);
                break;
            case FinishEndPhaseReturnCommand endReturn when endReturn.ExpectedTurn > 0:
                Target(endReturn.Source, endReturn.Side, DuelZone.Monster);
                break;
            case ShuffleDeckCommand:
            case ShuffleHandCommand:
            case BlockZonesCommand:
            case RevealHandCardCommand reveal when reveal.Target.Zone == DuelZone.Hand:
            case ShuffleFieldCommand:
            case FinishDeckSearchCommand:
            case FinishGraveyardBanishSummonCommand:
            case FinishFusionSummonCommand:
            case FinishRitualSummonCommand:
                break;
            case SpecialSummonCommand summonFromDeck when summonFromDeck.Slot is >= 0 and < 5 && !(summonFromDeck.FaceDownDefense && summonFromDeck.FaceUpDefense):
                // A Graveyard monster may come back to the field it was on, not only its owner's.
                if (summonFromDeck.Source.Zone == DuelZone.Graveyard)
                    Target(summonFromDeck.Source, summonFromDeck.Source.Side, DuelZone.Graveyard);
                else
                    Target(summonFromDeck.Source, summonFromDeck.Side, DuelZone.Deck, DuelZone.Hand, DuelZone.FusionDeck);
                break;
            case PrepareFusionSummonCommand fusion when fusion.Slot is >= 0 and < 5 &&
                fusion.Request.Owner == fusion.Side && fusion.Payments.Count == fusion.Materials.Count &&
                fusion.Payments.Count > 0 && fusion.Payments.Distinct().Count() == fusion.Payments.Count:
                Target(fusion.Source, fusion.Request.FieldOwner ?? fusion.Side,
                    fusion.Request.FieldOwner is null ? (fusion.Request.FromSet ? DuelZone.SpellTrap : DuelZone.Hand) : DuelZone.FieldSpell);
                Target(fusion.Result, fusion.Side, DuelZone.FusionDeck);
                foreach (var payment in fusion.Payments) Target(payment, fusion.Side, DuelZone.Hand, DuelZone.Monster);
                break;
            case BeginRitualSummonCommand beginRitual:
                Target(beginRitual.Spell, beginRitual.Side, DuelZone.Hand, DuelZone.SpellTrap);
                Target(beginRitual.Monster, beginRitual.Side, DuelZone.Hand);
                break;
            case PrepareRitualSummonCommand ritual when ritual.Slot is >= 0 and < 5:
                Target(ritual.Spell, ritual.Side, DuelZone.Hand, DuelZone.SpellTrap);
                Target(ritual.Monster, ritual.Side, DuelZone.Hand);
                foreach (var material in ritual.Materials)
                    Target(material, ritual.Side, DuelZone.Hand, DuelZone.Monster);
                break;
            case PrepareGraveyardBanishSummonCommand prepareBanish when prepareBanish.Slot is >= 0 and < 5:
                Target(prepareBanish.Source, prepareBanish.Side, DuelZone.Hand);
                if (prepareBanish.Third is not null && prepareBanish.Second is null)
                    throw new ArgumentException("Missing cost occurrence.");
                var costCopies = new CardTarget?[] { prepareBanish.First, prepareBanish.Second, prepareBanish.Third }.OfType<CardTarget>().ToArray();
                if (costCopies.Distinct().Count() != costCopies.Length)
                    throw new ArgumentException("Duplicate cost occurrence.");
                foreach (var costCopy in costCopies) Target(costCopy, prepareBanish.Side, DuelZone.Graveyard);
                break;
            case MoveToHandCommand move:
                Target(move.Source, move.Side, DuelZone.Graveyard, DuelZone.Deck);
                break;
            case BorrowFromGraveyardCommand borrow:
                Target(borrow.Source, borrow.Side, DuelZone.Graveyard);
                break;
            case ResolveDeckSearchCommand search when search.Request is not null && search.Request.Owner == search.Side:
                if (search.Target is { } searchPick) Target(searchPick, search.Side, DuelZone.Deck);
                break;
            case ReturnToDeckCommand returnDeck:
                Target(returnDeck.Target, returnDeck.Side, DuelZone.Monster, DuelZone.Hand);
                break;
            case ReturnToHandCommand bounce:
                Target(bounce.Target, bounce.Side, DuelZone.Monster, DuelZone.SpellTrap, DuelZone.FieldSpell);
                break;
            case EquipCommand equip when equip.SpellSlot is >= 0 and < 5:
                Target(equip.Source, equip.Side, DuelZone.Hand, DuelZone.SpellTrap);
                if (equip.Target.Side is not (0 or 1)) throw new ArgumentException("Invalid equipment target side.");
                Target(equip.Target, equip.Target.Side, DuelZone.Monster);
                break;
            case CardsDrawnCommand { Count: > 0 }:
                break;
            case RollDieCommand die when die.Region is >= 5 and <= 9:
                break;
            case TossCoinCommand coin when coin.Region is >= 0 and <= 9 && coin.Call is 0 or 1:
                break;
            case TossCoinsCommand coins when coins.Region is >= 0 and <= 9 && coins.Step.Count is >= 1 and <= 3:
                break;
            case ActivateTemporaryStatCommand modifier when modifier.ExpectedTurn > 0:
                Target(modifier.Source, modifier.Side, DuelZone.Hand, DuelZone.SpellTrap);
                Target(modifier.Target, modifier.Target.Side, DuelZone.Monster);
                break;
            case ResolveTemporaryStatCommand modifier:
                Target(modifier.Source, modifier.Side, DuelZone.Hand, DuelZone.SpellTrap);
                Target(modifier.Target, modifier.Target.Side, DuelZone.Monster);
                break;
            case ActivateHandManipulationSpellCommand handSpell:
                Target(handSpell.Source,handSpell.Side,DuelZone.Hand,DuelZone.SpellTrap);
                break;
            case AdvanceHandManipulationCommand handAdvance:
                Target(handAdvance.Source,handAdvance.Side,DuelZone.Hand,DuelZone.SpellTrap);
                break;
            case ResolveHandManipulationCommand handAnswer when handAnswer.Request is not null &&
                handAnswer.Request.Owner == handAnswer.Side:
                Target(handAnswer.Target,handAnswer.Request.SourceSide,DuelZone.Hand);
                break;
            case ActivateDrawSpellCommand drawSpell:
                Target(drawSpell.Source, drawSpell.Side, DuelZone.Hand, DuelZone.SpellTrap);
                break;
            case ActivateDeckSearchSpellCommand searchSpell:
                Target(searchSpell.Source, searchSpell.Side, DuelZone.Hand, DuelZone.SpellTrap);
                break;
            case OpenDeckSearchSpellCommand openSearch when DeckSearchSpellRules.Filter(openSearch.ResourceId) is not null:
                Target(openSearch.Source, openSearch.Side, DuelZone.Hand, DuelZone.SpellTrap);
                break;
            case ActivateLifePointSpellCommand lp:
                Target(lp.Source, lp.Side, DuelZone.Hand, DuelZone.SpellTrap);
                break;
            case ActivateTargetedSpellTrapCommand targeted:
                Target(targeted.Source, targeted.Side, DuelZone.Hand, DuelZone.SpellTrap);
                if (targeted.Target.Side is not (0 or 1) || targeted.Source == targeted.Target)
                    throw new ArgumentException("Invalid targeted Spell/Trap occurrence.");
                Target(targeted.Target, targeted.Target.Side, DuelZone.SpellTrap, DuelZone.FieldSpell);
                break;
            case ActivateFinalDestinyCommand finalDestiny:
                Target(finalDestiny.Source,finalDestiny.Side,DuelZone.Hand,DuelZone.SpellTrap);
                if(finalDestiny.Costs.Distinct().Count()!=5 || finalDestiny.Costs.Contains(finalDestiny.Source))
                    throw new ArgumentException("Invalid Final Destiny costs.");
                foreach(var payment in finalDestiny.Costs) Target(payment,finalDestiny.Side,DuelZone.Hand);
                break;
            case ResolveFinalDestinyCommand finalDestinyResolve:
                Target(finalDestinyResolve.Source,finalDestinyResolve.Side,DuelZone.Hand,DuelZone.SpellTrap);
                break;
            case PrepareFieldSpellActivationCommand fieldPrepare:
                Target(fieldPrepare.Source,fieldPrepare.Side,DuelZone.Hand,DuelZone.FieldSpell);
                break;
            case ActivateFieldSpellCommand fieldActivate:
                Target(fieldActivate.Source,fieldActivate.Side,DuelZone.Hand,DuelZone.FieldSpell);
                break;
            case ActivateContinuousSpellCommand continuous when continuous.Slot is >=0 and <5:
                Target(continuous.Source,continuous.Side,DuelZone.Hand,DuelZone.SpellTrap);
                break;
            case ActivateSpellTrapWipeCommand spellTrapWipe:
                Target(spellTrapWipe.Source, spellTrapWipe.Side, DuelZone.Hand, DuelZone.SpellTrap);
                break;
            case ActivateMonsterWipeCommand monsterWipe:
                Target(monsterWipe.Source, monsterWipe.Side, DuelZone.Hand, DuelZone.SpellTrap);
                break;
            case ActivateDiscardMonsterSpellCommand paidSpell when paidSpell.Source != paidSpell.Cost:
                Target(paidSpell.Source, paidSpell.Side, DuelZone.Hand, DuelZone.SpellTrap);
                Target(paidSpell.Cost, paidSpell.Side, DuelZone.Hand);
                Target(paidSpell.Target, paidSpell.Target.Side, DuelZone.Monster);
                break;
            case ActivateConditionalMonsterSpellCommand conditionalSpell:
                Target(conditionalSpell.Source, conditionalSpell.Side, DuelZone.Hand, DuelZone.SpellTrap);
                Target(conditionalSpell.Target, conditionalSpell.Target.Side, DuelZone.Monster);
                break;
            case ResolveTargetedMonsterSpellCommand paidResolution:
                Target(paidResolution.Source, paidResolution.Side, DuelZone.Hand, DuelZone.SpellTrap);
                Target(paidResolution.Target, paidResolution.Target.Side, DuelZone.Monster);
                break;
            case ActivateRaigekiCommand activate:
                Target(activate.Source, activate.Side, DuelZone.Hand);
                break;
            case PrepareNormalPlacementCommand prepare when prepare.Slot is >= 0 and < 5:
                Target(prepare.Source, prepare.Side, DuelZone.Hand);
                // A Tribute may be the opponent's monster lent by Soul Exchange; the admission checks which one.
                if (prepare.FirstTribute is { } first) Target(first, first.Side, DuelZone.Monster);
                if (prepare.SecondTribute is { } second) Target(second, second.Side, DuelZone.Monster);
                foreach (var more in prepare.MoreTributes) Target(more, more.Side, DuelZone.Monster);
                break;
            case TributeCommand tribute:
                Target(tribute.Target, tribute.Side, DuelZone.Hand, DuelZone.Monster);
                break;
            case FinishNormalPlacementCommand finish:
                Target(finish.Target, finish.Side, DuelZone.Monster);
                break;
            case ResolvePositionCommand position:
                Target(position.Target, position.Side, DuelZone.Monster);
                break;
            case DamageCommand damage when damage.Amount > 0:
            case FinishJointDamageCommand:
            case ContinueAfterResponsesCommand:
            case OfferRaisedEventsCommand:
            case FinishCardDestructionCommand:
            case HealCommand { Amount: > 0 }:
                break;
            case SummonCommand summon when summon.Slot is >= 0 and < 5:
                Target(summon.Source, summon.Side, DuelZone.Hand);
                break;
            case SetCommand set when
                (set.Destination is DuelZone.Monster or DuelZone.SpellTrap && set.Slot is >= 0 and < 5)
                || (set.Destination == DuelZone.FieldSpell && set.Slot == 0):
                Target(set.Source, set.Side, DuelZone.Hand);
                break;
            case SendToGraveyardCommand send:
                Target(send.Target, send.Side, DuelZone.Deck, DuelZone.Hand, DuelZone.Monster,
                    DuelZone.SpellTrap, DuelZone.FieldSpell, DuelZone.Banished);
                break;
            case BanishCommand banish:
                Target(banish.Target, banish.Side, DuelZone.Deck, DuelZone.Hand, DuelZone.Graveyard, DuelZone.Monster);
                break;
            case PlaceEndPhaseMessageCommand message when message.ExpectedTurn > 0 && message.Slot is >= 0 and < 5:
                Target(message.Source, message.Side, DuelZone.Hand, DuelZone.Deck);
                break;
            case EndTurnDiscardCommand endDiscard when endDiscard.ExpectedTurn > 0:
                Target(endDiscard.Target, endDiscard.Side, DuelZone.Hand);
                break;
            case DiscardCommand discard:
                Target(discard.Target, discard.Side, DuelZone.Hand);
                break;
            case SetAsideFromHandCommand setAside:
                Target(setAside.Target, setAside.Side, DuelZone.Hand);
                break;
            case BanishUntilStandbyCommand held:
                Target(held.Target, held.Target.Side, DuelZone.Monster);
                break;
            case DestroyCommand destroy:
                Target(destroy.Target, destroy.Side, DuelZone.Monster, DuelZone.SpellTrap, DuelZone.FieldSpell);
                break;
            case FlipCommand flip:
                Target(flip.Target, flip.Side, DuelZone.Monster);
                break;
            case ChangePositionCommand position:
                Target(position.Target, position.Side, DuelZone.Monster);
                break;
            case ChangePositionByFlipCommand forcedPosition:
                Target(forcedPosition.Target, forcedPosition.Side, DuelZone.Monster);
                break;
            case ActivateCardCommand activateCard:
                Target(activateCard.Source, activateCard.Side, DuelZone.SpellTrap, DuelZone.Hand, DuelZone.Monster);
                break;
            case SkipNextDrawPhaseCommand or SkipNextTurnCommand or SkipNextStandbyPhaseCommand or LockSummonsCommand or LockSpellTrapsCommand or SkipBattlePhaseCommand or ReverseStatChangesCommand or NegateCardsThisTurnCommand or PreventBattleDamageCommand or
                EndBattlePhaseCommand or LockPositionsCommand:
                break;
            case AdvanceEquipStandbyCommand advance:
                Target(advance.Equip, advance.Side, DuelZone.SpellTrap);
                break;
            case PutInDeckCommand putInDeck:
                Target(putInDeck.Source, putInDeck.Side, DuelZone.Graveyard);
                break;
            case TokenSummonCommand token when token.Slot is >= 0 and < 5:
                break;
            case PayAttackCostCommand attackCost when attackCost.Declaration.Side == attackCost.Side &&
                attackCost.Declaration is DeclareDirectAttackCommand or DeclareTargetedAttackCommand:
                Target(attackCost.Attacker, attackCost.Side, DuelZone.Monster);
                break;
            case ApplyHalvedAttackCommand halvedAttack:
                Target(halvedAttack.Source, halvedAttack.Side, DuelZone.SpellTrap, DuelZone.Monster);
                Target(halvedAttack.Target, halvedAttack.Target.Side, DuelZone.Monster);
                break;
            case ApplyCannotAttackCommand cannotAttack:
                Target(cannotAttack.Source, cannotAttack.Side, DuelZone.Monster);
                Target(cannotAttack.Target, cannotAttack.Target.Side, DuelZone.Monster);
                break;
            case ScheduleStandbyRevivalCommand standbyRevival:
                Target(standbyRevival.Source, standbyRevival.Side, DuelZone.Graveyard);
                break;
            case OfferPhaseTrapsCommand phaseOffer:
                Validate(phaseOffer.Then);
                break;
            case RevealFaceUpAttackCommand reveal:
                Target(reveal.Target, reveal.Side, DuelZone.Monster);
                break;
            case ShowMonsterCommand show:
                Target(show.Target, show.Side, DuelZone.Monster);
                break;
            case TurnFaceDownCommand hide:
                Target(hide.Target, hide.Side, DuelZone.Monster);
                break;
            case BecomeEquipCardCommand becomeEquip when becomeEquip.Slot is >= 0 and < 5:
                Target(becomeEquip.Source, becomeEquip.Source.Side, DuelZone.Graveyard, DuelZone.Monster);
                Target(becomeEquip.Target, becomeEquip.Target.Side, DuelZone.Monster);
                break;
            case MoveEquipmentCommand moveEquipment:
                Target(moveEquipment.Source, moveEquipment.Source.Side, DuelZone.SpellTrap);
                Target(moveEquipment.Target, moveEquipment.Target.Side, DuelZone.Monster);
                break;
            case AllowTributeCommand allowTribute:
                Target(allowTribute.Target, allowTribute.Target.Side, DuelZone.Monster);
                break;
            case LinkSpellTrapCommand spellLink:
                Target(spellLink.Source, spellLink.Side, DuelZone.SpellTrap);
                if (spellLink.Target.Zone is not (DuelZone.SpellTrap or DuelZone.FieldSpell))
                    throw new ArgumentException("A Spell/Trap link targets a Spell/Trap.");
                break;
            case LinkEquipmentCommand link:
                Target(link.Source, link.Side, DuelZone.SpellTrap);
                if (link.Target.Zone != DuelZone.Monster) throw new ArgumentException("An equipment link targets a monster.");
                break;
            case ResolveZoneChoiceCommand zoneChoice:
                foreach (var target in zoneChoice.Targets)
                    if (target.Zone is not (DuelZone.Graveyard or DuelZone.Deck or DuelZone.Hand or DuelZone.Banished or DuelZone.FusionDeck))
                        throw new ArgumentException("Zone choice targets must be in a Deck, Graveyard, hand or the removed-from-play pile.");
                break;
            case ResolveCardChoiceCommand { Target: { } chosen }:
                Target(chosen, chosen.Side, DuelZone.Monster, DuelZone.SpellTrap, DuelZone.FieldSpell);
                break;
            case ResolveCardChoiceCommand:
                break;
            default:
                throw new ArgumentException("Unknown command or invalid arguments.", nameof(command));
        }
    }

    private static void LabDestination(DuelZone zone, int slot, bool faceDown, bool defense)
    {
        bool valid = zone switch
        {
            DuelZone.Monster => slot is >= 0 and < 5 && (!faceDown || defense),
            DuelZone.SpellTrap => slot is >= 0 and < 5 && faceDown && !defense,
            DuelZone.FieldSpell => slot == 0 && faceDown && !defense,
            DuelZone.Hand or DuelZone.Deck or DuelZone.Graveyard or DuelZone.Banished or DuelZone.FusionDeck => slot == -1 && !faceDown && !defense,
            _ => false
        };
        if (!valid) throw new ArgumentException("Invalid laboratory destination.");
    }

    private static bool IsValidBattleDamageDraw(BattleDamageEffectIntent intent, int side) =>
        intent.Controller == side &&
        BattleDamageEffectRules.AfterBattleDamage(intent.SourceResourceId, side, 1 - side, 1, false) is
            { Kind: BattleDamageEffectKind.Draw } draw && draw == intent;

    private static void Target(CardTarget target, int side, params DuelZone[] allowed)
    {
        if (target.Occurrence.Value <= 0 || target.Side != side || !allowed.Contains(target.Zone))
            throw new ArgumentException("Invalid occurrence, side or expected zone.", nameof(target));
    }
}
