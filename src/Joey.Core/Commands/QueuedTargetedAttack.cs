using Joey.Cards;
namespace Joey.Core;

public sealed partial class Duel
{
    private const ushort KineticSoldier = 1253;
    private const ushort MadSwordBeast = 1341;
    private const ushort HayabusaKnight = 1336;
    private const ushort InsectSoldiersOfTheSky = 477;
    private const int WarriorType = 15;
    private const int WindAttribute = 6;

    // Roles are not player numbers: 0 attacker, 1 defender. These are
    // reserved transient card records, NOT an additional action queue.
    private sealed record BattleReservation(CardTarget Target, int Slot, Card Card, bool Defense)
    {
        public bool Detached { get; set; }
        public bool WasFlipped { get; set; }
    }
    private readonly BattleReservation?[] queuedBattleRemoved = new BattleReservation?[2];
    private readonly HashSet<CardTarget> queuedBattleEquipmentRemovals = [];
    private readonly Queue<DuelCommand> queuedBattlePostRemovalEffects = new();
    private sealed record BattleRevealReservation(BattleReservation Attacker, BattleReservation Defender, int Turn)
    {
        public bool FlipCalculated { get; set; }
        public bool FlipOpened { get; set; }
    }
    private BattleRevealReservation? queuedBattleReveal;



    private static bool IsBattleFlipPilot(Card card) => card.IsMonster && CardRegistry.For(card.Id) is FlipMonster;


    internal bool HasDeclaredAttack(int side, int slot) => attackDeclarations[side, slot] != 0;

    private void RecordBattleAttack(int side, int slot, Card attacker)
    {
        attackDeclarations[side, slot]++;
        firstBattleAttacker ??= attacker;
    }

    private bool AllowsQueuedAttackUse(int side, int slot, Card attacker, bool declared) =>
        declared ? HasDeclaredAttack(side, slot) :
            attackDeclarations[side, slot] < (attacker.Id == HayabusaKnight ? 2 : 1);

    public bool TryQueueTargetedAttack(int attackerSlot, int defenderSlot, out string message,
        ActionOrigin origin = ActionOrigin.Player) =>
        TryQueueTargetedAttack(attackerSlot, defenderSlot, out message, out _, origin);

    private bool TryQueueTargetedAttack(int attackerSlot, int defenderSlot, out string message,
        out bool unsupported, ActionOrigin origin)
    {
        unsupported = false;
        message = "Choose a legal targeted attack with an idle queue.";
        if (primitiveActionQueue is not { IsBusy: false } queue || ActionsBlocked ||
            PendingEndDiscards != 0 || !CanAttack(attackerSlot) ||
            !TryCaptureCardTarget(ActivePlayer,DuelZone.Monster,attackerSlot,out var attacker) ||
            !TryCaptureCardTarget(1-ActivePlayer,DuelZone.Monster,defenderSlot,out var defender)) return false;
        if (!TryPlanTargetedAttack(attacker,defender,out _,out _,out unsupported))
        {
            if (unsupported) message = "Targeted attack is outside the supported queued battle configurations" +
                (UnsupportedBattleBlocker(ActivePlayer, attackerSlot, defenderSlot) is { } blocker ? $": {blocker}." : ".");
            unsupported &= !HasDeclaredAttack(ActivePlayer, attackerSlot);
            return false;
        }
        queue.Enqueue(WithAttackCost(ActivePlayer, attackerSlot, Monsters[ActivePlayer, attackerSlot]!, attacker,
            new DeclareTargetedAttackCommand(ActivePlayer,attacker,defender)),origin);
        message="Targeted attack admitted.";
        return true;
    }

    private bool TryPlanTargetedAttack(CardTarget attacker,CardTarget defender,
        out BattleReservation a,out BattleReservation b,out bool unsupported,bool declared = false,bool checkCost = true)
    {
        a=null!; b=null!;
        unsupported=false;
        int p=attacker.Side, e=defender.Side;
        if (p!=ActivePlayer || e!=1-p || attacker.Zone!=DuelZone.Monster || defender.Zone!=DuelZone.Monster ||
            GameOver || Phase!=DuelPhase.Battle || queuedBattleReveal is not null || queuedBattleRemoved.Any(x=>x is not null) ||
            !TryResolveCardTarget(attacker,out int s,out var ac) ||
            !TryResolveCardTarget(defender,out int t,out var bc) ||
            !AllowsQueuedAttackUse(p, s, ac, declared) || MonsterFaceDown[p,s] || BlockedByDefense(p,s,ac) ||
            AttackRestrictedByContinuousSpells(p, ac) || CannotAttack(ac) || !declared && AttacksTooSoon(ac) ||
            !MayAttackTarget(p, s, ac, e, t) || checkCost && !declared && !CanPayAttackCost(p, s, ac))
            return false;
        unsupported = (MonsterFaceDown[e,t] && !DefensePosition[e,t]) ||
            !IsSupportedBattleField(p,s,t);
        if (unsupported) return false;
        a=new(attacker,s,ac,false);
        b=new(defender,t,bc,DefensePosition[e,t]);
        return true;
    }

