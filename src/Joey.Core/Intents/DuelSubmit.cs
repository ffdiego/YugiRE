namespace Joey.Core;

public sealed partial class Duel
{
    /// <summary>Raised once per successfully admitted <see cref="Submit"/>, after the producer accepted it.
    /// Producers that forward to other producers do not raise it again.</summary>
    public event Action<AdmittedIntent>? IntentAdmitted;

    /// <summary>
    /// The side that may act now (O02): the owner of the first pending question (<see cref="DuelSnapshot.PromptsOf"/>),
    /// otherwise the active player while the action queue is idle; null while the queue runs or after the duel.
    /// </summary>
    public int? ExpectedActor
    {
        get
        {
            if (GameOver) return null;
            var prompts = DuelSnapshot.PromptsOf(this);
            if (prompts.Count > 0) return prompts[0].Owner;
            return primitiveActionQueue.IsBusy ? null : ActivePlayer;
        }
    }

    /// <summary>
    /// Admit an intent through its producer. Admission does not change the duel except for opening or cancelling
    /// the Fusion selection prompt (<see cref="BeginFusionSelectionIntent"/>, <see cref="FusionGateIntent"/>,
    /// <see cref="CancelFusionIntent"/>); the queue executes the commands later.
    /// </summary>
    public bool Submit(DuelIntent intent, out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        ArgumentNullException.ThrowIfNull(intent);
        int side = ExpectedActor ?? ActivePlayer;
        bool admitted = Dispatch(intent, out message, origin);
        if (admitted) firstPlayerLocked = true;
        if (admitted) IntentAdmitted?.Invoke(new(side, intent, origin));
        return admitted;
    }

