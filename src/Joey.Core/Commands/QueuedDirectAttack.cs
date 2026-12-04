using Joey.Cards;
namespace Joey.Core;

public sealed partial class Duel
{
    /// <summary>Admit an attack against a field slot or -1 for a direct attack.
    /// Both pilots preserve their individual eligibility and revalidation.</summary>
    public bool TryQueueAttack(int attackerSlot, int defenderSlot, out string message,
        ActionOrigin origin = ActionOrigin.Player) =>
        TryQueueAttack(attackerSlot, defenderSlot, out message, out _, origin);

    /// <summary>Report a legal-looking declaration outside supported queued
    /// configurations without mutating or selecting a fallback.</summary>
    public bool TryQueueAttack(int attackerSlot, int defenderSlot, out string message,
        out bool unsupported, ActionOrigin origin = ActionOrigin.Player) => defenderSlot == -1
            ? TryQueueDirectAttack(attackerSlot, out message, out unsupported, origin)
            : TryQueueTargetedAttack(attackerSlot, defenderSlot, out message, out unsupported, origin);

    /// <summary>Opt-in direct battle pilot. An eligible response can coexist
    /// with supported bystanders on the attacker's field.</summary>
    public bool TryQueueDirectAttack(int slot, out string message, ActionOrigin origin = ActionOrigin.Player) =>
        TryQueueDirectAttack(slot, out message, out _, origin);

    private bool TryQueueDirectAttack(int slot, out string message, out bool unsupported, ActionOrigin origin)
    {
        unsupported = false;
        message = "Choose a legal direct attack with an idle queue.";
        if (primitiveActionQueue is not { IsBusy: false } queue || ActionsBlocked ||
            PendingEndDiscards != 0 || !CanAttackDirectly(slot) ||
            !TryCaptureCardTarget(ActivePlayer,DuelZone.Monster,slot,out var target)) return false;
        if (!TryPlanQueuedDirectAttack(target,out _,out _,out _,out unsupported))
        {
            if (unsupported) message = "Direct attack is outside the supported queued battle configurations" +
                (UnsupportedBattleBlocker(ActivePlayer, slot, null) is { } blocker ? $": {blocker}." : ".");
            unsupported &= !HasDeclaredAttack(ActivePlayer, slot);
            return false;
        }
        queue.Enqueue(WithAttackCost(ActivePlayer, slot, Monsters[ActivePlayer, slot]!, target,
            new DeclareDirectAttackCommand(ActivePlayer,target)),origin);
        message = "Direct attack admitted.";
        return true;
    }

    private bool TryPlanQueuedDirectAttack(CardTarget source,out int slot,out Card card,out int damage,
        out bool unsupported, bool declared = false) =>
        TryPlanQueuedDirectAttack(source, out slot, out card, out damage, out unsupported, out _, declared);

    private bool TryPlanQueuedDirectAttack(CardTarget source,out int slot,out Card card,out int damage,
        out bool unsupported, out NativeAiStats stats, bool declared = false, bool checkCost = true)
    {
        stats=default;
        damage=0;
        unsupported=false;
        if (!TryResolveCardTarget(source,out slot,out card)) return false;
        int side=source.Side;
        if (source.Zone!=DuelZone.Monster || side!=ActivePlayer || Phase!=DuelPhase.Battle ||
            GameOver || !AllowsQueuedAttackUse(side, slot, card, declared) ||
            MonsterFaceDown[side,slot] || BlockedByDefense(side,slot,card) ||
            !card.IsMonster || AttackRestrictedByContinuousSpells(side, card) || CannotAttack(card) ||
            checkCost && !declared && !CanPayAttackCost(side, slot, card) ||
            !DirectAttackAllowed(side,card))
            return false;
        unsupported = !SupportsQueuedDirectAttack(side, slot, card);
        if (unsupported) return false;
        stats=EquipmentStats(side,slot);
        damage=Math.Clamp(stats.Attack,0,ushort.MaxValue);
        return true;
    }

    private bool SupportsQueuedDirectAttack(int side, int slot, Card card) => IsConsistentBattleField();

    private CommandResult ExecuteQueuedDirectAttack(DeclareDirectAttackCommand attack,IActionCommandSink followups)
    {
        if (!TryResolveCardTarget(attack.Attacker,out _,out _))
            return new(CommandOutcome.Skipped,"Declared attacker occurrence gone.");
        if (followups is not IActionBatchSink { PendingCount: 0 } queue ||
            // The attack cost was checked on admission and already paid (PayAttackCost).
            !TryPlanQueuedDirectAttack(attack.Attacker,out int slot,out var card,out int damage,out _,out var stats,checkCost:false))
            return new(CommandOutcome.Rejected,"Direct attack no longer satisfies pilot restrictions.");
        if (LinkAttackerToHalvingCards(attack.Side, slot))
            TryPlanQueuedDirectAttack(attack.Attacker,out slot,out card,out damage,out _,out stats,checkCost:false);
        RecordBattleAttack(attack.Side, slot, card);
        if (TryOpenAttackWindow(attack.Side, attack.Attacker, null, followups))
            return new(CommandOutcome.Applied, "Direct attack declared; response window follows.")
                { DirectAttack = new(attack.Attacker, card.Id, slot, damage) };
        // Declaration owns the gate. Only the subsequent command changes LP.
        EnqueueDirectBattleDamage(card, attack.Side, damage, queue);
        return new(CommandOutcome.Applied)
        {
            DirectAttack=new(attack.Attacker,card.Id,slot,damage),
            BattleCalculation=new(CaptureBattleActor(attack.Attacker, slot, card, stats), null, null, damage)
        };
    }
}
