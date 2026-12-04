using Joey.Cards;

namespace Joey.Core;

/// <summary>Paid before an attack with a cost is declared; then the declaration follows.</summary>
internal sealed record PayAttackCostCommand(int Side, CardTarget Attacker, DuelCommand Declaration) : DuelCommand(Side);

public sealed partial class Duel
{
    // Native 0056B7D0: the attacker's own cost plus 500 per face-up Toll, paid in LP.
    private int AttackLifeCost(int side, int slot, Card attacker)
    {
        var view = Monster(side, slot, attacker);
        int cost = 0;
        if (Overrides(attacker, nameof(CardBehavior.AttackLifePointCost)) &&
            TryCaptureCardTarget(side, DuelZone.Monster, slot, out var at))
            cost += CardRegistry.For(attacker.Id).AttackLifePointCost(ActivationContext(attacker, side, at), view);
        for (int owner = 0; owner < 2; owner++)
        for (int zone = 0; zone < 5; zone++)
            if (Spells[owner, zone] is Card card && !SpellFaceDown[owner, zone] &&
                !CardEffectsNegated(card, owner) &&
                Overrides(card, nameof(CardBehavior.AttackLifePointCost)) &&
                TryCaptureCardTarget(owner, DuelZone.SpellTrap, zone, out var source))
                cost += CardRegistry.For(card.Id).AttackLifePointCost(ActivationContext(card, owner, source), view);
        return cost;
    }

    // Cards the attacker's controller sends from the top of the Deck to attack (Gravekeeper's Servant, any face-up owner).
    private int AttackDeckCost(int side, int slot, Card attacker)
    {
        var view = Monster(side, slot, attacker);
        int cost = 0;
        for (int owner = 0; owner < 2; owner++)
        for (int zone = 0; zone < 5; zone++)
            if (Spells[owner, zone] is Card card && !SpellFaceDown[owner, zone] &&
                !CardEffectsNegated(card, owner) &&
                Overrides(card, nameof(CardBehavior.AttackDeckCost)) &&
                TryCaptureCardTarget(owner, DuelZone.SpellTrap, zone, out var source))
                cost += CardRegistry.For(card.Id).AttackDeckCost(ActivationContext(card, owner, source), view);
        return cost;
    }

    private static bool TributesToAttack(Card attacker) => CardRegistry.For(attacker.Id).TributesToAttack;

    private bool HasAttackCost(int side, int slot, Card attacker) =>
        TributesToAttack(attacker) || Overrides(attacker, nameof(MonsterCard.OnDeclaringAttack)) || AttackLifeCost(side, slot, attacker) > 0 || AttackDeckCost(side, slot, attacker) > 0;

    // Checked before the declaration only: once paid, the attack itself no longer depends on it.
    private bool CanPayAttackCost(int side, int slot, Card attacker)
    {
        int cost = AttackLifeCost(side, slot, attacker);
        if (cost > 0 && cost >= Life[side]) return false;
        return !TributesToAttack(attacker) || !TributesForbidden(side) &&
            Enumerable.Range(0, 5).Any(zone => zone != slot && Monsters[side, zone] is not null);
    }

    private DuelCommand WithAttackCost(int side, int slot, Card attacker, CardTarget at, DuelCommand declaration) =>
        HasAttackCost(side, slot, attacker) ? new PayAttackCostCommand(side, at, declaration) : declaration;

    // The Tribute is picked first (the CPU gives its weakest monster), then the LP are paid;
    // an unpaid Tribute cancels the attack.
    private CommandResult PayAttackCost(PayAttackCostCommand command, IActionCommandSink followups)
    {
        if (!TryResolveCardTarget(command.Attacker, out int slot, out var attacker) || Phase != DuelPhase.Battle ||
            !CanPayAttackCost(command.Side, slot, attacker))
            return new(CommandOutcome.Skipped, "The attack cost can no longer be paid.");
        bool tributed = !TributesToAttack(attacker);
        IEnumerable<EffectStep> Cost()
        {
            if (!tributed)
            {
                var pick = new ChooseMonster(command.Side, monster => monster.Side == command.Side && monster.Slot != slot,
                    monster => -monster.Attack) { IgnoresShield = true };
                yield return pick;
                if (pick.Chosen is not { } tribute) yield break;
                tributed = true;
                yield return new Joey.Cards.Tribute(tribute);
            }
            int cost = AttackLifeCost(command.Side, slot, attacker);
            if (cost > 0) yield return new LoseLifePoints(command.Side, cost);
            int mill = AttackDeckCost(command.Side, slot, attacker);
            if (mill > 0 && DeckCount(command.Side) > 0) yield return new MillDeck(command.Side, Math.Min(mill, DeckCount(command.Side)));
            if (CardRegistry.For(attacker.Id) is MonsterCard declaring)
                foreach (var step in declaring.OnDeclaringAttack(ActivationContext(attacker, command.Side, command.Attacker)))
                    yield return step;
        }
        followups.ScheduleContinuation(start => RunSteps(attacker, Cost().GetEnumerator(),
            () => tributed && TryResolveCardTarget(command.Attacker, out _, out _)
                ? new([command.Declaration]) : new([])));
        return new(CommandOutcome.Applied);
    }
}