    private CommandResult ExecuteQueuedTargetedAttack(DeclareTargetedAttackCommand command,IActionCommandSink followups)
    {
        if(!TryResolveCardTarget(command.Attacker,out _,out _) || !TryResolveCardTarget(command.Defender,out _,out _))
            return new(CommandOutcome.Skipped,"Declared combatant gone.");
        if(followups is not IActionBatchSink { PendingCount:0 } queue ||
            // The attack cost was checked on admission and already paid (PayAttackCost).
            !TryPlanTargetedAttack(command.Attacker,command.Defender,out var a,out var b,out _,checkCost:false))
            return new(CommandOutcome.Rejected,"Targeted battle no longer satisfies pilot restrictions.");
        if (LinkAttackerToHalvingCards(a.Target.Side, a.Slot))
            TryPlanTargetedAttack(command.Attacker,command.Defender,out a,out b,out _,checkCost:false);

        RecordBattleAttack(a.Target.Side, a.Slot, a.Card);
        if (TryOpenAttackWindow(command.Side, command.Attacker, command.Defender, queue))
            return new(CommandOutcome.Applied, "Targeted attack declared; response window follows.")
                { TargetedAttack = new(a.Target, b.Target, a.Slot, b.Slot) };
        var calculation = EnqueueTargetedBattleResolution(a, b, queue);
        return new(CommandOutcome.Applied) { TargetedAttack=new(a.Target,b.Target,a.Slot,b.Slot), BattleCalculation=calculation };
    }

    private BattleCalculationObservation? EnqueueTargetedBattleResolution(BattleReservation a, BattleReservation b, IActionBatchSink queue)
    {
        if (MonsterFaceDown[b.Target.Side,b.Slot])
        {
            // A face-down monster whose effect replaces the battle (Kiseitai, Blast Sphere): no reveal, no damage.
            if (DefensePosition[b.Target.Side,b.Slot] && Overrides(b.Card, nameof(EffectMonster.OnAttackedFaceDown)) &&
                CardRegistry.For(b.Card.Id) is EffectMonster attacked && attacked.OnAttackedFaceDown(FieldContext(b.Card, b.Target.Side, b.Slot) with
                    { BattleAttacker = Monster(a.Target.Side, a.Slot, a.Card) }).ToList() is { Count: > 0 } replaced)
            {
                queue.Enqueue(new ShowCardEffectCommand(b.Target.Side, b.Target));
                queue.ScheduleContinuation(_ => RunSteps(b.Card, replaced.GetEnumerator()));
                return null;
            }
            // Reveal is a separate operation after the declaration gate.
            // Never turn this into a Flip Summon or invoke its triggers.
            queuedBattleReveal=new(a,b,Turn);
            queue.Enqueue(new RevealBattleDefenderCommand(b.Target.Side,a.Target,b.Target));
            return null;
        }
        return QueuePlainBattleOutcome(a,b,queue);
    }

    private bool IsSupportedBattleField(int attackerSide,int source,int target) => IsConsistentBattleField();

    private bool ValidateBattleReveal(BattleRevealReservation reserved,bool faceDown,bool allowEnded=false)
    {
        var a=reserved.Attacker; var b=reserved.Defender;
        int p=a.Target.Side,e=b.Target.Side;
        return Turn==reserved.Turn && ActivePlayer==p && Phase==DuelPhase.Battle && (allowEnded || !GameOver) &&
            TryResolveCardTarget(a.Target,out int source,out var ac) && source==a.Slot && ReferenceEquals(ac,a.Card) &&
            TryResolveCardTarget(b.Target,out int target,out var bc) && target==b.Slot && ReferenceEquals(bc,b.Card) &&
            HasDeclaredAttack(p, source) && !MonsterFaceDown[p,source] && !BlockedByDefense(p,source,ac) &&
            MonsterFaceDown[e,target]==faceDown && DefensePosition[e,target] &&
            IsSupportedBattleField(p,source,target);
    }

