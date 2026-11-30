using System.Numerics;
using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    // Seated monster turning over or rotating in place (native opcode 0x80 -> 0040CD70 mode 2
    // -> 0040CFA0: card_open.wav, then 004189D0 retargets the field object).
    sealed record FieldPoseTransition(Card Card, NativeFieldPoseTransition Motion);

    static readonly FieldPoseTransition?[,] fieldPoseTransitions = new FieldPoseTransition?[2, 5];
    static readonly PresentationTickClock fieldPoseClock = new();
    const int NativeShowWaitUpdates = 0xF; // 005B9170(0xF1, 0xF) -> 0040BA20
    static int fieldShowHold;

    static bool FieldPoseBusy
    {
        get
        {
            if (fieldShowHold > 0) return true;
            foreach (var transition in fieldPoseTransitions)
                if (transition is { Motion.Active: true }) return true;
            return false;
        }
    }

    static void ResetFieldPoses()
    {
        Array.Clear(fieldPoseTransitions);
        fieldShowHold = 0;
        fieldPoseClock.Reset();
    }

    static void BeginFieldPoseTransition(DemoMonsterPositionChange change)
    {
        if (!presentation.Style.PlayAnimations || change.Player is < 0 or > 1 || change.Zone is < 0 or >= 5) return;
        if (!FieldPoseBusy) fieldPoseClock.Reset();
        fieldPoseTransitions[change.Player, change.Zone] = new(change.Card, new(change.Player == ViewPlayer,
            change.WasInDefense, change.WasFaceDown, change.IsInDefense, change.IsFaceDown));
        PlayDuelSound(DuelSoundCue.CardOpen);
    }

    static void BeginFieldShowHold()
    {
        if (!presentation.Style.PlayAnimations) return;
        if (!FieldPoseBusy) fieldPoseClock.Reset();
        fieldShowHold = NativeShowWaitUpdates;
    }

    static void AdvanceFieldPoses(TimeSpan elapsed)
    {
        if (!FieldPoseBusy) return;
        if (!presentation.Style.PlayAnimations)
        {
            ResetFieldPoses();
            return;
        }
        int updates = fieldPoseClock.Advance(elapsed, presentation.Style);
        fieldShowHold = Math.Max(0, fieldShowHold - updates);
        foreach (var transition in fieldPoseTransitions)
            for (int i = 0; i < updates && transition is { Motion.Active: true }; i++)
                transition.Motion.Advance();
    }

    /// <summary>Draws the seated monster mid-transition; false when it is at rest.</summary>
    static bool TryDrawFieldPoseTransition(int player, int zone, Card monster)
    {
        if (fieldPoseTransitions[player, zone] is not { Motion.Active: true } transition ||
            !ReferenceEquals(transition.Card, monster)) return false;
        var motion = transition.Motion;
        string? resource = motion.ShowsBack ? DatGraphics.MiniCardBack : graphics.Artwork.MiniFor(monster);
        if (resource is null) return false;
        var texture = graphics.Texture(resource);
        var center = DuelCardLayout.Center(DuelCardZone.Monster, player == ViewPlayer, zone);
        float width = DuelCardLayout.MiniWidth * motion.WidthScale, height = DuelCardLayout.MiniHeight;
        Raylib.DrawTexturePro(texture, new Rectangle(0, 0, texture.Width, texture.Height),
            new Rectangle(center.X, center.Y, width, height), new Vector2(width / 2f, height / 2f),
            motion.Degrees, Color.White);
        return true;
    }
}
