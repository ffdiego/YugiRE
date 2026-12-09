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
    sealed record ResponseTrapChoice(object Response, IReadOnlyList<CardTarget> Options,
        Action<int?> Commit);

    static ResponseTrapChoice? responseTrapChoice;

    /// <param name="text">The full question: the event line and dlg 0x10D.</param>
    static void RunResponseWindow(object response, string text,
        IReadOnlyList<CardTarget> options, Action<int?> commit, Func<bool> isCurrent)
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
            if (ResponseOptionBounds(choice.Options[i]) is { } bounds && Hit(bounds)) return i;
        return null;
    }

    /// <summary>Where the player clicks an activatable card: its Spell/Trap or Field zone, its Monster zone, or
    /// the card in the own hand (a Quick-Play Spell during the own turn). Null when it is nowhere on screen.</summary>
    static Rectangle? ResponseOptionBounds(CardTarget option)
    {
        bool Is(DuelZone zone, int index) =>
            duel.TryCaptureCardTarget(option.Side, zone, index, out var current) && current == option;
        switch (option.Zone)
        {
            case DuelZone.SpellTrap:
            case DuelZone.Monster:
                for (int zone = 0; zone < 5; zone++)
                    if (Is(option.Zone, zone)) return ZoneBounds(option.Side, zone, option.Zone == DuelZone.SpellTrap);
                return null;
            case DuelZone.FieldSpell:
                return Is(DuelZone.FieldSpell, 0) ? FieldZoneBounds(option.Side) : null;
            case DuelZone.Hand when option.Side == ViewPlayer:
                var visible = VisibleHand(ViewPlayer);
                for (int index = 0; index < ViewHand.Count; index++)
                    if (Is(DuelZone.Hand, index))
                    {
                        int slot = visible.ToList().FindIndex(card => ReferenceEquals(card, ViewHand[index]));
                        return slot < 0 ? null : HandBounds(slot);
                    }
                return null;
            default:
                return null;
        }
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
}
