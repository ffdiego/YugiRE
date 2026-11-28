namespace Joey.Core;

public sealed partial class DemoDuel
{
    private const ushort KineticSoldier = 1253;
    private const ushort MadSwordBeast = 1341;
    private const ushort HayabusaKnight = 1336;
    private const ushort InsectSoldiersOfTheSky = 477;
    private const ushort ZombyraTheDark = 1523;
    private const int ZombyraAttackLossPerBattle = 200;
    private const int SlateWarriorStatChange = 500;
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
    private readonly Dictionary<Card, NativeAiAttributeDelta> persistentMonsterStats = new(ReferenceEqualityComparer.Instance);
    private sealed record BattleRevealReservation(BattleReservation Attacker, BattleReservation Defender, int Turn)
    {
        public bool FlipCalculated { get; set; }
        public bool FlipOpened { get; set; }
        public PendingCardSelection? Recovery { get; set; }
        public Dictionary<CardTarget,DuelZone> ExpectedEffectMoves { get; } = [];
        public ChangePositionByFlipCommand? ExpectedPositionChange { get; set; }
    }
    private BattleRevealReservation? queuedBattleReveal;
    private bool queuedBattleRemovalSelectionOpening;
    private PendingCardSelection? queuedBattleRemovalSelectionRequest;

    // Preserve the original pilot IDs alongside the audited Normal catalog.
    private static bool IsSupportedBattleBystander(Card card) => card.IsMonster &&
        (card.Id is 24 or 1351 or FlipEffectRules.PrincessOfTsurugi or DarkZebra or WickedWormBeast
            or KineticSoldier or MadSwordBeast or HayabusaKnight or InsectSoldiersOfTheSky or ZombyraTheDark
            or FlipEffectRules.SlateWarrior or FlipEffectRules.BiteShoes or GoblinAttackForce
            or FlipEffectRules.DarkEyesIllusionist or InvitationToADarkSleep ||
            NormalSummonRules.Category(card) == 0 && NormalMonsterCatalog.Contains(card.Id) ||
            CountedAttributeRules.ContainsKey(card.Id) || BattleDamageEffectRules.SupportsQueued(card.Id) ||
            Joey.Cards.ElementalAuraEffects.Supports(card.Id) ||
            IsStandbyLifeMonster(card));

    private static bool HasBattleRemovalDeckSelection(Card card) => card.IsMonster &&
        (CardSelectionRules.BattleRecruitAttribute(card.Id) is not null ||
            CardSelectionRules.BattleSameNameRecruiter(card.Id) ||
            CardSelectionRules.OnFieldToGraveyardFilter(card.Id) is not null);

    // Face-up Fusion with materials-only text, one-shot FLIP (Joey.Cards rule) or
    // a monster whose only effect is the implemented direct attack.
    private static bool IsBattleNeutralFaceUp(Card card) => card.IsMonster &&
        (FusionRules.IsFusionMonster(card) && Joey.Cards.BattleNeutralEffects.IsMaterialsOnlyFusionText(card.Description) ||
         Joey.Cards.BattleNeutralEffects.IsOneShotFlipText(card.Description) ||
         DirectAttackRules.AttacksThroughAnyMonster(card.Id));

    // Face-down monsters outside the combat have no active effect.
    private bool IsSupportedBattleBystanderAt(int side, int zone, Card card) =>
        IsSupportedBattleBystander(card) || MonsterFaceDown[side, zone] || IsBattleNeutralFaceUp(card);

    private static bool IsOrdinaryBattlePilot(Card card) =>
        IsSupportedBattleBystander(card) || HasBattleRemovalDeckSelection(card) ||
        card.IsMonster && card.Id == CardSelectionRules.SpearCretin;