    private bool Dispatch(DuelIntent intent, out string message, ActionOrigin origin)
    {
        message = "";
        if (PlaysFromHand(intent) && !HandPlayAffordable(ActivePlayer))
        {
            message = $"Playing a card from the hand costs {HandPlayCost} Life Points.";
            return false;
        }
        switch (intent)
        {
            case TurnDrawIntent: return TryQueueTurnDraw(out message, origin);
            case BattlePhaseIntent i: return TryQueueBattlePhaseChange(i.Enter, out message, origin);
            case EndTurnIntent: return TryQueueEndTurn(out message, origin);
            case EndTurnDiscardIntent i: return TryQueueEndTurnDiscard(i.HandIndex, out message, origin);
            case NormalPlacementIntent i: return TryQueueNormalPlacement(i.HandIndex, i.Zone, i.FaceDown, out message, i.Tributes, origin, i.OpponentTribute);
            case SpellTrapSetIntent i: return TryQueueSpellTrapSet(i.HandIndex, out message, origin);
            case ChangePositionIntent i: return TryQueueChangePosition(i.Zone, out message, origin);
            case GraveyardBanishSummonIntent i: return TryQueueGraveyardBanishSummon(i.Source, i.Slot, i.Cost, i.Defense, out message, origin);
            case BeginFusionSelectionIntent i: return TryBeginQueuedFusionSelection(i.Zone, i.Index, out message);
            case FusionGateIntent i: return BeginFusionGate(i.Owner, out message);
            case CancelFusionIntent: return CancelFusionSummon(out message);
            case FusionSummonIntent i:
            {
                if (PendingFusionSummon is not { } request) { message = "No Fusion Summon is pending."; return false; }
                var option = request.Options.FirstOrDefault(o => o.DeckIndex == i.DeckIndex);
                var materials = new List<FusionMaterial>();
                foreach (var reference in i.Materials)
                {
                    if (option?.Materials.FirstOrDefault(m => m.Zone == reference.Zone && m.Index == reference.Index) is not { } material)
                    {
                        message = $"Fusion material {reference.Zone} {reference.Index} is not available.";
                        return false;
                    }
                    materials.Add(material);
                }
                return TryQueueFusionSummon(request, i.DeckIndex, materials, out message, i.Defense, origin);
            }
            case RitualSummonIntent i: return TryQueueRitualSummon(i.Spell, i.Monster, i.Slot, i.Materials, i.Defense, out message, origin);
            case BeginRitualSummonIntent i: return TryQueueBeginRitualSummon(i.Spell, out message, origin);
            case ActivationIntent i: return TryQueueActivation(i.Index, i.FromSet, out message, origin);
            case FieldSpellActivationIntent i: return TryQueueFieldSpellActivation(i.Zone, i.Index, out message, origin);
            case MonsterEffectIntent i: return TryQueueMonsterEffect(i.Slot, out message, origin);
            case HandMonsterEffectIntent i: return TryQueueHandMonsterEffect(i.Index, out message, origin);
            case TargetedMonsterSpellIntent i: return TryQueueTargetedMonsterSpell(i.Source, i.Target, out message, origin);
            case PaidTargetedMonsterSpellIntent i: return TryQueueTargetedMonsterSpell(i.Source, i.Cost, i.Target, out message, origin);
            case TargetedSpellTrapIntent i: return TryQueueTargetedSpellTrap(i.Source, i.Target, out message, origin);
            case EquipmentAtIntent i: return TryQueueEquipment(i.SourceZone, i.Index, i.TargetPlayer, i.TargetZone, out message, origin);
            case EquipmentIntent i: return TryQueueEquipment(i.Source, i.Target, out message, origin);
            case TemporaryStatModifierIntent i: return TryQueueTemporaryStatModifier(i.Source, i.Target, out message, origin);
            case FinalDestinyIntent i: return TryQueueFinalDestiny(i.Source, i.Costs, out message, origin);
            case ZoneSpellIntent i:
                return i.Family switch
                {
                    ZoneSpellFamily.DeckSearch => TryQueueDeckSearchSpell(i.SourceZone, i.Index, out message, origin),
                    ZoneSpellFamily.Draw => TryQueueDrawSpell(i.SourceZone, i.Index, out message, origin),
                    ZoneSpellFamily.LifePoints => TryQueueLifePointSpell(i.SourceZone, i.Index, out message, origin),
                    ZoneSpellFamily.MonsterWipe => TryQueueMonsterWipe(i.SourceZone, i.Index, out message, origin),
                    ZoneSpellFamily.SpellTrapWipe => TryQueueSpellTrapWipe(i.SourceZone, i.Index, out message, origin),
                    _ => Refuse(out message, "Unknown spell family."),
                };
            case RaigekiFromHandIntent i: return TryQueueRaigekiFromHand(i.Index, out message);
            case AttackIntent i: return TryQueueAttack(i.AttackerSlot, i.DefenderSlot, out message, origin);
            case DirectAttackIntent i: return TryQueueDirectAttack(i.Slot, out message, origin);
            case TargetedAttackIntent i: return TryQueueTargetedAttack(i.AttackerSlot, i.DefenderSlot, out message, origin);
            case CardChoiceIntent i:
                return CurrentChoice(i.ChoiceId, out var choice, out message) && TrySubmitCardChoice(choice, i.Target, out message, origin);
            case CardChoiceAtIntent i:
                return CurrentChoice(i.ChoiceId, out choice, out message) && TrySubmitCardChoice(choice, i.Side, i.Slot, out message, origin);
            case SpellTrapChoiceIntent i:
                return CurrentChoice(i.ChoiceId, out choice, out message) && TrySubmitSpellTrapChoice(choice, i.Side, i.Slot, out message, origin);
            case DeclineCardChoiceIntent i:
                return CurrentChoice(i.ChoiceId, out choice, out message) && TryDeclineCardChoice(choice, out message, origin);
            case ZoneChoiceIntent i:
                return CurrentSelection(out var selection, out message) &&
                    TrySubmitZoneChoice(selection, i.SourceIndices, out message, origin, i.FaceDownDefense);
            case HandSelectionIntent i:
                return CurrentSelection(out selection, out message) && TrySubmitQueuedHandSelection(selection, i.SourceIndex, out message, origin);
            case DeckSearchIntent i:
                return CurrentSelection(out selection, out message) && TryQueueDeckSearch(selection, i.Target, out message, origin);
            case DecisionIntent i:
                if (primitiveActionQueue.PendingDecision?.Id != i.DecisionId)
                    return Refuse(out message, $"Decision {i.DecisionId} is not pending.");
                bool answered = primitiveActionQueue.SubmitDecision(i.DecisionId, i.Answer, i.Choice, i.Option);
                message = answered ? "Decision answered." : "Decision answer rejected.";
                return answered;
            default:
                return Refuse(out message, $"Unsupported intent {intent.GetType().Name}.");
        }
    }

    private static bool Refuse(out string message, string reason)
    {
        message = reason;
        return false;
    }

    private bool CurrentChoice(long id, out PendingCardChoice choice, out string message)
    {
        choice = PendingCardChoice!;
        message = "";
        return PendingCardChoice?.Id == id || Refuse(out message, $"Card choice {id} is not pending.");
    }

    private bool CurrentSelection(out PendingCardSelection selection, out string message)
    {
        selection = PendingCardSelection!;
        message = "";
        return PendingCardSelection is not null || Refuse(out message, "No card selection is pending.");
    }
}
