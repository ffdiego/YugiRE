namespace Joey.Core;

public enum ActionPresentationKind { Activate, Summon, Set, Flip, DirectAttack, TargetedAttack, Show }

/// <summary>Read-only projection of the command's source BEFORE mutation.
/// Contains domain data, not graphics coordinates or duration.</summary>
public sealed record DuelActionPresentation(ActionPresentationKind Kind, Card Card, CardTarget Source,
    int SourceIndex, DuelZone Destination, int DestinationSlot)
{
    public ActionOrigin? DeclarationOrigin { get; init; }
}

public sealed partial class DemoDuel
{
    public DuelActionPresentation? DescribeActionPresentation(DuelCommand command)
    {
        CardTarget target;
        ActionPresentationKind kind;
        DuelZone destination;
        int slot;
        switch (command)
        {
            // With a possible defender response the attack is shown when it resolves.
            case DeclareDirectAttackCommand attack when HasDefenderAttackOffers(attack.Side):
            case DeclareTargetedAttackCommand attackWithTarget when HasDefenderAttackOffers(attackWithTarget.Side):
                return null;
            case ContinueAttackCommand { PresentAs: { } declaredBy } continued:
            {
                if (!TryResolveCardTarget(continued.Attacker, out int from, out var striker)) return null;
                int to = -1;
                if (continued.Defender is { } struck && !TryResolveCardTarget(struck, out to, out _)) return null;
                return new(continued.Defender is null ? ActionPresentationKind.DirectAttack : ActionPresentationKind.TargetedAttack,
                    striker, continued.Attacker, from, DuelZone.Monster, to)
                {
                    DeclarationOrigin = declaredBy
                };
            }
            case DeclareDirectAttackCommand attack:
                if (!TryResolveCardTarget(attack.Attacker, out int attackerSlot, out var attacker))
                    return null;
                return new(ActionPresentationKind.DirectAttack, attacker, attack.Attacker,
                    attackerSlot, DuelZone.Monster, -1);
            case DeclareTargetedAttackCommand attack:
                if (!TryResolveCardTarget(attack.Attacker, out int sourceSlot, out var source) ||
                    !TryResolveCardTarget(attack.Defender, out int defenderSlot, out _))
                    return null;
                return new(ActionPresentationKind.TargetedAttack, source, attack.Attacker,
                    sourceSlot, DuelZone.Monster, defenderSlot);
            case PrepareFusionSummonCommand fusion:
                target = fusion.Source; kind = ActionPresentationKind.Activate;
                destination = target.Zone == DuelZone.FieldSpell ? DuelZone.FieldSpell : DuelZone.SpellTrap;
                slot = target.Zone == DuelZone.FieldSpell ? 0 : FirstFreeSpellZone(); break;
            case EquipCommand equip:
                target = equip.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap; slot = equip.SpellSlot; break;
            case ActivateFieldSpellCommand field:
                target = field.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.FieldSpell; slot = 0; break;
            case ActivateContinuousSpellCommand continuous:
                target = continuous.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap; slot = continuous.Slot; break;
            case ActivateTargetedSpellTrapCommand targeted:
                target = targeted.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap; slot = FirstFreeSpellZone(); break;
            case ActivateGraveyardRevivalSpellCommand revival:
                target = revival.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap; slot = FirstFreeSpellZone(); break;
            case ActivateDeckSearchSpellCommand search:
                target = search.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap; slot = FirstFreeSpellZone(); break;
            case ActivateHandManipulationSpellCommand handSpell:
                target = handSpell.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap; slot = FirstFreeSpellZone(); break;
            case ActivateCardCommand { Source.Zone: DuelZone.Monster } ignition:
                target = ignition.Source; kind = ActionPresentationKind.Flip;
                destination = DuelZone.Monster; slot = -1; break;
            case ActivateCardCommand activateCard:
                target = activateCard.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap;
                slot = activateCard.Source.Zone == DuelZone.Hand ? FirstFreeSpellZone() : -1; break;
            case ActivateDrawSpellCommand draw:
                target = draw.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap; slot = FirstFreeSpellZone(); break;
            case ActivateLifePointSpellCommand lp:
                target = lp.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap; slot = FirstFreeSpellZone(); break;
            case ActivateMonsterWipeCommand wipe:
                target = wipe.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap; slot = FirstFreeSpellZone(); break;
            case ActivateSpellTrapWipeCommand spellWipe:
                target = spellWipe.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap; slot = FirstFreeSpellZone(); break;
            case ActivateConditionalMonsterSpellCommand conditional:
                target = conditional.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap; slot = FirstFreeSpellZone(); break;
            case ActivateRaigekiCommand activation:
                target = activation.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap; slot = FirstFreeSpellZone(); break;
            case RevealResponseActivationCommand { Source.Zone: DuelZone.Monster } quick:
                target = quick.Source; kind = ActionPresentationKind.Flip;
                destination = DuelZone.Monster; slot = -1; break;
            case RevealResponseActivationCommand reveal:
                target = reveal.Source; kind = ActionPresentationKind.Activate;
                destination = DuelZone.SpellTrap;
                slot = reveal.Source.Zone == DuelZone.Hand
                    ? Enumerable.Range(0, 5).FirstOrDefault(z => Spells[reveal.Side, z] is null, -1) : -1; break;
            case SummonCommand summon:
                target = summon.Source; kind = ActionPresentationKind.Summon;
                destination = DuelZone.Monster; slot = summon.Slot; break;
            case SetCommand set:
                target = set.Source; kind = ActionPresentationKind.Set;
                destination = set.Destination; slot = set.Slot; break;
            case FlipCommand flip:
                target = flip.Target; kind = ActionPresentationKind.Flip;
                destination = DuelZone.Monster; slot = -1; break;
            // An attacked FLIP monster shows its effect activation before the effect
            // resolves, like a Flip Summon does, so its destruction never overlaps it.
            case RunBattleFlipCommand battleFlip when !GameOver && !FlipEffectsNegated &&
                TryResolveCardTarget(battleFlip.Defender, out _, out var flipper) &&
                IsBattleFlipPilot(flipper):
                target = battleFlip.Defender; kind = ActionPresentationKind.Flip;
                destination = DuelZone.Monster; slot = -1; break;
            case ShowMonsterCommand show:
                target = show.Target; kind = ActionPresentationKind.Show;
                destination = DuelZone.Monster; slot = -1; break;
            case ShowCardEffectCommand showEffect when !GameOver:
                target = showEffect.Source; kind = ActionPresentationKind.Flip;
                destination = showEffect.Source.Zone; slot = -1; break;
            default: return null;
        }
        if (!TryResolveCardTarget(target, out int index, out var card)) return null;
        if (kind is ActionPresentationKind.Flip or ActionPresentationKind.Show) slot = index;
        if (kind == ActionPresentationKind.Activate && target.Zone == DuelZone.SpellTrap) slot = index;
        return slot < 0 ? null : new(kind, card, target, index, destination, slot);
    }
}