    private CommandResult RevealQueuedBattleDefender(RevealBattleDefenderCommand command,IActionCommandSink followups)
    {
        if (queuedBattleReveal is not { } reserved || reserved.Attacker.Target!=command.Attacker ||
            reserved.Defender.Target!=command.Defender || followups is not IActionBatchSink { PendingCount:0 } queue)
            return new(CommandOutcome.Rejected,"No matching reserved battle reveal.");
        if (!ValidateBattleReveal(reserved,faceDown:true))
            throw new InvalidOperationException("Reserved battle reveal changed.");
        int slot=reserved.Defender.Slot;
        MonsterFaceDown[command.Side,slot]=false;
        MonsterWasFlipped[command.Side,slot]=true;
        queue.Enqueue(new ResolveRevealedBattleCommand(command.Attacker.Side,command.Attacker,command.Defender));
        return new(CommandOutcome.Applied);
    }

    private CommandResult ResolveQueuedRevealedBattle(ResolveRevealedBattleCommand command,IActionCommandSink followups)
    {
        if (queuedBattleReveal is not { } reserved || reserved.Attacker.Target!=command.Attacker ||
            reserved.Defender.Target!=command.Defender || followups is not IActionBatchSink { PendingCount:0 } queue)
            return new(CommandOutcome.Rejected,"No matching reserved revealed battle.");
        if (!ValidateBattleReveal(reserved,faceDown:false))
            throw new InvalidOperationException("Reserved revealed combatant changed.");
        BattleCalculationObservation calculation;
        if (IsBattleFlipPilot(reserved.Defender.Card))
        {
            // Keep the marked card present until damage and FLIP finish.
            var (observation, delta) = CalculateTargetedBattle(reserved.Attacker, reserved.Defender);
            calculation = observation;
            reserved.FlipCalculated=true;
            queuedBattleRemoved[1]=delta>0?reserved.Defender:null;
            // Native order for an attacked FLIP monster: 031, 03C (record only), damage, the FLIP, then 07C.
            var flipBatch = new List<DuelCommand>();
            if (delta > 0) flipBatch.Add(new SnapshotBattleRemovalCommand(reserved.Defender.Target.Side, reserved.Defender.Target, 1) { RecordOnly = true });
            flipBatch.AddRange(TargetedBattleDamage(reserved.Attacker, reserved.Defender, delta));
            queue.EnqueueBatch(flipBatch);
            var defender = reserved.Defender.Target;
            queue.Enqueue(new RunBattleFlipCommand(defender.Side, defender));
        }
        else
        {
            queuedBattleReveal=null;
            calculation = QueuePlainBattleOutcome(reserved.Attacker,reserved.Defender,queue);
        }
        return new(CommandOutcome.Applied) { BattleCalculation = calculation };
    }

    // The attacked FLIP monster's effect, after damage; then the battle removal finishes.
    private CommandResult RunBattleFlip(RunBattleFlipCommand command, IActionCommandSink followups)
    {
        if (queuedBattleReveal is not { FlipCalculated: true, FlipOpened: false } reserved ||
            reserved.Defender.Target != command.Defender || CardRegistry.For(reserved.Defender.Card.Id) is not FlipMonster flipper)
            return new(CommandOutcome.Rejected, "No matching calculated battle FLIP.");
        reserved.FlipOpened = true;
        var finish = new FinishBattleFlipCommand(command.Side, command.Defender);
        if (GameOver || FlipEffectsNegated || !TryResolveCardTarget(command.Defender, out int slot, out var card))
        {
            followups.Enqueue(finish);
            return new(CommandOutcome.Applied);
        }
        var steps = flipper.OnFlip(FieldContext(card, command.Side, slot)).GetEnumerator();
        followups.ScheduleContinuation(_ => RunSteps(card, steps, () => new([finish])));
        return new(CommandOutcome.Applied);
    }

    private bool IsQueuedBattleMarked(int side,int slot) =>
        queuedBattleReveal is { FlipCalculated:true } reserved &&
        queuedBattleRemoved[1] is { } marked && marked.Target==reserved.Defender.Target &&
        marked.Target.Side==side && marked.Slot==slot &&
        ReferenceEquals(Monsters[side,slot],marked.Card);

