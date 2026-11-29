using Joey.Cards;

namespace Joey.Core;

/// <summary>Activate a card through its class (A10): pay by sending it to the Graveyard, then run its steps.</summary>
internal sealed record ActivateCardCommand(int Side, CardTarget Source) : DuelCommand(Side);

/// <summary>The given player skips the Draw Phase of their next turn.</summary>
internal sealed record SkipNextDrawPhaseCommand(int Side) : DuelCommand(Side);

public sealed partial class DemoDuel
{
    /// <summary>A Set Trap whose effect is written as a card class.</summary>
    internal static bool HasCardActivation(Card card) => card.ClassCode == 21 && CardRegistry.For(card.Id) is TrapCard;

    internal BoardView Board()
    {
        var monsters = new List<FieldMonster>();
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
            if (Monsters[side, slot] is Card monster)
                monsters.Add(Monster(side, slot, monster));
        return new(monsters, [decks[0].Count, decks[1].Count]);
    }

    private FieldMonster Monster(int side, int slot, Card monster) =>
        new(side, slot, CardEffects.Info(monster), MonsterFaceDown[side, slot], DefensePosition[side, slot],
            AttackValue(side, slot), DefenseValue(side, slot));

    internal Joey.Cards.EffectContext ActivationContext(Card card, int owner) =>
        new(CardEffects.Info(card), owner, CardZone.Field, DestroyedByBattle: false) { Board = Board() };

    private bool CanActivateCard(CardTarget source) =>
        TryResolveCardTarget(source, out int slot, out var card) && HasCardActivation(card) &&
        CanActivateOwnMainTrap(source, slot) &&
        CardRegistry.For(card.Id).CanActivate(ActivationContext(card, source.Side));

    private bool TryQueueCardActivation(CardTarget source, out string message, ActionOrigin origin)
    {
        message = "This card cannot be activated now.";
        if (primitiveActionQueue is not { IsBusy: false } queue || ActionsBlocked || !CanActivateCard(source))
            return false;
        queue.Enqueue(new ActivateCardCommand(source.Side, source), origin);
        message = "Card activation admitted.";
        return true;
    }

    private CommandResult ActivateCard(ActivateCardCommand command, IActionCommandSink followups)
    {
        if (followups is not IActionBatchSink { PendingCount: 0 } queue)
            return new(CommandOutcome.Rejected, "Card activation requires an isolated action.");
        if (!CanActivateCard(command.Source))
            return new(CommandOutcome.Skipped, "The card can no longer be activated.");
        queue.Enqueue(new SendToGraveyardCommand(command.Side, command.Source));
        queue.ScheduleContinuation(answer =>
        {
            // Effects run only once the card has really been paid for.
            if (GameOver || !TryResolveCardTarget(command.Source with { Zone = DuelZone.Graveyard }, out _, out var spent))
                return new([]);
            var steps = CardRegistry.For(spent.Id).OnActivate(ActivationContext(spent, command.Side));
            return new(PlanSteps(steps));
        });
        return new(CommandOutcome.Applied);
    }

    /// <summary>Translate card steps into queued commands, one per visible event.</summary>
    internal IReadOnlyList<DuelCommand> PlanSteps(IEnumerable<EffectStep> steps)
    {
        var plan = new CommandPlan();
        var commands = new List<DuelCommand>();
        foreach (var step in steps)
        {
            switch (step)
            {
                case Joey.Cards.Draw draw:
                    plan.Draw(draw.Side, draw.Count);
                    break;
                case GainLifePoints gain:
                    plan.ChangeLifePoints(gain.Side, gain.Amount);
                    break;
                case SkipNextDrawPhase skip:
                    commands.AddRange(plan.Commands);
                    plan = new CommandPlan();
                    commands.Add(new SkipNextDrawPhaseCommand(skip.Side));
                    break;
                case ChangeStats stats:
                    commands.AddRange(plan.Commands);
                    plan = new CommandPlan();
                    if (TryCaptureCardTarget(stats.Monster.Side, DuelZone.Monster, stats.Monster.Slot, out var statTarget))
                        commands.Add(new ApplyStatChangeCommand(stats.Monster.Side, statTarget, stats.Attack, stats.Defense,
                            stats.UntilEndOfTurn));
                    break;
                case Joey.Cards.ChangePosition change:
                    commands.AddRange(plan.Commands);
                    plan = new CommandPlan();
                    if (TryCaptureCardTarget(change.Monster.Side, DuelZone.Monster, change.Monster.Slot, out var target))
                        commands.Add(new ChangePositionByFlipCommand(change.Monster.Side, target, !change.Monster.InDefensePosition,
                            FromPositionSpell: true));
                    break;
                default:
                    throw new NotSupportedException($"Effect step {step.GetType().Name} is not supported on activation yet.");
            }
        }
        commands.AddRange(plan.Commands);
        return commands;
    }

    internal AttackView DescribeAttack(DemoAttackDeclaration attack) =>
        new(Monster(attack.AttackingPlayer, attack.AttackerZone, attack.Attacker),
            attack.Defender is { } defender ? Monster(1 - attack.AttackingPlayer, attack.TargetZone, defender) : null);

    private CommandResult ApplyStatChange(ApplyStatChangeCommand command)
    {
        if (!TryResolveCardTarget(command.Target, out _, out var monster))
            return new(CommandOutcome.Skipped, "The monster is no longer on the field.");
        AddStat(monster, command.Attack, command.Defense, command.UntilEndOfTurn);
        return new(CommandOutcome.Applied);
    }

    private CommandResult SkipNextDrawPhase(SkipNextDrawPhaseCommand command)
    {
        ScheduleNextDrawPhaseSkip(command.Side);
        return new(CommandOutcome.Applied);
    }
}
