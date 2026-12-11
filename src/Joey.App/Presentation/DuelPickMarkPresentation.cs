using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    /// <summary>A picked Fusion material: a field monster slot, or a card in the own hand.</summary>
    readonly record struct PickMarkKey(int Side, int Slot, Card? HandCard);

    sealed class PickMark
    {
        // Constructor 004874C0 starts the counter and angle (+14/+18) at zero.
        public NativeAttachedFusionTimeline Timeline { get; } = new(0);
        public NativeFusionSprite? Pass { get; set; }
        /// <summary>Set by the release command (00407B70 → virtual +14): the counter runs on to 384.</summary>
        public bool Released { get; set; }
    }

    /// <summary>Every released mark has ended (00486D30 finds none active), so the material moves may start.</summary>
    static bool PickMarksReleased => pickMarks.Values.All(mark => mark.Released && !mark.Timeline.Active);

    static readonly Dictionary<PickMarkKey, PickMark> pickMarks = [];
    static readonly PresentationTickClock pickMarkClock = new();

    /// <summary>
    /// A picked tribute: the sacrifice object (0059DF40 → 00486CA0 → 004879A0 → 00486D80, vtable 005DBD24,
    /// duel/effect/sacrifice.txt) created in mode 0, so its Update 00487060 stops at counter 128. The constructor
    /// draws its eight star origins once. Committing the summon (00407AC0 → 00486CC0 → 00487B00) finds the mark and
    /// releases it (virtual +14) instead of creating a new one; the hold then becomes the queued TributePlacement.
    /// </summary>
    sealed class TributeHold(CardPoint[] origins)
    {
        public CardPoint[] Origins { get; } = origins;
        public int Updates { get; set; }
        /// <summary>The aura angle (+18h) its Draws have accumulated.</summary>
        public int Angle { get; set; }
        /// <summary>Set once the summon is submitted: the mark holds until Joey.Core tributes this card.</summary>
        public Card? Committed { get; set; }
        /// <summary>Its TributePlacement is queued: it keeps turning until the step plays.</summary>
        public bool Queued { get; set; }
        /// <summary>The step is playing: the released counter and angle take over from here.</summary>
        public bool Playing { get; set; }
    }

    static readonly Dictionary<(int Side, int Zone), TributeHold> tributeHolds = [];
    static readonly PresentationTickClock tributeHoldClock = new();

    static TributeHold NewTributeHold(int side, int zone)
    {
        Span<int> radii = stackalloc int[NativeSetFrame.ParticleCount];
        for (int i = 0; i < radii.Length; i++)
            radii[i] = Random.Shared.Next(NativeSetFrame.MinimumRadius, NativeSetFrame.MaximumRadius + 1);
        var center = DuelCardLayout.Center(DuelCardZone.Monster, side == ViewPlayer, zone);
        return new TributeHold(NativeTributeFrame.ParticleOrigins(center, radii, effectCosine));
    }

    // The picked Tributes as (side, zone): own zones, then the opponent's monster lent by Soul Exchange.
    static IEnumerable<(int Side, int Zone)> PickedTributeZones() =>
        tributeZones.Select(zone => (ViewPlayer, zone)).Concat(lentTribute is int lent ? [(1 - ViewPlayer, lent)] : []);

    /// <summary>The human summon was submitted: keep each picked mark held until its tribute event.</summary>
    static void CommitTributeHolds()
    {
        foreach (var (side, zone) in PickedTributeZones())
        {
            var key = (side, zone);
            if (!tributeHolds.TryGetValue(key, out var hold)) tributeHolds[key] = hold = NewTributeHold(side, zone);
            hold.Committed = duel.Monsters[side, zone];
        }
    }

    /// <summary>00487B00 with an existing mark: the release continues from the held counter, with its origins.</summary>
    static bool TryTakeTributeHold(DuelMonsterTribute tribute, out TributeHold hold)
    {
        if (tributeHolds.TryGetValue((tribute.Player, tribute.Zone), out hold!) &&
            ReferenceEquals(hold.Committed, tribute.Card) && !hold.Queued)
        {
            if (presentation.Style.PlayAnimations) hold.Queued = true;
            else tributeHolds.Remove((tribute.Player, tribute.Zone));
            return true;
        }
        return false;
    }

    static void DrawTributeHolds(TimeSpan elapsed)
    {
        foreach (var (key, hold) in tributeHolds.ToList())
        {
            bool stale = hold.Queued
                ? hold.Playing || !cardEffects.Pending.Any(step => step.Kind is TributePlacement t && t.Hold == hold)
                : hold.Committed is { } card
                ? !ReferenceEquals(duel.Monsters[key.Side, key.Zone], card)
                : !choosingTributes || !PickedTributeZones().Contains((key.Side, key.Zone));
            if (stale) tributeHolds.Remove(key);
        }
        if (choosingTributes)
            foreach (var (side, zone) in PickedTributeZones())
                if (!tributeHolds.ContainsKey((side, zone)))
                    tributeHolds[(side, zone)] = NewTributeHold(side, zone);
        if (tributeHolds.Count == 0)
        {
            tributeHoldClock.Reset();
            return;
        }

        int updates = tributeHoldClock.Advance(elapsed, presentation.Style);
        foreach (var ((side, zone), hold) in tributeHolds)
        {
            if (!presentation.Style.PlayAnimations) hold.Updates = NativeTributeFrame.HoldUpdates;
            else
                for (int i = 0; i < updates; i++)
                {
                    // Mode 0 holds the counter at 128, yet every Draw still turns the aura.
                    hold.Updates = Math.Min(NativeTributeFrame.HoldUpdates, hold.Updates + 1);
                    hold.Angle += NativeTributeFrame.AngleStep(
                        NativeTributeFrame.CounterAt(hold.Updates, released: false), effectCosine);
                }
            // A queued hold is drawn by its waiting step, over the card snapshot.
            if (hold.Queued || duel.Monsters[side, zone] is null) continue;
            DrawTributeFrame(side, zone, NativeTributeFrame.FromUpdate(hold.Updates, released: false, effectCosine,
                duel.DefensePosition[side, zone]), hold.Angle, hold.Origins);
        }
    }

    /// <summary>
    /// The mark on each picked Fusion material: the attached fusion object (00486CE0 → 00487C70 →
    /// 004874C0, vtable 005DBD54, resource 0 of duel/effect/fusion.txt, Update 004877B0, Draw 004877F0) centred on
    /// the card. While the picks go on it is not released, so it grows to the wait counter 128 and spins there.
    /// A dropped pick disappears at once, as 00486D20 clears the active flag of every mark. Once the Fusion
    /// materials are complete, 005921C0 state 100 releases them (00407B70): the counter runs to 384 and the
    /// materials leave only when every mark is done. The 00422C00 compositor is the
    /// existing raylib adapter of the fusion review, not a pixel-parity claim.
    /// </summary>
    static void DrawPickMarks(TimeSpan elapsed)
    {
        DrawTributeHolds(elapsed);
        var wanted = new HashSet<PickMarkKey>();
        foreach (var material in PickedFusionMaterials())
            wanted.Add(material.Zone == FusionMaterialZone.Hand
                ? new(ViewPlayer, -1, material.Card) : new(ViewPlayer, material.Index, null));
        foreach (var gone in pickMarks.Keys.Where(key => !wanted.Contains(key)).ToList()) pickMarks.Remove(gone);
        foreach (var key in wanted) pickMarks.TryAdd(key, new PickMark());
        if (fusionMarksReleasing)
            foreach (var mark in pickMarks.Values) mark.Released = true;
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
                // Instant profile: no Update runs, so show the mark at its resting counter (or end it at once).
                while (mark.Timeline.Active &&
                       (mark.Released || mark.Timeline.Counter < NativeAttachedFusionTimeline.WaitCounter))
                    mark.Timeline.AdvanceNativeUpdate(mark.Released);
                mark.Pass = mark.Timeline.Active ? mark.Pass ?? mark.Timeline.Draw(true, effectCosine) : null;
                continue;
            }
            for (int i = 0; i < updates; i++)
            {
                mark.Timeline.AdvanceNativeUpdate(mark.Released);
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
