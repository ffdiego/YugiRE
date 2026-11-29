using Joey.Core;
using Raylib_cs;

static partial class Game
{
    // Native flow (00597E90): the event message + <BR> + dlg 0x10D in the type-1
    // yes/no window, only when the gate 00597A00 finds an activatable card.
    // "yes" leaves the field free: nothing is highlighted or focused, and the
    // player clicks the Set card itself (no list). A right click there asks
    // again, the window dropping in anew. Both observed by the maintainer in
    // the original, as was the attack text with Mirror Force. The Core still
    // owns which traps are legal.
    sealed record ResponseTrapChoice(object Response, IReadOnlyList<(int Owner, int Zone)> Options,
        Action<int?> Commit);

    static ResponseTrapChoice? responseTrapChoice;

    static void DrawSummonResponseOverlay()
    {
        if (duel.PendingSummonResponse is not DemoSummonResponse response) return;
        if (!LoadDialogResources())
        {
            DrawLegacySummonResponse(response);
            return;
        }
        var options = response.EligibleTraps;
        int responder = options.Count > 0 ? options[0].Owner : ViewPlayer;
        string summoned = ActivationPromptText(new(response.Summon.Kind == DemoSummonKind.Flip
            ? ActivationPromptEvent.FlipSummoned : ActivationPromptEvent.Summoned, response.Summon.Player), responder);
        RunResponseWindow(response, summoned, options.Select(o => (o.Owner, o.Zone)).ToList(),
            index => CommitSummonResponse(response, index is int i ? options[i] : null),
            () => duel.PendingSummonResponse == response);
    }

    static void DrawAttackResponseOverlay()
    {
        if (duel.PendingAttackResponse is not DemoAttackResponse response) return;
        if (!LoadDialogResources())
        {
            DrawLegacyAttackResponse(response);
            return;
        }
        var options = response.EligibleTraps;
        int responder = options.Count > 0 ? options[0].Owner : ViewPlayer;
        string declared = ActivationPromptText(
            new(ActivationPromptEvent.BattleDeclared, response.Attack.AttackingPlayer), responder);
        RunResponseWindow(response, declared, options.Select(o => (o.Owner, o.Zone)).ToList(),
            index =>
            {
                if (duel.TryQueueAttackResponse(response, index is int i ? options[i] : null, out message))
                    ClearDuelSelection();
            },
            () => duel.PendingAttackResponse == response);
    }

    /// <param name="text">The full question: the event line and dlg 0x10D.</param>
    static void RunResponseWindow(object response, string text,
        IReadOnlyList<(int Owner, int Zone)> options, Action<int?> commit, Func<bool> isCurrent)
    {
        if (responseTrapChoice is { } choice && Equals(choice.Response, response))
        {
            ReadResponseTrapChoice(choice);
            return;
        }
        responseTrapChoice = null;
        ShowYesNoDialog(response, text,
            isCurrent,
            yes =>
            {
                if (!yes || options.Count == 0) commit(null);
                else responseTrapChoice = new(response, options, commit);
            });
    }

    static bool CanActivateResponseCardUnderPointer() =>
        responseTrapChoice is { } choice && ResponseOptionUnderPointer(choice) is not null;

    static int? ResponseOptionUnderPointer(ResponseTrapChoice choice)
    {
        for (int i = 0; i < choice.Options.Count; i++)
        {
            var (owner, zone) = choice.Options[i];
            if (Hit(ZoneBounds(owner, zone, true))) return i;
        }
        return null;
    }

    static void ReadResponseTrapChoice(ResponseTrapChoice choice)
    {
        if (Raylib.IsMouseButtonReleased(MouseButton.Right) && !debugOverlay.CapturesPointerPress)
        {
            // Back to the question: a fresh window (opening animation again).
            responseTrapChoice = null;
            yesNoDialog = null;
            return;
        }
        if (!PointerPressed(MouseButton.Left) || ResponseOptionUnderPointer(choice) is not int index) return;
        responseTrapChoice = null;
        choice.Commit(index);
    }

    static bool CommitSummonResponse(DemoSummonResponse response, DemoSummonTrapOption? option)
    {
        if (!duel.TryQueueSummonResponse(response, option, out message)) return false;
        ClearDuelSelection();
        return true;
    }

    // Diagnostic fallback when the DAT dialog bank is unavailable.
    static void DrawLegacySummonResponse(DemoSummonResponse response)
    {
        Raylib.DrawRectangle(238, 110, 535, 400, new Color(7, 15, 28, 250));
        Raylib.DrawRectangleLines(238, 110, 535, 400, Gold);
        Label("SUMMON RESPONSE", 258, 128, 22, Gold);
        Label($"P{response.Summon.Player + 1}: {response.Summon.Monster.Name} ({response.Summon.Kind})",
            258, 160, 15);
        for (int i = 0; i < response.EligibleTraps.Count && i < 10; i++)
        {
            var option = response.EligibleTraps[i];
            if (Button($"P{option.Owner + 1} Z{option.Zone + 1}: {option.Trap.Name}",
                258 + (i % 2) * 250, 222 + (i / 2) * 44, 238, 36))
            {
                CommitSummonResponse(response, option);
                return;
            }
        }
        if (Button("Pass response", 565, 460, 180, 34))
            CommitSummonResponse(response, null);
    }
}
