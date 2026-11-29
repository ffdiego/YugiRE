using Joey.Core;
using Raylib_cs;

static partial class Game
{
    // Presentation preference only. OFF declines optional costs rather than
    // silently accepting them; no native-CPU decision policy is claimed.
    private static EffectPromptMode optionalEffectPrompts = EffectPromptMode.Ask;

    static bool ResolvePresentedDecision(long id, EffectDecisionAnswer answer)
    {
        if (queuedDuel?.PendingDecision is { } pending)
        {
            if (pending.Id != id || !queuedDuel.SubmitDecision(id, answer)) return false;
            message = "Decision admitted.";
            return true;
        }
        message = "No queued effect decision is available.";
        return false;
    }

    static void DrawEffectDecisionOverlay()
    {
        if (queuedDuel?.PendingDecision is not { } request) return;
        bool draw = request.Kind == EffectDecisionKind.DrawOneOnFlip;
        bool activate = request.Kind == EffectDecisionKind.ActivateCard;
        bool optional = request.Kind == EffectDecisionKind.OptionalEffect;
        Raylib.DrawRectangle(238, 126, 535, 340, new Color(7, 15, 28, 250));
        Raylib.DrawRectangleLines(238, 126, 535, 340, Gold);
        Label("OPTIONAL EFFECT", 258, 149, 22, Gold);
        Label($"P{request.Owner + 1} - {request.Source.Name}", 258, 192, 17);
        // Native dlg 0xCC wording for the event-response window.
        // Native dlg 0xFA for an optional ("you can") effect.
        Label(optional ? $"Activate the effect of {request.Source.Name}?" :
              activate ? "Do you wish to activate a Quick-play Spell or Trap card?" :
              draw ? "Draw one card?" : $"Pay {request.LifePointCost} LP to revive at your next Standby Phase?",
            258, 224, 14);
        if (!draw && !activate && !optional) Label($"LP: {duel.Life[request.Owner]}", 258, 259, 15);
        // Original UI: a right click answers no to the activation prompt.
        if (activate && PointerPressed(MouseButton.Right))
        {
            if (ResolvePresentedDecision(request.Id, EffectDecisionAnswer.Decline)) ClearDuelSelection();
            return;
        }
        if (Button(activate || optional ? "Activate" : draw ? "Draw" : "Pay LP", 258, 332, 205, 40))
        {
            if (ResolvePresentedDecision(request.Id, EffectDecisionAnswer.Accept))
                ClearDuelSelection();
            return;
        }
        if (Button("Decline", 490, 332, 205, 40))
        {
            if (ResolvePresentedDecision(request.Id, EffectDecisionAnswer.Decline))
                ClearDuelSelection();
        }
    }
}
