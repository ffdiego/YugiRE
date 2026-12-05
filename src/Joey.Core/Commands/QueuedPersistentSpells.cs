using Joey.Cards;

namespace Joey.Core;

public sealed partial class Duel
{
    private const ushort InfiniteCardsId = 0x593;
    private const ushort TheDarkDoorId = 1538;

    private static bool SupportsQueuedContinuousSpell(Card card) =>
        card is { Id: InfiniteCardsId, ClassCode: 21 or 22 or 23 } || IsAttackRestrictionSpell(card) ||
        card.ClassCode == 21 && CountedAndContinuousEffects.IsContinuousTrap(card.Id);

    // Face-up cards whose class forbids this attacker (Gravity Bind, Insect Barrier...).
    private bool ContinuousCardsPreventAttack(int side, Card attacker)
    {
        int at = Enumerable.Range(0, 5).FirstOrDefault(slot => ReferenceEquals(Monsters[side, slot], attacker), -1);
        if (at < 0) return false;
        var view = Monster(side, at, attacker);
        for (int owner = 0; owner < 2; owner++)
        for (int slot = 0; slot < 5; slot++)
            if (Spells[owner, slot] is Card card && !SpellFaceDown[owner, slot] &&
                !CardEffectsNegated(card, owner) && Overrides(card, nameof(CardBehavior.PreventsAttack)) &&
                TryCaptureCardTarget(owner, DuelZone.SpellTrap, slot, out var source) &&
                CardRegistry.For(card.Id).PreventsAttack(ActivationContext(card, owner, source), view))
                return true;
        return false;
    }

    // Face-up cards whose class forces this attacker onto one monster (Ring of Magnetism); a target must be one of them.
    private bool ForcedAttackTargetsAllow(int side, Card attacker, int targetSide, int targetSlot)
    {
        int at = Enumerable.Range(0, 5).FirstOrDefault(slot => ReferenceEquals(Monsters[side, slot], attacker), -1);
        if (at < 0) return true;
        var view = Monster(side, at, attacker);
        bool forced = false;
        for (int owner = 0; owner < 2; owner++)
        for (int slot = 0; slot < 5; slot++)
            if (Spells[owner, slot] is Card card && !SpellFaceDown[owner, slot] &&
                !CardEffectsNegated(card, owner) && Overrides(card, nameof(CardBehavior.ForcedAttackTarget)) &&
                TryCaptureCardTarget(owner, DuelZone.SpellTrap, slot, out var source) &&
                CardRegistry.For(card.Id).ForcedAttackTarget(ActivationContext(card, owner, source), view) is { } target)
            {
                if (target.Side == targetSide && target.Slot == targetSlot) return true;
                forced = true;
            }
        return !forced;
    }

    // Face-up cards whose class holds this face-up monster in its position (Dragon Capture Jar, native 0056B5A0).
    private bool PositionHeldByCards(int side, int slot)
    {
        if (Monsters[side, slot] is not Card monster || MonsterFaceDown[side, slot]) return false;
        FieldMonster? view = null;
        for (int owner = 0; owner < 2; owner++)
        for (int at = 0; at < 5; at++)
            if (Spells[owner, at] is Card card && !SpellFaceDown[owner, at] &&
                !CardEffectsNegated(card, owner) && Overrides(card, nameof(CardBehavior.HoldsPosition)) &&
                TryCaptureCardTarget(owner, DuelZone.SpellTrap, at, out var source) &&
                CardRegistry.For(card.Id).HoldsPosition(ActivationContext(card, owner, source), view ??= Monster(side, slot, monster)))
                return true;
        return false;
    }

    // The face-up card that destroys this just Flip Summoned monster (Goblin Fan, native 005AC990), if any.
    internal CardTarget? FlipSummonDestroyer(int side, int slot)
    {
        if (Monsters[side, slot] is not Card monster) return null;
        var view = Monster(side, slot, monster);
        for (int owner = 0; owner < 2; owner++)
        for (int at = 0; at < 5; at++)
            if (Spells[owner, at] is Card card && !SpellFaceDown[owner, at] &&
                !CardEffectsNegated(card, owner) && Overrides(card, nameof(CardBehavior.DestroysFlipSummoned)) &&
                TryCaptureCardTarget(owner, DuelZone.SpellTrap, at, out var source) &&
                CardRegistry.For(card.Id).DestroysFlipSummoned(ActivationContext(card, owner, source), view))
                return source;
        return null;
    }

