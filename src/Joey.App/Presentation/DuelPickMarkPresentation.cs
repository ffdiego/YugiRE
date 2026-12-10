using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    /// <summary>A picked tribute or Fusion material: a field monster slot, or a card in the own hand.</summary>
    readonly record struct PickMarkKey(int Side, int Slot, Card? HandCard);

    sealed class PickMark
    {
        // Constructor 004874C0 starts the counter and angle (+14/+18) at zero.
        public NativeAttachedFusionTimeline Timeline { get; } = new(0);
        public NativeFusionSprite? Pass { get; set; }
    }

    static readonly Dictionary<PickMarkKey, PickMark> pickMarks = [];
    static readonly PresentationTickClock pickMarkClock = new();

    /// <summary>
    /// The mark on each picked tribute or Fusion material: the attached fusion object (00486CE0 → 00487C70 →
    /// 004874C0, vtable 005DBD54, resource 0 of duel/effect/fusion.txt, Update 004877B0, Draw 004877F0) centred on
    /// the card. While the picks go on it is not released, so it grows to the wait counter 128 and spins there.
    /// A dropped pick disappears at once, as 00486D20 clears the active flag of every mark. The release outro
    /// (00407B70, counter to 384) runs natively before the materials leave; here the Core moves them together with
    /// the summon, so the marks just stop (order difference recorded in V48). The 00422C00 compositor is the
    /// existing raylib adapter of the fusion review, not a pixel-parity claim.
    /// </summary>
    static void DrawPickMarks(TimeSpan elapsed)
    {
        var wanted = new HashSet<PickMarkKey>();
        if (choosingTributes)
            foreach (int zone in tributeZones) wanted.Add(new(ViewPlayer, zone, null));
        foreach (var material in PickedFusionMaterials())
            wanted.Add(material.Zone == FusionMaterialZone.Hand
                ? new(ViewPlayer, -1, material.Card) : new(ViewPlayer, material.Index, null));
        foreach (var gone in pickMarks.Keys.Where(key => !wanted.Contains(key)).ToList()) pickMarks.Remove(gone);
        foreach (var key in wanted) pickMarks.TryAdd(key, new PickMark());
        if (pickMarks.Count == 0)
        {
            pickMarkClock.Reset();
            return;
        }

        int updates = pickMarkClock.Advance(elapsed, presentation.Style);
        foreach (var mark in pickMarks.Values)
        {
            if (!presentation.Style.PlayAnimations)
            {
                // Instant profile: no Update runs, so show the mark at its resting counter.
                while (mark.Timeline.Counter < NativeAttachedFusionTimeline.WaitCounter)
                    mark.Timeline.AdvanceNativeUpdate(false);
                mark.Pass ??= mark.Timeline.Draw(true, effectCosine);
                continue;
            }
            for (int i = 0; i < updates; i++)
            {
                mark.Timeline.AdvanceNativeUpdate(false);
                mark.Pass = mark.Timeline.Draw(true, effectCosine);
            }
        }

        var visible = VisibleHand(ViewPlayer);
        foreach (var (key, mark) in pickMarks)
        {
            Rectangle? bounds = key.HandCard is { } card
                ? visible.Select((c, slot) => (c, slot)).Where(pair => ReferenceEquals(pair.c, card))
                    .Select(pair => (Rectangle?)HandBounds(pair.slot)).FirstOrDefault()
                : ZoneBounds(key.Side, key.Slot, false);
            if (bounds is not { } rect) continue;
            if (liveFusionResources.Length == 0)
            {
                // No fusion bank in the DAT: client outline, as before.
                Raylib.DrawRectangleLinesEx(rect, 3, Color.Red);
                continue;
            }
            if (mark.Pass is { } pass)
                DrawFusionReviewPass(new CardPoint((int)(rect.X + rect.Width / 2), (int)(rect.Y + rect.Height / 2)),
                    pass, liveFusionResources);
        }
    }
}
