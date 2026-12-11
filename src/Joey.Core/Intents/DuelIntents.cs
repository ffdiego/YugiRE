using System.Text.Json.Serialization;

namespace Joey.Core;

/// <summary>
/// A move a participant asks the duel to make (O02). There is one intent per public producer overload of
/// <see cref="Duel"/> (every public <c>bool</c> method that reports an <c>out string</c> message) and one for
/// <see cref="ActionQueue.SubmitDecision"/>; laboratory edits have none. An intent carries only plain values
/// (indices, slots, occurrence targets, prompt IDs), never a <see cref="Card"/> or a pending object: the duel
/// resolves those from its own state when the intent is submitted, so the same intent can travel over the network.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(TurnDrawIntent), "turnDraw")]
[JsonDerivedType(typeof(BattlePhaseIntent), "battlePhase")]
[JsonDerivedType(typeof(EndTurnIntent), "endTurn")]
[JsonDerivedType(typeof(EndTurnDiscardIntent), "endTurnDiscard")]
[JsonDerivedType(typeof(NormalPlacementIntent), "normalPlacement")]
[JsonDerivedType(typeof(SpellTrapSetIntent), "spellTrapSet")]
[JsonDerivedType(typeof(ChangePositionIntent), "changePosition")]
[JsonDerivedType(typeof(GraveyardBanishSummonIntent), "graveyardBanishSummon")]
[JsonDerivedType(typeof(BeginFusionSelectionIntent), "beginFusionSelection")]
[JsonDerivedType(typeof(FusionGateIntent), "fusionGate")]
[JsonDerivedType(typeof(CancelFusionIntent), "cancelFusion")]
[JsonDerivedType(typeof(FusionSummonIntent), "fusionSummon")]
[JsonDerivedType(typeof(RitualSummonIntent), "ritualSummon")]
[JsonDerivedType(typeof(BeginRitualSummonIntent), "beginRitualSummon")]
[JsonDerivedType(typeof(ActivationIntent), "activation")]
[JsonDerivedType(typeof(FieldSpellActivationIntent), "fieldSpellActivation")]
[JsonDerivedType(typeof(MonsterEffectIntent), "monsterEffect")]
[JsonDerivedType(typeof(HandMonsterEffectIntent), "handMonsterEffect")]
[JsonDerivedType(typeof(TargetedMonsterSpellIntent), "targetedMonsterSpell")]
[JsonDerivedType(typeof(PaidTargetedMonsterSpellIntent), "paidTargetedMonsterSpell")]
[JsonDerivedType(typeof(TargetedSpellTrapIntent), "targetedSpellTrap")]
[JsonDerivedType(typeof(EquipmentAtIntent), "equipmentAt")]
[JsonDerivedType(typeof(EquipmentIntent), "equipment")]
[JsonDerivedType(typeof(TemporaryStatModifierIntent), "temporaryStatModifier")]
[JsonDerivedType(typeof(FinalDestinyIntent), "finalDestiny")]
[JsonDerivedType(typeof(ZoneSpellIntent), "zoneSpell")]
[JsonDerivedType(typeof(RaigekiFromHandIntent), "raigekiFromHand")]
[JsonDerivedType(typeof(AttackIntent), "attack")]
[JsonDerivedType(typeof(DirectAttackIntent), "directAttack")]
[JsonDerivedType(typeof(TargetedAttackIntent), "targetedAttack")]
[JsonDerivedType(typeof(CardChoiceIntent), "cardChoice")]
[JsonDerivedType(typeof(CardChoiceAtIntent), "cardChoiceAt")]
[JsonDerivedType(typeof(SpellTrapChoiceIntent), "spellTrapChoice")]
[JsonDerivedType(typeof(DeclineCardChoiceIntent), "declineCardChoice")]
[JsonDerivedType(typeof(ZoneChoiceIntent), "zoneChoice")]
[JsonDerivedType(typeof(HandSelectionIntent), "handSelection")]
[JsonDerivedType(typeof(DeckSearchIntent), "deckSearch")]
[JsonDerivedType(typeof(DecisionIntent), "decision")]
public abstract record DuelIntent;

// Turn and phases.
public sealed record TurnDrawIntent : DuelIntent;
public sealed record BattlePhaseIntent(bool Enter) : DuelIntent;
public sealed record EndTurnIntent : DuelIntent;
public sealed record EndTurnDiscardIntent(int HandIndex) : DuelIntent;

// Placement and summons.
/// <param name="OpponentTribute">The opponent's Monster Card Zone whose monster is one of the Tributes (Soul Exchange).</param>
public sealed record NormalPlacementIntent(int HandIndex, int Zone, bool FaceDown, IReadOnlyList<int>? Tributes = null,
    int? OpponentTribute = null) : DuelIntent;