    // Bounded window; do not simulate a negated chain.
    private bool CanActivateOwnMainTrap(CardTarget source, int slot) =>
        source.Side == ActivePlayer && Phase == DuelPhase.Main &&
        source.Zone == DuelZone.SpellTrap && slot is >= 0 and < 5 &&
        (SpellFaceDown[source.Side, slot] && spellSetTurn[source.Side, slot] < Turn || ActivatesAgain(source.Side, slot)) &&
        !TrapsCannotBeActivated(source.Side);

    // A face-up Trap (Continuous, or an Equip Trap) with a class that may use its effect again (not while it is a link).
    private bool ActivatesAgain(int side, int slot) =>
        Spells[side, slot] is { ClassCode: 21 } card && !SpellFaceDown[side, slot] &&
        CardRegistry.For(card.Id) is Joey.Cards.TrapCard { ActivatesAgainWhileFaceUp: true } &&
        !chainLinks.Any(link => link.Zone == DuelZone.SpellTrap && link.Side == side &&
            TryResolveCardTarget(link, out int at, out _) && at == slot);

    private bool HasEffectiveContinuousTrap(ushort id) =>
        Enumerable.Range(0, 2).Any(side => !TrapEffectsNegated(side) && Enumerable.Range(0, 5).Any(slot =>
            !SpellFaceDown[side, slot] && Spells[side, slot] is { ClassCode: 21 } trap && trap.Id == id));

    private static bool IsAttackRestrictionSpell(Card? card) =>
        card is { Id: TheDarkDoorId, ClassCode: 22 };

    private bool HasFaceUpAttackRestrictionSpell(int side, ushort id) =>
        Enumerable.Range(0, 5).Any(slot => !SpellFaceDown[side, slot] &&
            Spells[side, slot] is { ClassCode: 22 } spell && spell.Id == id);

    private bool AttackRestrictedByContinuousSpells(int side, Card attacker) =>
        ContinuousCardsPreventAttack(side, attacker) ||
        firstBattleAttacker is { } first && !ReferenceEquals(first, attacker) &&
            (HasFaceUpAttackRestrictionSpell(side, TheDarkDoorId) ||
             HasFaceUpAttackRestrictionSpell(1 - side, TheDarkDoorId));

    internal bool ShouldPlayAttackRestrictionSpell(int side, Card card)
    {
        if (!IsAttackRestrictionSpell(card) || HasFaceUpAttackRestrictionSpell(side, card.Id)) return false;
        int enemy = 1 - side;
        return card.Id switch
        {
            TheDarkDoorId => !HasFaceUpAttackRestrictionSpell(enemy, card.Id) &&
                CountVisibleAttackers(side) <= 1 && CountVisibleAttackers(enemy) > 1,
            _ => false
        };
    }

    private int CountVisibleAttackers(int side) => Enumerable.Range(0, 5).Count(slot =>
        Monsters[side, slot] is not null && !MonsterFaceDown[side, slot] && !DefensePosition[side, slot]);

    // Shared commit primitives; only admission and scheduling differ.
    private void CommitFieldActivation(int side, int? handIndex)
    {
        if (handIndex is int index)
        {
            FieldSpells[side] = hands[side][index];
            hands[side].RemoveAt(index);
        }
        FieldSpellFaceDown[side] = false;
    }

    private void CommitContinuousSpellActivation(int side, int slot, int? handIndex)
    {
        if (handIndex is int index)
        {
            Spells[side, slot] = hands[side][index];
            hands[side].RemoveAt(index);
        }
        SpellFaceDown[side, slot] = false;
    }

    private void CommitSpellTrapSet(int side, int handIndex, DuelZone destination, int slot)
    {
        Card card = hands[side][handIndex];
        if (destination == DuelZone.FieldSpell)
        {
            FieldSpells[side] = card;
            FieldSpellFaceDown[side] = true;
        }
        else
        {
            Spells[side, slot] = card;
            SpellFaceDown[side, slot] = true;
            spellSetTurn[side, slot] = Turn;
        }
        hands[side].RemoveAt(handIndex);
    }