    private CommandResult FinishQueuedBattleFlip(FinishBattleFlipCommand command,IActionCommandSink followups)
    {
        if (queuedBattleReveal is not { FlipCalculated:true, FlipOpened:true } reserved ||
            reserved.Defender.Target!=command.Defender || followups is not IActionBatchSink { PendingCount:0 } queue)
            return new(CommandOutcome.Rejected,"No matching opened battle FLIP.");
        // The FLIP may have moved the marked defender itself (e.g. back to the hand or deck).
        if (queuedBattleRemoved[1] is { } moved && !ReferenceEquals(Monsters[moved.Target.Side, moved.Slot], moved.Card))
        {
            // The native 07C is still recorded for a monster whose FLIP returned it to the Deck (esgota-cartas-2 record 445, Morphing Jar #2).
            // Not when its own effect destroyed it (Cyber Jar, chainlink 138-195: 03C and no 07C); only when it left another way.
            if (!graves.Any(pile => pile.Any(c => ReferenceEquals(c, moved.Card))))
                queue.Enqueue(new FinishBattleRemovalCommand(command.Side, moved.Target, 1) { RecordOnly = (moved.Slot, moved.Card.Id) });
            queuedBattleRemoved[1]=null;
        }
        queuedBattleReveal=null;
        // Dimensional Warrior on either side of the battle: both battlers are removed from play after it (0058CC00).
        bool banishBoth = BanishesBattlers(reserved.Attacker, reserved.Attacker.Target.Side) ||
            BanishesBattlers(reserved.Defender, reserved.Defender.Target.Side);
        var batch = new List<DuelCommand>();
        bool defenderRemoved = false;
        if (queuedBattleRemoved[1] is { } marked)
        {
            queuedBattleRemoved[1] = marked = marked with { Defense = DefensePosition[marked.Target.Side, marked.Slot] };
            batch.Add(new DetachBattleRemovalCommand(command.Side, marked.Target, 1));
            PlanBattleRemoval(marked, 1, batch, reserved.Attacker, banishBoth);
            defenderRemoved = true;
        }
        if (banishBoth && !GameOver)
        {
            batch.Add(new BanishCommand(reserved.Attacker.Target.Side, reserved.Attacker.Target));
            if (!defenderRemoved) batch.Add(new BanishCommand(reserved.Defender.Target.Side, reserved.Defender.Target));
        }
        if (batch.Count > 0) queue.EnqueueBatch(batch);
        return new(CommandOutcome.Applied);
    }

    private (NativeAiStats Attacker, NativeAiStats Defender) TargetedBattleStats(int attackerSide, int source, int target)
    {
        int defenderSide = 1 - attackerSide;
        var attacker = Monsters[attackerSide, source]!;
        var defender = Monsters[defenderSide, target]!;
        var defenderStats = EquipmentStats(defenderSide, target, BattleStatBonus(defender, attacker, attacking: false));
        // Before the battle is calculated (previews, the CPU) the cut is counted here; once applied it is a modifier.
        if (CardEffects.Behavior(attacker).AttackedMonsterAttackReduction is > 0 and int cut && !FlipEffectsNegated &&
            Modifier<AttackCutModifier>(defender)?.Turn != Turn)
            defenderStats = defenderStats with { Attack = Math.Max(0, defenderStats.Attack - cut) };
        var attackerStats = EquipmentStats(attackerSide, source, BattleStatBonus(attacker, defender, attacking: true));
        // An Equip Card rider adds part of the target's ATK while the equipped monster attacks (Metalmorph).
        foreach (var link in equipment)
            if (ReferenceEquals(link.TargetCard, attacker) && ReferenceEquals(Spells[link.Owner, link.SourceZone], link.Card) &&
                !SpellFaceDown[link.Owner, link.SourceZone] && !CardEffectsNegated(link.Card, link.Owner) &&
                CardRegistry.For(link.Card.Id).EquippedAttackerBonus(defenderStats.Attack) is not 0 and int gain)
                attackerStats = attackerStats with { Attack = Math.Max(0, attackerStats.Attack + gain) };
        return (attackerStats, defenderStats);
    }

    internal (int Attack, int Difference) QueuedTargetedBattlePower(int attackerSide, int source, int target)
    {
        var (attacker, defender) = TargetedBattleStats(attackerSide, source, target);
        return (attacker.Attack, attacker.Attack -
            (DefensePosition[1 - attackerSide, target] ? defender.Defense : defender.Attack));
    }

    private BattleActorObservation CaptureBattleActor(CardTarget target, int slot, Card card, NativeAiStats stats) =>
        new(target, card.Id, card.Index, slot, DefensePosition[target.Side, slot],
            MonsterFaceDown[target.Side, slot], stats.Attack, stats.Defense);