    private static bool IsBattleFlipPilot(Card card) => card.IsMonster &&
        (card.Id is FlipEffectRules.Skelengel or FlipEffectRules.PenguinSoldier or FlipEffectRules.ManEaterBug
            or FlipEffectRules.HaneHane or FlipEffectRules.PrincessOfTsurugi
            or FlipEffectRules.MagicianOfFaith or FlipEffectRules.MaskOfDarkness or FlipEffectRules.SlateWarrior
            or FlipEffectRules.BiteShoes or FlipEffectRules.DarkEyesIllusionist ||
            HasQueuedDeckFlip(card.Id));

    private static bool HasQueuedDeckFlip(ushort id) =>
        id is FlipEffectRules.NeedleWorm or FlipEffectRules.HirosShadowScout or FlipEffectRules.MorphingJar;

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
        queue.Enqueue(new DeclareTargetedAttackCommand(ActivePlayer,attacker,defender),origin);
        message="Targeted attack admitted.";
        return true;
    }

    private bool TryPlanTargetedAttack(CardTarget attacker,CardTarget defender,
        out BattleReservation a,out BattleReservation b,out bool unsupported,bool declared = false)
    {
        a=null!; b=null!;
        unsupported=false;
        int p=attacker.Side, e=defender.Side;
        if (p!=ActivePlayer || e!=1-p || attacker.Zone!=DuelZone.Monster || defender.Zone!=DuelZone.Monster ||
            GameOver || Phase!=DemoPhase.Battle || queuedBattleReveal is not null || queuedBattleRemoved.Any(x=>x is not null) ||
            !TryResolveCardTarget(attacker,out int s,out var ac) ||
            !TryResolveCardTarget(defender,out int t,out var bc) ||
            !AllowsQueuedAttackUse(p, s, ac, declared) || MonsterFaceDown[p,s] || DefensePosition[p,s] ||
            AttackRestrictedByContinuousSpells(p, ac) || AttackRestrictedByMonster(ac))
            return false;
        unsupported = (MonsterFaceDown[e,t] && !DefensePosition[e,t]) ||
            !(IsOrdinaryBattlePilot(ac) || IsBattleNeutralFaceUp(ac)) || !(IsOrdinaryBattlePilot(bc) ||
                !MonsterFaceDown[e,t] && IsBattleNeutralFaceUp(bc) ||
                IsBattleFlipPilot(bc) && MonsterFaceDown[e,t] && DefensePosition[e,t]) ||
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
            !TryPlanTargetedAttack(command.Attacker,command.Defender,out var a,out var b,out _))
            return new(CommandOutcome.Rejected,"Targeted battle no longer satisfies pilot restrictions.");

        RecordBattleAttack(a.Target.Side, a.Slot, a.Card);
        if (HasQueuedAttackResponseTrap(command.Side))
        {
            queue.Enqueue(new OpenAttackResponseCommand(command.Side, command.Attacker, command.Defender,
                primitiveActionQueue?.Active?.Origin ?? ActionOrigin.Effect));
            return new(CommandOutcome.Applied, "Targeted attack declared; response follows.");
        }
        var calculation = EnqueueTargetedBattleResolution(a, b, queue);
        return new(CommandOutcome.Applied) { TargetedAttack=new(a.Target,b.Target,a.Slot,b.Slot), BattleCalculation=calculation };
    }

    private BattleCalculationObservation? EnqueueTargetedBattleResolution(BattleReservation a, BattleReservation b, IActionBatchSink queue)
    {
        if (MonsterFaceDown[b.Target.Side,b.Slot])
        {
            // Reveal is a separate operation after the declaration gate.
            // Never turn this into a Flip Summon or invoke its triggers.
            queuedBattleReveal=new(a,b,Turn);
            queue.Enqueue(new RevealBattleDefenderCommand(b.Target.Side,a.Target,b.Target));
            return null;
        }
        return QueuePlainBattleOutcome(a,b,queue);
    }

    private bool IsSupportedBattleField(int attackerSide,int source,int target)
    {
        if (!equipment.All(IsTrackedBattleEquipment)) return false;
        for (int side=0;side<2;side++)
        {
            if (!IsSupportedQueuedBattleFieldSpell(side)) return false;
            for (int z=0;z<5;z++)
            {
                if (!IsSupportedQueuedBattleBackRow(side,z)) return false;
                if (z != (side == attackerSide ? source : target) && Monsters[side,z] is { } other &&
                    !IsSupportedBattleBystanderAt(side,z,other)) return false;
            }
        }
        return true;
    }

    private bool ValidateBattleReveal(BattleRevealReservation reserved,bool faceDown,bool allowEnded=false)
    {
        var a=reserved.Attacker; var b=reserved.Defender;
        int p=a.Target.Side,e=b.Target.Side;
        return Turn==reserved.Turn && ActivePlayer==p && Phase==DemoPhase.Battle && (allowEnded || !GameOver) &&
            TryResolveCardTarget(a.Target,out int source,out var ac) && source==a.Slot && ReferenceEquals(ac,a.Card) &&
            TryResolveCardTarget(b.Target,out int target,out var bc) && target==b.Slot && ReferenceEquals(bc,b.Card) &&
            HasDeclaredAttack(p, source) && !MonsterFaceDown[p,source] && !DefensePosition[p,source] &&
            MonsterFaceDown[e,target]==faceDown && DefensePosition[e,target] &&
            (IsOrdinaryBattlePilot(ac) || IsBattleNeutralFaceUp(ac)) && (IsOrdinaryBattlePilot(bc) || IsBattleFlipPilot(bc)) &&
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
            queue.EnqueueBatch(TargetedBattleDamage(reserved.Attacker, reserved.Defender, delta));
            var defender = reserved.Defender.Target;
            queue.Enqueue(reserved.Defender.Card.Id switch
            {
                FlipEffectRules.Skelengel => new OpenBattleFlipDrawCommand(defender.Side, defender),
                FlipEffectRules.PrincessOfTsurugi => new ResolveBattleFlipDamageCommand(defender.Side, defender),
                FlipEffectRules.SlateWarrior => new ResolveSlateWarriorFlipCommand(defender.Side, defender),
                FlipEffectRules.MagicianOfFaith or FlipEffectRules.MaskOfDarkness =>
                    new OpenBattleFlipRecoveryCommand(defender.Side, defender),
                var id when HasQueuedDeckFlip(id) => new OpenBattleFlipDeckFlowCommand(defender.Side, defender),
                _ => new OpenBattleFlipTargetsCommand(defender.Side, defender)
            });
        }
        else
        {
            queuedBattleReveal=null;
            calculation = QueuePlainBattleOutcome(reserved.Attacker,reserved.Defender,queue);
        }
        return new(CommandOutcome.Applied) { BattleCalculation = calculation };
    }

    private void EnqueueOpposingSpellTrapDamage(int side, IActionCommandSink followups)
    {
        int count = SpellTrapWipeRules.CountOnSide(1 - side, Spells, FieldSpells);
        if (count > 0) followups.Enqueue(new DamageCommand(1 - side, count * 500));
    }

    private CommandResult ResolveQueuedBattleFlipDamage(ResolveBattleFlipDamageCommand command, IActionCommandSink followups)
    {
        if (queuedBattleReveal is not { FlipCalculated: true, FlipOpened: false } reserved ||
            reserved.Defender.Target != command.Defender || reserved.Defender.Card.Id != FlipEffectRules.PrincessOfTsurugi ||
            followups is not IActionBatchSink { PendingCount: 0 })
            return new(CommandOutcome.Rejected, "No matching calculated battle damage FLIP.");
        if (!ValidateBattleReveal(reserved, faceDown: false, allowEnded: true))
            throw new InvalidOperationException("Reserved battle FLIP changed before damage.");
        reserved.FlipOpened = true;
        if (!GameOver && !FlipEffectsNegated) EnqueueOpposingSpellTrapDamage(command.Side, followups);
        followups.Enqueue(new FinishBattleFlipCommand(command.Side, command.Defender));
        return new(CommandOutcome.Applied);
    }

    private static DemoFlipEffect? BattleTargetEffect(Card card) => card.Id switch
    {
        FlipEffectRules.PenguinSoldier => DemoFlipEffect.ReturnUpToTwo,
        FlipEffectRules.HaneHane => DemoFlipEffect.ReturnOne,
        FlipEffectRules.ManEaterBug => DemoFlipEffect.DestroyMonster,
        FlipEffectRules.BiteShoes => DemoFlipEffect.ChangeFaceUpPosition,
        FlipEffectRules.DarkEyesIllusionist => DemoFlipEffect.PreventMonsterAttack,
        _ => null
    };

    private bool HasQueuedBattleRecoveryChoice =>
        queuedBattleReveal is { FlipCalculated: true, FlipOpened: true, Recovery: { } request } &&
        ReferenceEquals(PendingCardSelection, request);

    private bool AllowsQueuedRecoveryPhase() => Phase == DemoPhase.Main ||
        HasQueuedBattleRecoveryChoice && queuedBattleReveal is { } battle &&
        ValidateBattleReveal(battle, faceDown: false);

    private CommandResult OpenQueuedBattleFlipRecovery(OpenBattleFlipRecoveryCommand command, IActionCommandSink followups)
    {
        if (queuedBattleReveal is not { FlipCalculated: true, FlipOpened: false } reserved ||
            reserved.Defender.Target != command.Defender ||
            CardSelectionRules.FlipGraveyardFilter(reserved.Defender.Card.Id) is null ||
            followups is not IActionBatchSink { PendingCount: 0 } || PendingCardSelection is not null)
            return new(CommandOutcome.Rejected, "No matching calculated battle recovery FLIP.");
        if (!ValidateBattleReveal(reserved, faceDown: false, allowEnded: true))
            throw new InvalidOperationException("Reserved battle FLIP changed before recovery.");

        reserved.FlipOpened = true;
        if (!GameOver)
            TriggerFlip(command.Side, reserved.Defender.Slot, reserved.Defender.Card, out _);
        reserved.Recovery = PendingCardSelection;
        if (reserved.Recovery is null)
            followups.Enqueue(new FinishBattleFlipCommand(command.Side, command.Defender));
        return new(CommandOutcome.Applied);
    }

    private bool HasQueuedBattleTargetChoice =>
        queuedBattleReveal is { FlipCalculated:true, FlipOpened:true } reserved &&
        BattleTargetEffect(reserved.Defender.Card) is { } effect &&
        PendingFlipTarget is { } pending && pending.Effect==effect &&
        pending.Owner==reserved.Defender.Target.Side && pending.SourceZone==reserved.Defender.Slot &&
        ReferenceEquals(pending.SourceCard,reserved.Defender.Card);

    private CommandResult OpenQueuedBattleFlipTargets(OpenBattleFlipTargetsCommand command,IActionCommandSink followups)
    {
        if (queuedBattleReveal is not { FlipCalculated:true, FlipOpened:false } reserved ||
            reserved.Defender.Target!=command.Defender || BattleTargetEffect(reserved.Defender.Card) is not { } effect ||
            followups is not IActionBatchSink { PendingCount:0 } ||
            PendingFlipTarget is not null)
            return new(CommandOutcome.Rejected,"No matching calculated battle target FLIP.");
        if (!ValidateBattleReveal(reserved,faceDown:false,allowEnded:true))
            throw new InvalidOperationException("Reserved battle FLIP changed before targets.");
        reserved.FlipOpened=true;
        if (GameOver || FlipEffectsNegated)
            followups.Enqueue(new FinishBattleFlipCommand(command.Side,command.Defender));
        else
            PendingFlipTarget=new(command.Side,reserved.Defender.Slot,reserved.Defender.Card,effect);
        return new(CommandOutcome.Applied);
    }

    private bool ValidateFinishedBattleEffectMoves(BattleRevealReservation reserved)
    {
        if (Turn!=reserved.Turn || ActivePlayer!=reserved.Attacker.Target.Side || Phase!=DemoPhase.Battle ||
            !IsSupportedBattleField(reserved.Attacker.Target.Side,reserved.Attacker.Slot,reserved.Defender.Slot))
            return false;
        foreach (var (target, destination) in reserved.ExpectedEffectMoves)
            if (!TryResolveCardTarget(target with { Zone = destination }, out _, out _)) return false;
        if (reserved.ExpectedPositionChange is { } position &&
            (!TryResolveCardTarget(position.Target, out int positionSlot, out _) ||
             MonsterFaceDown[position.Side, positionSlot] || DefensePosition[position.Side, positionSlot] != position.Defense))
            return false;

        foreach (var combatant in new[]{reserved.Attacker,reserved.Defender})
        {
            int side=combatant.Target.Side,slot=combatant.Slot;
            bool expectedDefense = reserved.ExpectedPositionChange is { } change && change.Target == combatant.Target
                ? change.Defense : combatant.Defense;
            if (reserved.ExpectedEffectMoves.ContainsKey(combatant.Target))
            {
                if (Monsters[side,slot] is not null) return false;
            }
            else if (!TryResolveCardTarget(combatant.Target,out int index,out var card) ||
                index!=slot || !ReferenceEquals(card,combatant.Card) || MonsterFaceDown[side,slot] ||
                DefensePosition[side,slot]!=expectedDefense ||
                (combatant==reserved.Attacker && !HasDeclaredAttack(side, slot)))
                return false;
        }
        return true;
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
        if (!(BattleTargetEffect(reserved.Defender.Card) is not null
            ? ValidateFinishedBattleEffectMoves(reserved)
            : ValidateBattleReveal(reserved,faceDown:false,allowEnded:true)))
            throw new InvalidOperationException("Reserved FLIP combatants changed before finish.");
        // A combatant destroyed by its own FLIP already reached the GY
        // by effect. Do not emit a second removal or a battle trigger.
        if (reserved.ExpectedEffectMoves.TryGetValue(reserved.Defender.Target,out var destination) &&
            destination==DuelZone.Graveyard)
            queuedBattleRemoved[1]=null;
        queuedBattleReveal=null;
        if (queuedBattleRemoved[1] is { } marked)
        {
            if (reserved.ExpectedPositionChange is { } change && change.Target == marked.Target)
                queuedBattleRemoved[1] = marked = marked with { Defense = change.Defense };
            var batch = new List<DuelCommand> { new SnapshotBattleRemovalCommand(command.Side, marked.Target, 1) };
            PlanBattleRemoval(marked, 1, batch, reserved.Attacker);
            queue.EnqueueBatch(batch);
        }
        return new(CommandOutcome.Applied);
    }

    private (NativeAiStats Attacker, NativeAiStats Defender) TargetedBattleStats(int attackerSide, int source, int target)
    {
        int defenderSide = 1 - attackerSide;
        var attacker = Monsters[attackerSide, source]!;
        var defender = Monsters[defenderSide, target]!;
        return (EquipmentStats(attackerSide, source, BattleStatBonus(attacker, defender, attacking: true)),
            EquipmentStats(defenderSide, target, BattleStatBonus(defender, attacker, attacking: false)));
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
        var (attacker, defender) = TargetedBattleStats(a.Target.Side, a.Slot, b.Slot);
        int delta = attacker.Attack - (DefensePosition[b.Target.Side, b.Slot] ? defender.Defense : defender.Attack);
        return (new(CaptureBattleActor(a.Target, a.Slot, a.Card, attacker),
            CaptureBattleActor(b.Target, b.Slot, b.Card, defender), delta, null), delta);
    }

    private static NativeAiAttributeDelta BattleStatBonus(Card card, Card opponent, bool attacking) => card.Id switch
    {
        KineticSoldier when opponent.ClassCode == WarriorType => new(2000, 2000),
        InsectSoldiersOfTheSky when attacking && opponent.Properties >> 29 == WindAttribute => new(1000, 0),
        _ => default
    };

    private DuelCommand[] TargetedBattleDamage(BattleReservation attacker, BattleReservation defender, int difference)
    {
        int side = attacker.Target.Side;
        int amount = Math.Min(Math.Abs(difference), ushort.MaxValue);
        if (amount == 0) return [];
        if (difference < 0) return [new DamageCommand(side, amount) { AffectedCombatantSlot = attacker.Slot }];
        if (!defender.Defense)
            return [new DamageCommand(defender.Target.Side, amount) { AffectedCombatantSlot = defender.Slot }];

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
                new DamageCommand(1 - side, amount) { DeferDuelResult = true },
                new DamageCommand(side, amount) { DeferDuelResult = true },
                new FinishJointDamageCommand(side)
            ];
        if (damageDefender) return [new DamageCommand(1 - side, amount)];
        return damageAttacker ? [new DamageCommand(side, amount)] : [];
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
        var removals = new List<DuelCommand>();
        if (removeA) removals.Add(new SnapshotBattleRemovalCommand(p, a.Target, 0));
        if (removeB) removals.Add(new SnapshotBattleRemovalCommand(e, b.Target, 1));
        if (effect is null) removals.AddRange(damage);
        if (removeA) PlanBattleRemoval(a, 0, removals, removeB ? null : b);
        if (removeB) PlanBattleRemoval(b, 1, removals, removeA ? null : a);
        if (effect is null)
            queue.EnqueueBatch(removals);
        else
        {
            queue.EnqueueBatch([.. damage, effect]);
            if (removals.Count != 0) queue.ScheduleContinuation(_ => new(removals));
        }
        queuedBattleRemoved[0]=removeA?a:null;
        queuedBattleRemoved[1]=removeB?b:null;
        return calculation;
    }

    private void PlanBattleRemoval(BattleReservation removed, int role, List<DuelCommand> batch, BattleReservation? survivor)
    {
        if (!TryPlanRemovalLinks(removed.Target.Side, removed.Slot, out var links))
            throw new InvalidOperationException("Reserved battle removal links changed.");
        batch.Add(new FinishBattleRemovalCommand(removed.Target.Side, removed.Target, role));
        foreach (var link in links)
        {
            if (link is not DestroyCommand { Target.Zone: DuelZone.SpellTrap } equipmentDestroy)
                throw new InvalidOperationException("Unexpected link in the ordinary battle pilot.");
            queuedBattleEquipmentRemovals.Add(equipmentDestroy.Target);
            batch.Add(equipmentDestroy);
        }
        if (CardSelectionRules.BattleSameNameLifeChange(removed.Card.Id, removed.Target.Side) is { } lifeChange)
        {
            DuelCommand effect = lifeChange.Delta > 0
                ? new HealCommand(lifeChange.Side, lifeChange.Delta)
                : new DamageCommand(lifeChange.Side, -lifeChange.Delta);
            queuedBattlePostRemovalEffects.Enqueue(effect);
            batch.Add(effect);
        }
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
        int loss = destroyed.Id == FlipEffectRules.SlateWarrior ? SlateWarriorStatChange : 0;
        int additionalAttackLoss = survivor.Id == ZombyraTheDark ? ZombyraAttackLossPerBattle : 0;
        return new(-loss - additionalAttackLoss, -loss);
    }

    private void AdjustPersistentMonsterStats(Card card, NativeAiAttributeDelta delta)
    {
        var prior = persistentMonsterStats.GetValueOrDefault(card);
        persistentMonsterStats[card] = new(prior.Attack + delta.Attack, prior.Defense + delta.Defense);
    }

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
        var r=queuedBattleRemoved[command.Role];
        if(r is null || r.Target!=command.Target || r.Detached)
            return new(CommandOutcome.Rejected,"No matching reserved battle removal.");
        if(!TryResolveCardTarget(r.Target,out int slot,out var card) ||
            slot!=r.Slot || !ReferenceEquals(card,r.Card))
            throw new InvalidOperationException("Reserved combatant changed before snapshot.");
        r.WasFlipped = MonsterWasFlipped[command.Side, slot];
        ClearMonsterSlot(command.Side,slot,removeEquipment:false);
        r.Detached=true;
        // Existing visual event marks field disappearance, NOT GY arrival.
        MonsterDestroyed?.Invoke(new(command.Side,slot,card,false,r.Defense)
            { Cause = RemovalCause.BattleDestruction });
        return new(CommandOutcome.Applied) { BattleRemoval=new(r.Target,card.Id,slot,command.Role) };
    }

    private bool HasQueuedBattleRemovalSelectionChoice =>
        queuedBattleRemovalSelectionRequest is not null &&
        ReferenceEquals(PendingCardSelection,queuedBattleRemovalSelectionRequest);

    private CommandResult OpenQueuedBattleRemovalSelection()
    {
        if (!queuedBattleRemovalSelectionOpening || queuedBattleRemoved.Any(x=>x is not null) ||
            queuedBattleRemovalSelectionRequest is not null || PendingCardSelection is not null)
            return new(CommandOutcome.Rejected,"No pending selection after battle removal.");
        queuedBattleRemovalSelectionOpening=false;
        BeginNextQueuedDeckSearch();
        RefreshQueuedBattleRemovalSelectionRequest();
        return new(CommandOutcome.Applied);
    }

    private void ContinueQueuedGraveyardOrDeckSelection()
    {
        BeginNextQueuedDeckSearch();
        if (queuedBattleRemovalSelectionRequest is not null)
            RefreshQueuedBattleRemovalSelectionRequest();
    }

    private void RefreshQueuedBattleRemovalSelectionRequest()
    {
        queuedBattleRemovalSelectionRequest = PendingCardSelection is { } next &&
            (IsElementalRecruitment(next) || IsSpearCretinRevival(next) ||
                CardSelectionRules.BattleSameNameRecruiter(next.EffectResourceId) && IsSameNameRecruitment(next) ||
                UsesQueuedHandSelection(next) && CardSelectionRules.OnFieldToGraveyardFilter(next.EffectResourceId) is not null)
            ? next : null;
    }

    private CommandResult FinishQueuedBattleRemoval(FinishBattleRemovalCommand command,IActionCommandSink followups)
    {
        var r=queuedBattleRemoved[command.Role];
        if(r is null || r.Target!=command.Target || !r.Detached)
            return new(CommandOutcome.Rejected,"No detached combatant to send.");
        // Preserve the Card reference for effects triggered by its arrival.
        int owner = OwnerOr(r.Card, command.Side);
        graves[owner].Add(r.Card);
        queuedBattleRemoved[command.Role]=null;
        if (!GameOver)
        {
            if (HasBattleRemovalDeckSelection(r.Card))
            {
                queuedDeckSearches.Enqueue((owner,r.Card,true,false,false));
                queuedBattleRemovalSelectionOpening = true;
            }
            if (QueueSpearCretinRevival(owner, r.Card, r.WasFlipped, destroyedByBattle: true))
                queuedBattleRemovalSelectionOpening = true;
        }
        // All reserved combatants must reach GY and finish their gates
        // before the first owner receives a selection request.
        if (queuedBattleRemovalSelectionOpening && queuedBattleRemoved.All(x=>x is null))
            followups.ScheduleContinuation(_ => new([new OpenBattleRecruitmentCommand(command.Side)]));
        return new(CommandOutcome.Applied) { BattleRemoval=new(r.Target,r.Card.Id,r.Slot,command.Role) };
    }
}