    private bool TryPlanFieldActivation(CardTarget source,out CardTarget[] replaced)
    {
        replaced=[];
        if (LegacyActionsBlocked || PendingEndDiscards!=0 || source.Side!=ActivePlayer ||
            Phase!=DuelPhase.Main || source.Zone is not (DuelZone.Hand or DuelZone.FieldSpell) ||
            !TryResolveCardTarget(source,out _,out var card) || !FieldSpellRules.Supports(card.Id) ||
            source.Zone==DuelZone.FieldSpell && !FieldSpellFaceDown[source.Side] ||
            source.Zone==DuelZone.Hand && HandSpellsMustBeSet) return false;
        var targets=new List<CardTarget>();
        // Same one-active-field rule and side order as the legacy sandbox.
        // Hand activation also replaces an own Set field; opponent Set stays.
        for(int side=0;side<2;side++)
        {
            if(FieldSpells[side] is null || FieldSpellFaceDown[side] &&
                !(side==source.Side && source.Zone==DuelZone.Hand)) continue;
            if(!TryCaptureCardTarget(side,DuelZone.FieldSpell,0,out var target)) return false;
            if(target!=source) targets.Add(target);
        }
        replaced=targets.ToArray();
        return true;
    }

    public bool TryQueueFieldSpellActivation(DuelZone zone,int index,out string message,
        ActionOrigin origin=ActionOrigin.Player)
    {
        message="Choose a legal Field Spell in hand or in the own Set FIELD zone.";
        if(primitiveActionQueue is not {IsBusy:false} queue || ActionsBlocked ||
            zone is not (DuelZone.Hand or DuelZone.FieldSpell) ||
            !TryCaptureCardTarget(ActivePlayer,zone,index,out var source) ||
            !TryPlanFieldActivation(source,out _)) return false;
        queue.Enqueue(new PrepareFieldSpellActivationCommand(source.Side,source),origin);
        message="Field Spell activation admitted.";
        return true;
    }

    private bool CanActivateContinuousSpell(CardTarget source,out int slot)
    {
        slot=-1;
        if(LegacyActionsBlocked || PendingEndDiscards!=0 || source.Side!=ActivePlayer ||
            Phase!=DuelPhase.Main || source.Zone is not (DuelZone.Hand or DuelZone.SpellTrap) ||
            !TryResolveCardTarget(source,out int index,out var card) || !SupportsQueuedContinuousSpell(card) ||
            card.ClassCode == 21 && !CanActivateOwnMainTrap(source, index)) return false;
        slot=source.Zone==DuelZone.Hand?(card.ClassCode==22?HandSpellZone():FirstFreeSpellZone()):index;
        // An out parameter cannot be captured by a lambda (CS1628).
        int destination = slot;
        return destination>=0 && (source.Zone==DuelZone.Hand || SpellFaceDown[source.Side,destination] && (card.ClassCode!=22 || SetSpellReady(source.Side,destination))) &&
            !equipment.Any(e=>e.Owner==source.Side&&e.SourceZone==destination);
    }

    private bool TryQueueContinuousSpell(CardTarget source,out string message,ActionOrigin origin)
    {
        message="Choose a legal Continuous Spell activation.";
        if(primitiveActionQueue is not {IsBusy:false} queue || ActionsBlocked ||
            !CanActivateContinuousSpell(source,out int slot)) return false;
        queue.Enqueue(new ActivateContinuousSpellCommand(source.Side,source,slot),origin);
        message="Continuous Spell activation admitted.";
        return true;
    }

    private CommandResult ApplyContinuousSpell(ActivateContinuousSpellCommand command)
    {
        if(!CanActivateContinuousSpell(command.Source,out int slot)||slot!=command.Slot ||
            !TryResolveCardTarget(command.Source,out int index,out var card))
            return new(CommandOutcome.Rejected,"Continuous Spell source or destination changed.");
        CommitContinuousSpellActivation(command.Side, slot,
            command.Source.Zone == DuelZone.Hand ? index : null);
        spellSetTurn[command.Side,slot]=0;
        if (card.Id == CountedAndContinuousEffects.DestinyBoard)
            CheckDestinyBoard(command.Side);
        var result=new CommandResult(CommandOutcome.Applied);
        return command.Source.Zone==DuelZone.Hand?result with
        {Placement=new(command.Source,card.Id,index,DuelZone.SpellTrap,slot,false,false,0)}:result;
    }
}