    private (BattleCalculationObservation Observation, int Difference) CalculateTargetedBattle(BattleReservation a, BattleReservation b)
    {
        MarkBattlePhaseEndDestruction(a.Card, b.Card);
        MarkBattlePhaseEndDestruction(b.Card, a.Card);
        // Rocket Warrior: the monster it attacks keeps the ATK cut until the end of the turn.
        if (CardEffects.Behavior(a.Card).AttackedMonsterAttackReduction is > 0 and int cut && !FlipEffectsNegated &&
            Modifier<AttackCutModifier>(b.Card)?.Turn != Turn)
        {
            AddStat(b.Card, -cut, 0, untilEndOfTurn: true);
            SetModifier(b.Card, new AttackCutModifier(Turn));
        }
        var (attacker, defender) = TargetedBattleStats(a.Target.Side, a.Slot, b.Slot);
        int delta = attacker.Attack - (DefensePosition[b.Target.Side, b.Slot] ? defender.Defense : defender.Attack);
        return (new(CaptureBattleActor(a.Target, a.Slot, a.Card, attacker),
            CaptureBattleActor(b.Target, b.Slot, b.Card, defender), delta, null), delta);
    }

    // An equipment rider marks the monster battling the equipped one (Sword of Dragon's Soul).
    private void MarkBattlePhaseEndDestruction(Card equipped, Card opponent)
    {
        foreach (var link in equipment)
            if (ReferenceEquals(link.TargetCard, equipped) && IsTrackedBattleEquipment(link) &&
                CardRegistry.For(link.Card.Id).DestroysBattleOpponentAtBattlePhaseEnd(CardEffects.Info(opponent)))
                SetModifier(opponent, new BattlePhaseEndDestructionModifier(Turn));
    }

    private static NativeAiAttributeDelta BattleStatBonus(Card card, Card opponent, bool attacking) => card.Id switch
    {
        KineticSoldier when opponent.ClassCode == WarriorType => new(2000, 2000),
        InsectSoldiersOfTheSky when attacking && opponent.Properties >> 29 == WindAttribute => new(1000, 0),
        _ => default
    };

    private DuelCommand[] TargetedBattleDamage(BattleReservation attacker, BattleReservation defender, int difference)
    {
        bool noAttackerDamage = CardEffects.Behavior(attacker.Card).TakesNoBattleDamage, noDefenderDamage = CardEffects.Behavior(defender.Card).TakesNoBattleDamage;
        var raw = RawTargetedBattleDamage(attacker, defender, difference);
        return noAttackerDamage || noDefenderDamage || BattleDamagePrevented(0) || BattleDamagePrevented(1)
            ? [.. raw.Where(c => c is not DamageCommand d || !(d.Side == attacker.Target.Side && noAttackerDamage ||
                d.Side == defender.Target.Side && noDefenderDamage || BattleDamagePrevented(d.Side)))]
            : raw;
    }

    private DuelCommand[] RawTargetedBattleDamage(BattleReservation attacker, BattleReservation defender, int difference)
    {
        int side = attacker.Target.Side;
        int amount = Math.Min(Math.Abs(difference), ushort.MaxValue);
        if (amount == 0) return [];
        if (difference < 0) return [new DamageCommand(side, amount) { AffectedCombatantSlot = attacker.Slot, Battle = true, Inflictor = defender.Card }];
        if (!defender.Defense)
            return [new DamageCommand(defender.Target.Side, amount) { AffectedCombatantSlot = defender.Slot, Battle = true, Inflictor = attacker.Card }];

        bool damageDefender = attacker.Card.Id == MadSwordBeast;
        bool damageAttacker = false;
        foreach (var equip in equipment)
        {
            if (!ReferenceEquals(equip.TargetCard, attacker.Card) || equip.TargetPlayer != side ||
                equip.TargetZone != attacker.Slot || !EquipmentRules.GrantsPiercing(equip.Card.Id) ||
                !IsTrackedBattleEquipment(equip)) continue;
            if (equip.Owner == side) damageDefender = true;
            else damageAttacker = true;
        }
        if (damageDefender && damageAttacker)
            return [
                new DamageCommand(1 - side, amount) { DeferDuelResult = true, Battle = true, Inflictor = attacker.Card },
                new DamageCommand(side, amount) { DeferDuelResult = true, Battle = true },
                new FinishJointDamageCommand(side)
            ];
        if (damageDefender) return [new DamageCommand(1 - side, amount) { Battle = true, Inflictor = attacker.Card }];
        return damageAttacker ? [new DamageCommand(side, amount) { Battle = true }] : [];
    }