public sealed record SpellTrapSetIntent(int HandIndex) : DuelIntent;
public sealed record ChangePositionIntent(int Zone) : DuelIntent;
public sealed record GraveyardBanishSummonIntent(CardTarget Source, int Slot, IReadOnlyList<CardTarget> Cost, bool Defense) : DuelIntent;
public sealed record BeginFusionSelectionIntent(DuelZone Zone, int Index) : DuelIntent;
/// <summary>Open the Fusion selection from the face-up Fusion Gate of <paramref name="Owner"/>.</summary>
public sealed record FusionGateIntent(int Owner) : DuelIntent;
public sealed record CancelFusionIntent : DuelIntent;
/// <summary>A material of the pending Fusion Summon option, by zone and index (the card is resolved by the duel).</summary>
public sealed record FusionMaterialRef(FusionMaterialZone Zone, int Index);
/// <param name="Defense">Null: the position is asked (SummonPosition decision) after the materials leave, as the
/// original's selector 005921C0 does (state 100, then 005ADB10's window 0xF7).</param>
public sealed record FusionSummonIntent(int DeckIndex, IReadOnlyList<FusionMaterialRef> Materials, bool? Defense) : DuelIntent;
public sealed record RitualSummonIntent(CardTarget Spell, CardTarget Monster, int Slot, IReadOnlyList<CardTarget> Materials, bool Defense) : DuelIntent;
/// <summary>
/// The original's order (Ritual spell primary callback 005999D0): the spell is spent, then each tribute is one
/// <see cref="EffectDecisionKind.RitualTribute"/> answer, paid at once, until the stars are matched; then
/// <see cref="EffectDecisionKind.SummonPosition"/>. The Ritual monster is the first matching card in the hand.
/// </summary>
public sealed record BeginRitualSummonIntent(CardTarget Spell) : DuelIntent;

// Activations.
public sealed record ActivationIntent(int Index, bool FromSet) : DuelIntent;
public sealed record FieldSpellActivationIntent(DuelZone Zone, int Index) : DuelIntent;
public sealed record MonsterEffectIntent(int Slot) : DuelIntent;
public sealed record HandMonsterEffectIntent(int Index) : DuelIntent;
public sealed record TargetedMonsterSpellIntent(CardTarget Source, CardTarget Target) : DuelIntent;
public sealed record PaidTargetedMonsterSpellIntent(CardTarget Source, CardTarget Cost, CardTarget Target) : DuelIntent;
public sealed record TargetedSpellTrapIntent(CardTarget Source, CardTarget Target) : DuelIntent;
public sealed record EquipmentAtIntent(DuelZone SourceZone, int Index, int TargetPlayer, int TargetZone) : DuelIntent;
public sealed record EquipmentIntent(CardTarget Source, CardTarget Target) : DuelIntent;
public sealed record TemporaryStatModifierIntent(CardTarget Source, CardTarget Target) : DuelIntent;
public sealed record FinalDestinyIntent(CardTarget Source, IReadOnlyList<CardTarget> Costs) : DuelIntent;
public enum ZoneSpellFamily { DeckSearch, Draw, LifePoints, MonsterWipe, SpellTrapWipe }
/// <summary>The spell producers that take only a source zone and index, one per family.</summary>
public sealed record ZoneSpellIntent(ZoneSpellFamily Family, DuelZone SourceZone, int Index) : DuelIntent;
public sealed record RaigekiFromHandIntent(int Index) : DuelIntent;

// Battle.
/// <summary>Attack with <paramref name="AttackerSlot"/>; a negative <paramref name="DefenderSlot"/> attacks directly.</summary>
public sealed record AttackIntent(int AttackerSlot, int DefenderSlot) : DuelIntent;
public sealed record DirectAttackIntent(int Slot) : DuelIntent;
public sealed record TargetedAttackIntent(int AttackerSlot, int DefenderSlot) : DuelIntent;

// Answers to pending questions. A choice names its prompt ID; a selection has none and answers the current one.
public sealed record CardChoiceIntent(long ChoiceId, CardTarget? Target) : DuelIntent;
public sealed record CardChoiceAtIntent(long ChoiceId, int Side, int Slot) : DuelIntent;
public sealed record SpellTrapChoiceIntent(long ChoiceId, int Side, int Slot) : DuelIntent;
public sealed record DeclineCardChoiceIntent(long ChoiceId) : DuelIntent;
public sealed record ZoneChoiceIntent(IReadOnlyList<int> SourceIndices, bool FaceDownDefense = false) : DuelIntent;
public sealed record HandSelectionIntent(int? SourceIndex) : DuelIntent;
public sealed record DeckSearchIntent(CardTarget? Target) : DuelIntent;
/// <param name="Option">A ChooseOption decision's 0-based option (with Accept; null: its default).</param>
public sealed record DecisionIntent(long DecisionId, EffectDecisionAnswer Answer, CardTarget? Choice = null,
    int? Option = null) : DuelIntent;

/// <summary>A successfully admitted intent and the side that sent it.</summary>
public sealed record AdmittedIntent(int Side, DuelIntent Intent, ActionOrigin Origin);
