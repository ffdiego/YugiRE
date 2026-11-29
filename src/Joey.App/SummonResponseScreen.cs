using Joey.Core;
using Raylib_cs;

static partial class Game
{
    // Native flow (0040BE00): the event message + <BR> + dlg 0xCC in the type-1
    // yes/no window. "yes" leaves the field free: nothing is highlighted or
    // focused, and the player clicks the Set card itself (no list). A right
    // click there asks again, the window dropping in anew (observed by the
    // maintainer in the original). The Core still owns which traps are legal.
    // Which request type the native prompt passes, and the exact event chosen
    // for an attack declaration, are inferences pending a human-duel capture.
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
        bool own = response.Summon.Player == responder;
        string summoned = response.Summon.Kind == DemoSummonKind.Flip
            ? own ? "You @3Flip Summoned@0 a monster." : "Your opponent @3Flip Summoned@0 a monster." // 0xAB/0xAC
            : own ? "You @3Summoned@0 a monster." : "Your opponent @3Summoned@0 a monster.";           // 0xA9/0xAA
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
        string declared = response.Attack.AttackingPlayer == responder
            ? "You have declared battle."            // 0xB6
            : "Your opponent has declared battle.";  // 0xB7
        RunResponseWindow(response, declared, options.Select(o => (o.Owner, o.Zone)).ToList(),
            index =>
            {
                if (duel.TryQueueAttackResponse(response, index is int i ? options[i] : null, out message))
                    ClearDuelSelection();
            },
            () => duel.PendingAttackResponse == response);
    }

    /// <param name="eventText">The event line above dlg 0xCC, or null when the request has none.</param>
    static void RunResponseWindow(object response, string? eventText,
        IReadOnlyList<(int Owner, int Zone)> options, Action<int?> commit, Func<bool> isCurrent)
    {
        if (responseTrapChoice is { } choice && Equals(choice.Response, response))
        {
            ReadResponseTrapChoice(choice);
            return;
        }
        responseTrapChoice = null;
        const string ActivatePrompt = "Do you wish to @3activate@0 a @2Quick-play Spell@0 or @2Trap@0 card?"; // dlg 0xCC
        ShowYesNoDialog(response,
            eventText is null ? ActivatePrompt : eventText + "\n" + ActivatePrompt,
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