    private BattleCalculationObservation QueuePlainBattleOutcome(BattleReservation a,BattleReservation b,IActionBatchSink queue)
    {
        int p=a.Target.Side,e=b.Target.Side;
        var (calculation, delta) = CalculateTargetedBattle(a, b);
        int atk = calculation.Attacker.Attack;
        bool removeA=!b.Defense && (delta<0 || delta==0 && atk>0);
        bool removeB=delta>0 || !b.Defense && delta==0 && atk>0;
        var damage = TargetedBattleDamage(a, b, delta);
        int damaged = delta < 0 ? p : e;
        int amount = damage.OfType<DamageCommand>().FirstOrDefault(command => command.Side == damaged)?.Amount ?? 0;
        var effect = BattleEffectAfterDamage(delta < 0 ? b.Card : a.Card, 1 - damaged, amount);
        // Native order: the damage number (031) comes first, then the removal snapshot (03C), the Life Points (043)
        // and only then the battle explosion (07C) of the destroyed monster. Probe 90 fixed 043 before 07C; the
        // chainlink replay (records 70-74, side 0 loses a 800-point battle) fixes 03C before 043.
        // The defender's "attacked" effect (Wall of Illusion) runs after the damage and before any removal; it is
        // skipped when the attacker itself is destroyed, because its planned removal would be stale.
        System.Collections.Generic.IEnumerator<EffectStep>? attacked = null;
        if (!removeA && effect.Length == 0 && CardRegistry.For(b.Card.Id) is EffectMonster reactor &&
            !FlipEffectsNegated && reactor.OnAttacked(FieldContext(b.Card, e, b.Slot) with { BattleAttacker = Monster(p, a.Slot, a.Card) }) is { } found &&
            found.GetEnumerator() is { } steps && steps.MoveNext())
            attacked = Prepend(steps);
        var removals = new List<DuelCommand>();
        // The 03C only records the removal: the monster stays on the field through the damage (043) and its response
        // window, and leaves with the battle explosion (07C), as in the original (chainlink and jam captures).
        if (removeA) removals.Add(new SnapshotBattleRemovalCommand(p, a.Target, 0) { RecordOnly = true });
        if (removeB) removals.Add(new SnapshotBattleRemovalCommand(e, b.Target, 1) { RecordOnly = true });
        int snapshots = removals.Count;
        if (effect.Length == 0 && attacked is null) removals.AddRange(damage);
        // The damage response window (Numinous Healer, Attack and Receive) opens between the Life Points (043) and the
        // battle explosion (07C): jam replay records 500-509.
        int beforeRemoval = removals.Count;
        // Dimensional Warrior (0058CC00): after the damage both battlers are removed from play, each side's in turn
        // from the turn player's: a destroyed one instead of going to the Graveyard, a survivor from the field.
        bool banishBoth = BanishesBattlers(a, p) || BanishesBattlers(b, e);
        if (removeA) PlanBattleRemoval(a, 0, removals, removeB ? null : b, banishBoth);
        if (removeB) PlanBattleRemoval(b, 1, removals, removeA ? null : a, banishBoth);
        if (banishBoth)
        {
            if (!removeA) removals.Add(new BanishCommand(p, a.Target));
            if (!removeB) removals.Add(new BanishCommand(e, b.Target));
        }
        int guardIndex = effect.Length == 0 && attacked is null && damage.Length != 0 && !GameOver
            ? hands[damaged].FindIndex(card => CardEffects.Behavior(card).CancelsBattleDamageFromHand) : -1;
        if (guardIndex >= 0 && damage.OfType<DamageCommand>().Any(d => d.Side == damaged))
        {
            // Kuriboh (jam-era exodia2 624-630): 03C, then the player may discard it, and without it the damage (043) is skipped.
            var guard = hands[damaged][guardIndex];
            bool cancelled = false;
            IEnumerable<EffectStep> Ask()
            {
                var confirm = new Joey.Cards.Confirm(damaged);
                yield return confirm;
                cancelled = confirm.Accepted;
                if (cancelled && hands[damaged].FindIndex(card => ReferenceEquals(card, guard)) is >= 0 and int at)
                    yield return new Joey.Cards.Discard(new ZoneCard(damaged, CardZone.Hand, at, CardEffects.Info(guard)));
            }
            var restAfter = removals.Skip(beforeRemoval).ToList();
            queue.EnqueueBatch(removals.Take(beforeRemoval).Where(c => c is not DamageCommand and not FinishJointDamageCommand));
            queue.ScheduleContinuation(_ => RunSteps(guard, Ask().GetEnumerator(), () => cancelled
                ? new(restAfter)
                : new([.. damage, new ContinueAfterResponsesCommand(p, restAfter)])));
        }
        else if (effect.Length == 0 && attacked is null)
        {
            if (damage.Length != 0 && beforeRemoval < removals.Count && Life[damaged] > amount)
            {
                queue.EnqueueBatch(removals.Take(beforeRemoval).Append(new ContinueAfterResponsesCommand(p, removals.Skip(beforeRemoval).ToList())));
            }
            else queue.EnqueueBatch(removals);
        }
        else if (attacked is not null)
        {
            // Snapshot (03C) first, then the damage (043), then the defender's effect and the removal (07C): perdi-por-cartas 199-202.
            queue.EnqueueBatch([.. removals.Take(snapshots), .. damage]);
            var afterEffect = removals.Skip(snapshots).ToList();
            queue.ScheduleContinuation(_ => RunSteps(b.Card, attacked, () => new(afterEffect)));
        }
        else
        {
            // The removal snapshot (03C) still precedes the damage (043) and the effect that follows it (Drill Bug, jam replay 648-652).
            var rest = removals.Skip(snapshots).ToList();
            if (effect.OfType<ResolveBattleParasiteSearchCommand>().FirstOrDefault() is { } search)
            {
                // Drill Bug asks after its activation (072), before the battle explosion (07C).
                queue.EnqueueBatch([.. removals.Take(snapshots), .. damage, .. effect.Where(command => command != search)]);
                var source = delta < 0 ? b.Card : a.Card;
                queue.ScheduleContinuation(_ => AskParasiteSearch(source, search, rest));
            }
            else
            {
                queue.EnqueueBatch([.. removals.Take(snapshots), .. damage, .. effect]);
                if (rest.Count > 0) queue.ScheduleContinuation(_ => new(rest));
            }
        }
        queuedBattleRemoved[0]=removeA?a:null;
        queuedBattleRemoved[1]=removeB?b:null;
        return calculation with { PlannedDamage = damage.OfType<DamageCommand>().ToArray() };
    }

