using Joey.Core;

/// <summary>Answers the generic "activate a card?" question in queue-driven fixtures.</summary>
internal static class AttackWindowFixture
{
    /// <summary>Tick until the queue idles or asks a question.</summary>
    public static void RunToQuestion(ActionQueue queue)
    {
        for (int i = 0; i < 500 && queue.IsBusy && queue.PendingDecision is null; i++) queue.Tick();
    }

    public static PendingEffectDecision? Question(ActionQueue queue) =>
        queue.PendingDecision is { Kind: EffectDecisionKind.ActivateCard } question ? question : null;

    /// <summary>Activate the only offered card.</summary>
    public static bool ActivateOnly(ActionQueue queue) =>
        Question(queue) is { Choices: [var only] } question &&
        queue.SubmitDecision(question.Id, EffectDecisionAnswer.Accept, only);

    public static bool Pass(ActionQueue queue) =>
        Question(queue) is { } question && queue.SubmitDecision(question.Id, EffectDecisionAnswer.Decline);
}
