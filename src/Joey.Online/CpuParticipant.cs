using Joey.Core;

namespace Joey.Online;

/// <summary>The CPU playing one side of an online match on its <see cref="MatchClient"/> mirror (O02 tests, bots).</summary>
public sealed class CpuParticipant(MatchClient client)
{
    private readonly CpuDuelController controller = new(client.Side);

    public MatchClient Client => client;

    /// <summary>Make one move if this side may act. False when it may not, or the CPU found no move.</summary>
    public bool TryAct(out string message)
    {
        message = "";
        if (!client.CanAct) return false;
        var duel = client.Mirror;
        if (client.Queue.PendingDecision is { } decision)
        {
            var (answer, choice) = CpuDuelController.DecideActivation(duel, decision);
            return duel.Submit(new DecisionIntent(decision.Id, answer, choice), out message, ActionOrigin.Cpu);
        }
        var step = controller.Step(duel);
        message = step.Message;
        return step.Status == CpuStepStatus.Acted;
    }
}