    // Re-yields an enumerator whose first element has already been read.
    private static System.Collections.Generic.IEnumerator<EffectStep> Prepend(System.Collections.Generic.IEnumerator<EffectStep> started)
    {
        IEnumerable<EffectStep> Run() { yield return started.Current; while (started.MoveNext()) yield return started.Current; }
        return Run().GetEnumerator();
    }

    private bool BanishesBattlers(BattleReservation battler, int side) =>
        CardRegistry.For(battler.Card.Id) is MonsterCard { BanishesBattlersAfterDamage: true } && !CardEffectsNegated(battler.Card, side);

    private void PlanBattleRemoval(BattleReservation removed, int role, List<DuelCommand> batch, BattleReservation? survivor,
        bool banish = false)
    {
        if (!TryPlanRemovalLinks(removed.Target.Side, removed.Slot, out var links))
            throw new InvalidOperationException("Reserved battle removal links changed.");
        batch.Add(new FinishBattleRemovalCommand(removed.Target.Side, removed.Target, role) { Banish = banish });
        foreach (var link in links)
        {
            if (link is not DestroyCommand { Target.Zone: DuelZone.SpellTrap } equipmentDestroy)
                throw new InvalidOperationException("Unexpected link in the ordinary battle pilot.");
            queuedBattleEquipmentRemovals.Add(equipmentDestroy.Target);
            batch.Add(equipmentDestroy);
        }
        // A survivor that acts on its victim when the Battle Phase ends (Red-Moon Baby) remembers it.
        if (survivor is not null && Overrides(survivor.Card, nameof(MonsterCard.OnBattleVictimAtBattlePhaseEnd)))
            battleVictims.Add((survivor.Card, removed.Card, Turn));
        // 5A3812/5A39B6: a survivor that summons a token after a battle win is marked now.
        if (survivor is not null && CardEffects.Behavior(survivor.Card).EndPhaseTokenAfterBattleWin is { } token)
            SetModifier(survivor.Card, new BattleWinTokenModifier(token));
        if (survivor is not null && BattleDestructionStatChange(survivor.Card, removed.Card) != default &&
            TryResolveCardTarget(survivor.Target, out _, out _))
        {
            var loss = new ApplyBattleDestructionStatChangeCommand(survivor.Target.Side, survivor.Target,
                removed.Target with { Zone = DuelZone.Graveyard });
            queuedBattlePostRemovalEffects.Enqueue(loss);
            batch.Add(loss);
        }
    }

    private static NativeAiAttributeDelta BattleDestructionStatChange(Card survivor, Card destroyed)
    {
        var (attack, defense) = CardEffects.Behavior(destroyed).StatChangeForDestroyer;
        var (ownAttack, ownDefense) = CardEffects.Behavior(survivor).StatChangeOnDestroying;
        return new(attack + ownAttack, defense + ownDefense);
    }

    private void AdjustPersistentMonsterStats(Card card, NativeAiAttributeDelta delta) =>
        AddStat(card, delta.Attack, delta.Defense, untilEndOfTurn: false);

