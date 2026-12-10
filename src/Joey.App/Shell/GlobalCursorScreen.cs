using Joey.LookAndFeel;
using Joey.Core;
using Raylib_cs;
using System.Numerics;

static partial class Game
{
    // Client artwork: a short outlined pulse in the same logical coordinates as input.
    static readonly ClickFeedback clickFeedback = new();

    static void AdvanceClickFeedback()
    {
        clickFeedback.Advance(Raylib.GetFrameTime(), new((int)mouse.X, (int)mouse.Y),
            Raylib.IsMouseButtonPressed(MouseButton.Left));
    }

    static void DrawClickFeedback(Vector2 viewportOrigin, float scale)
    {
        foreach (var pulse in clickFeedback.Pulses)
        {
            if (pulse.Age == 0) continue;
            var (radius, opacity) = pulse.Sample();
            Vector2 center = viewportOrigin + new Vector2(pulse.Origin.X, pulse.Origin.Y) * scale;
            Raylib.DrawRing(center, (radius - 2) * scale, radius * scale, 0, 360, 32,
                new Color(230, 185, 93, opacity));
        }
    }

    /// <summary>
    /// Select EXACTLY ONE original cursor sprite for the current frame.
    /// Action-cloud YGAs are variants of the pointer, not additional
    /// card-anchored overlays.
    /// </summary>
    static string ActiveWindowCursorSprite()
    {
        bool pressed = Raylib.IsMouseButtonDown(MouseButton.Left);
        // Response window after "yes": the Activate balloon appears only over a
        // Set card the Core lists as legal for this response (its CanActivate).
        if (screen == "duel" && !ConsoleCapturesInput && CanActivateResponseCardUnderPointer())
            return NativeDuelCursor.CursorSprite(NativeCursorAction.Activate, pressed);
        if (screen == "duel" && !ConsoleCapturesInput && !visualReviewPaused &&
            !MotionBusy && !PhaseBusy && !cpuBlocked &&
            CanPlayTurn && CanPlayMainOrBattle &&
            CpuDuelController.PendingOwner(duel) is null &&
            !choosingTributes && !choosingEquip && banishSummonChoice is null && ritualBoardChoice is null &&
            mouse.X >= 0 && mouse.X < NativeDuelLayout.CanvasWidth &&
            mouse.Y >= 0 && mouse.Y < NativeDuelLayout.CanvasHeight &&
            !duel.GameOver)
        {
            if (hoverHand >= 0 && hoverHand < ViewHand.Count)
                return NativeDuelCursor.CursorSprite(CurrentHandAction(hoverHand), pressed);

            // The Attack balloon is a variant of the SAME native pointer,
            // not an overlay on the card or the on-board sword marker.
            // Gameplay eligibility comes from Core (phase, attack used,
            // face-down/defense and pending actions); no speculative
            // offsets, sprite images or temporary cursors are introduced.
            for (int zone = 0; zone < NativeDuelLayout.MonsterSlots; zone++)
            {
                if (!Hit(ZoneBounds(ViewPlayer, zone, spell: false))) continue;
                bool own = duel.Monsters[ViewPlayer, zone] is not null;
                // Do not advertise a position change over a pending target
                // selection: the click would be consumed by that selection.
                bool choosingTarget = attacker >= 0;
                var action = duel.Phase == DuelPhase.Battle
                    ? NativeDuelCursor.FieldMonsterAttackAction(
                        own, duel.CanAttack(zone), choosingTarget)
                    : own && !choosingTarget && UsesMonsterEffect(zone) ? NativeCursorAction.Activate
                    : NativeDuelCursor.FieldMonsterPositionAction(
                        own, duel.CanChangePosition(zone),
                        duel.MonsterFaceDown[ViewPlayer, zone],
                        duel.DefensePosition[ViewPlayer, zone], choosingTarget);
                return NativeDuelCursor.CursorSprite(action, pressed);
            }

            // 005A0150 region 10 → 005A08F0: an own face-up spell whose effect can start (00568030, 0057E490)
            // offers option 8, the Activate cursor. Only Fusion Gate has such a field effect in the App.
            if (Hit(FieldZoneBounds(ViewPlayer)) && duel.CanUseFusionGate(ViewPlayer))
                return NativeDuelCursor.CursorSprite(NativeCursorAction.Activate, pressed);
            // 005A0150 region 5 → 005A08F0: an own Set card that can be activated (0057ED20), or a face-up spell
            // whose effect can start (00568030, 0057E490), offers option 8 as well.
            for (int zone = 0; zone < NativeDuelLayout.MonsterSlots; zone++)
                if (Hit(ZoneBounds(ViewPlayer, zone, spell: true)) && duel.PendingCardChoice is null &&
                    CanActivateOwnCard(DuelZone.SpellTrap, zone))
                    return NativeDuelCursor.CursorSprite(NativeCursorAction.Activate, pressed);
        }

        return NativeDuelCursor.CursorSprite(null, pressed);
    }

    /// <summary>
    /// Draw in WINDOW coordinates, after composing the scaled 800x600
    /// scene. This remains visible on menu, cards, deck and duel screens,
    /// including the letterbox area while the window is resized.
    /// </summary>
    static void DrawWindowCursor(float canvasScale)
    {
        string sprite = ActiveWindowCursorSprite();
        var texture = graphics.Texture(sprite);
        CardPoint hotspot = NativeCursorManifest.Hotspot(sprite);
        Vector2 origin = Raylib.GetMousePosition() - new Vector2(hotspot.X, hotspot.Y) * canvasScale;
        Raylib.DrawTextureEx(texture, origin,
            0f, canvasScale, Color.White);
    }
}
