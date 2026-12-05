using Joey.Cards;

namespace Joey.Core;

/// <summary>Why a player's click did not start an action, for the contextual help.
/// Read-only facts from the same state the rules use; the presentation maps them to messages.</summary>
public enum RefusalReason
{
    None,
    TributeRequired,
    SetThisTurn,
    NormalSummonUsed,
    PositionAlreadyChanged,
    ActivationConditionsNotMet,
    NormalSpellInBattlePhase,
    SummonInBattlePhase,
    PositionChangeInBattlePhase,
    AlreadyAttacked,
    MonsterZoneFull,
    SpellTrapZoneFull,
    PositionBlockedByEffect,
    AttackBlockedByEffect,
    ActivationBlockedByEffect,
    NotActivationTiming,
    NotEnoughLifePoints,
    SummonBlockedByEffect,
}

public sealed partial class Duel
{
    /// <summary>The current reason for a clicked occurrence, and where it is now (-1 if gone).</summary>
    public RefusalReason Refusal(CardTarget target, out int index)
    {
        if (!TryResolveCardTarget(target, out index, out var card)) { index = -1; return RefusalReason.None; }
        return target.Zone switch
        {
            DuelZone.Hand => card.IsMonster ? SummonRefusal(index) : ActivationRefusal(target.Side, target.Zone, index),
            DuelZone.SpellTrap => ActivationRefusal(target.Side, target.Zone, index),
            DuelZone.Monster => target.Side == ActivePlayer ? MonsterRefusal(index) : RefusalReason.None,
            _ => RefusalReason.None,
        };
    }

    /// <summary>The reason a hand card or own Spell/Trap could not be activated. The order of the
    /// specific reasons is inferred (the native probes may overwrite each other); the general
    /// "conditions not met" covers everything else, as help05 does.</summary>
    public RefusalReason ActivationRefusal(int side, DuelZone zone, int index)
    {
        if (!TryCaptureCardTarget(side, zone, index, out var source) || !TryResolveCardTarget(source, out int slot, out var card) ||
            card.IsMonster)
            return RefusalReason.None;
        if (side != ActivePlayer || Phase is not (DuelPhase.Main or DuelPhase.Battle))
            return RefusalReason.NotActivationTiming;
        if (SpellTrapsLocked || card.ClassCode == 21 && TrapsCannotBeActivated(side))
            return RefusalReason.ActivationBlockedByEffect;
        if (zone == DuelZone.SpellTrap && slot is >= 0 and < 5 && SpellFaceDown[side, slot] &&
            (card.ClassCode == 21 || card.IsQuickPlay || !SetSpellReady(side, slot)) && spellSetTurn[side, slot] >= Turn)
            return RefusalReason.SetThisTurn;
        if (zone == DuelZone.Hand && card.ClassCode == 22 && HandSpellsMustBeSet)
            return RefusalReason.ActivationBlockedByEffect;
        if (Phase == DuelPhase.Battle && card.ClassCode == 22 && !card.IsQuickPlay)
            return RefusalReason.NormalSpellInBattlePhase;
        if (zone == DuelZone.Hand && !FieldSpellRules.Supports(card.Id) && FirstFreeSpellZone() < 0)
            return RefusalReason.SpellTrapZoneFull;
        return RefusalReason.ActivationConditionsNotMet;
    }

    /// <summary>The reason a monster in the active player's hand could not be summoned or Set.</summary>
    public RefusalReason SummonRefusal(int index)
    {
        if (index < 0 || index >= Hand.Count || !Hand[index].IsMonster) return RefusalReason.None;
        if (Phase == DuelPhase.Battle) return RefusalReason.SummonInBattlePhase;
        if (Phase != DuelPhase.Main || NormalSummonRules.RequiresSpecialSummon(Hand[index])) return RefusalReason.None;
        if (summoned) return RefusalReason.NormalSummonUsed;
        if (SummonsLocked(ActivePlayer)) return RefusalReason.SummonBlockedByEffect;
        if (HasInsufficientNormalSummonTributes(index)) return RefusalReason.TributeRequired;
        if (NormalTributesFor(ActivePlayer, Hand[index]) == 0 && FirstFreeMonsterZone() < 0) return RefusalReason.MonsterZoneFull;
        return RefusalReason.None;
    }

    /// <summary>The reason an own face-up monster could not change position or attack now.</summary>
    public RefusalReason MonsterRefusal(int slot)
    {
        int side = ActivePlayer;
        if (slot is < 0 or >= 5 || Monsters[side, slot] is not Card card) return RefusalReason.None;
        if (Phase == DuelPhase.Main)
            return MonsterFaceDown[side, slot] && SummonsLocked(side) ? RefusalReason.SummonBlockedByEffect :
                changedPosition[side, slot] ? RefusalReason.PositionAlreadyChanged :
                IsPositionLocked(card) || PositionsLocked(side) || PositionHeldByCards(side, slot) ? RefusalReason.PositionBlockedByEffect : RefusalReason.None;
        if (Phase != DuelPhase.Battle) return RefusalReason.None;
        if (BlockedByDefense(side, slot, card) || MonsterFaceDown[side, slot]) return RefusalReason.PositionChangeInBattlePhase;
        if (HasDeclaredAttack(side, slot) && !AllowsQueuedAttackUse(side, slot, card, declared: false))
            return RefusalReason.AlreadyAttacked;
        if (AttackRestrictedByContinuousSpells(side, card) || CannotAttack(card))
            return RefusalReason.AttackBlockedByEffect;
        int cost = AttackLifeCost(side, slot, card);
        if (cost > 0 && cost >= Life[side]) return RefusalReason.NotEnoughLifePoints;
        return RefusalReason.None;
    }
}