    private CommandResult ApplyBattleDestructionStatChange(ApplyBattleDestructionStatChangeCommand command)
    {
        if (!TryResolveCardTarget(command.Survivor, out int slot, out var card) ||
            MonsterFaceDown[command.Side, slot] || !TryResolveCardTarget(command.Destroyed, out _, out var destroyed))
            return new(CommandOutcome.Skipped, "The reserved battle victory no longer applies.");

        AdjustPersistentMonsterStats(card, BattleDestructionStatChange(card, destroyed));
        return new(CommandOutcome.Applied);
    }

    private CommandResult SnapshotQueuedBattleRemoval(SnapshotBattleRemovalCommand command)
    {
        if (command.RecordOnly)
        {
            var recorded = queuedBattleRemoved[command.Role];
            if (recorded is null || recorded.Target != command.Target || recorded.Detached ||
                !TryResolveCardTarget(recorded.Target, out int recordedSlot, out var recordedCard) ||
                recordedSlot != recorded.Slot || !ReferenceEquals(recordedCard, recorded.Card))
                return new(CommandOutcome.Rejected, "No matching reserved battle removal.");
            return new(CommandOutcome.Applied) { BattleRemoval = new(recorded.Target, recordedCard.Id, recordedSlot, command.Role) };
        }
        var detached = DetachQueuedBattleRemoval(new(command.Side, command.Target, command.Role));
        if (detached.Outcome != CommandOutcome.Applied) return detached;
        var done = queuedBattleRemoved[command.Role]!;
        return new(CommandOutcome.Applied) { BattleRemoval = new(done.Target, done.Card.Id, done.Slot, command.Role) };
    }

    // The monster leaves the field (the visual "disappearance", not the Graveyard arrival).
    private CommandResult DetachQueuedBattleRemoval(DetachBattleRemovalCommand command)
    {
        var r=queuedBattleRemoved[command.Role];
        if(r is null || r.Target!=command.Target || r.Detached)
            return new(CommandOutcome.Rejected,"No matching reserved battle removal.");
        if(!TryResolveCardTarget(r.Target,out int slot,out var card) ||
            slot!=r.Slot || !ReferenceEquals(card,r.Card))
        {
            // It left the field another way while the damage and its response window ran: nothing to destroy.
            queuedBattleRemoved[command.Role]=null;
            return new(CommandOutcome.Skipped,"The battle loser already left the field.");
        }
        r.WasFlipped = MonsterWasFlipped[command.Side, slot];
        ClearMonsterSlot(command.Side,slot,removeEquipment:false);
        r.Detached=true;
        // Existing visual event marks field disappearance, NOT GY arrival.
        MonsterDestroyed?.Invoke(new(command.Side,slot,card,false,r.Defense)
            { Cause = RemovalCause.BattleDestruction });
        return new(CommandOutcome.Applied);
    }

    private CommandResult FinishQueuedBattleRemoval(FinishBattleRemovalCommand command,IActionCommandSink followups)
    {
        if (command.RecordOnly is { } recorded)
            return new(CommandOutcome.Applied) { BattleRemoval = new(command.Target, recorded.ResourceId, recorded.Slot, command.Role) };
        var r=queuedBattleRemoved[command.Role];
        if(r is null)
            return new(CommandOutcome.Skipped,"The battle loser already left the field.");
        // The ordinary battle leaves the field here, with the explosion (07C); a FLIP defender was detached before.
        if(r.Target==command.Target && !r.Detached &&
            DetachQueuedBattleRemoval(new(command.Side,command.Target,command.Role)).Outcome!=CommandOutcome.Applied)
            return new(CommandOutcome.Skipped,"The battle loser already left the field.");
        r=queuedBattleRemoved[command.Role];
        if(r is null || r.Target!=command.Target || !r.Detached)
            return new(CommandOutcome.Rejected,"No detached combatant to send.");
        // Preserve the Card reference for effects triggered by its arrival.
        int owner = OwnerOr(r.Card, command.Side);
        if (GraveyardBanishes || command.Banish)
        {
            banished[owner].Add(r.Card); // removed from play: no Graveyard event
            CardBanished?.Invoke(new(owner, DuelZone.Monster, r.Card));
        }
        else
        {
            graves[owner].Add(r.Card);
            battleDestroyedTurn[r.Card] = Turn;
            RaiseEvent(new(DuelEventKind.MonsterSentToGraveyard, owner)
                {
                    ByBattle = true, Destroyed = true, Card = CardEffects.Info(r.Card), WasFlipped = r.WasFlipped,
                    FieldSide = r.Target.Side, WasInDefense = r.Defense,
                }, r.Card);
            RaiseCardSentEvent(owner, r.Card);
        }
        queuedBattleRemoved[command.Role]=null;
        return new(CommandOutcome.Applied) { BattleRemoval=new(r.Target,r.Card.Id,r.Slot,command.Role) };
    }
}
