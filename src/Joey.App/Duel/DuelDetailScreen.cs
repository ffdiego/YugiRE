using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;
using System.Numerics;

static partial class Game
{
    static Card? detailCard;
    static bool detailShowsBack = true;
    static Card? lastHoveredDetail;
    static bool lastHoveredWasBack;
    static bool hadHoveredTarget;
    static bool activatedDetail;
    static int duelDescriptionScroll;
    static readonly NativeLifePointPresentation[] lifeDisplays = [new(8000), new(8000)];
    static readonly PresentationTickClock lifeClock = new();

    static void AdvanceLifePresentation(TimeSpan elapsed)
    {
        // Core updates LP immediately, but its presentation must not start
        // while a spell is still activating or an attack/flip/destruction
        // animation is pending. In particular, never reveal damage while the
        // sword is travelling. The LP catch-up is itself a motion barrier to
        // keep CPU/turn actions from starting another move mid-number.
        AdvanceCommandPacing(elapsed);
        if (battleResultSequence is not null && battleResultUpdates < NativeBattleResult.Updates)
            battleResultUpdates += Math.Min(NativeBattleResult.Updates - battleResultUpdates,
                battleResultClock.Advance(elapsed, presentation.Style));
        // A battle change prepared by the battle result that never reaches Core (Kuriboh) is cancelled once the duel
        // is idle. Hypothesis: the original's cancel point (0047C550) is not recovered.
        if (queuedDuel?.IsBusy != true)
            for (int player = 0; player < lifeDisplays.Length; player++)
                if (lifeDisplays[player].Prepared && lifeDisplays[player].Displayed == NativeLifePointPresentation.ClampToNativeDisplay(duel.Life[player]))
                    lifeDisplays[player].CancelNativeChange();
        if (CardMotionBusy && presentation.Style.PlayAnimations) return;
        var damage = queuedDuel is { Active.Command: DamageCommand command, ActiveResult.Outcome: CommandOutcome.Applied }
            ? command : null;
        for (int player = 0; player < lifeDisplays.Length; player++)
        {
            long previous=(long)lifeDisplays[player].Displayed+lifeDisplays[player].PendingDelta;
            int next=NativeLifePointPresentation.ClampToNativeDisplay(duel.Life[player]);
            // A prepared battle change already sounded; it waits for Core and then only pauses and releases.
            if(!lifeDisplays[player].Prepared && previous!=next)PlayDuelSound(next<previous?DuelSoundCue.Damage:DuelSoundCue.Heal);
            int anchorSlot = damage?.Side == player ? damage.AffectedCombatantSlot ?? -1 : -1;
            lifeDisplays[player].SetLogicalLife(duel.Life[player], presentation.Style.PlayAnimations, anchorSlot,
                NativeLifePointPresentation.CommandPauseUpdates);
        }
        int updates = lifeClock.Advance(elapsed, presentation.Style);
        for (int player = 0; player < lifeDisplays.Length; player++)
            for (int update = 0; update < updates && lifeDisplays[player].Animating; update++)
                lifeDisplays[player].AdvanceNativeUpdate();
    }

    // The battle result (031) hold: 00414110 state 7, after the sword.
    static long? battleResultSequence;
    static int battleResultUpdates;
    static readonly PresentationTickClock battleResultClock = new();

    static bool BattleResultHolding(QueuedDuelCommand command, CommandResult result)
    {
        if (!presentation.Style.PlayAnimations || result.Outcome != CommandOutcome.Applied ||
            result.BattleCalculation is not { Defender: not null } calculation) return false;
        if (battleResultSequence != command.Sequence)
        {
            if (MotionBusy) return true; // the sword (033) first
            battleResultSequence = command.Sequence;
            battleResultUpdates = 0;
            battleResultClock.Reset();
            bool sounded = false;
            foreach (var damage in calculation.PlannedDamage)
            {
                if (damage.Amount <= 0) continue;
                lifeDisplays[damage.Side].PrepareHeldChange(-damage.Amount, damage.AffectedCombatantSlot ?? -1);
                if (!sounded) PlayDuelSound(DuelSoundCue.Damage);
                sounded = true;
            }
            return true;
        }
        return battleResultUpdates < NativeBattleResult.Updates;
    }

    static void ResetDuelDetail()
    {
        battleResultSequence = null;
        battleResultUpdates = 0;
        ResetCommandPacing();
        lifeClock.Reset();
        for (int player = 0; player < lifeDisplays.Length; player++)
            lifeDisplays[player].Reset(duel.Life[player]);
        detailCard = null;
        detailShowsBack = true; // The sidebar always starts with the DAT back.
        lastHoveredDetail = null;
        lastHoveredWasBack = false;
        hadHoveredTarget = false;
        duelDescriptionScroll = 0;
        activatedDetail = false;
        graveyardBrowse = null;
    }

    static void ShowPlayedCardDetail(Card card, bool hiddenFromPlayer = false)
    {
        // Set cards belonging to the CPU are unknown to the human. Show
        // the back, not a Card object, even though Core has its identity.
        detailCard = hiddenFromPlayer ? null : card;
        detailShowsBack = hiddenFromPlayer;
        duelDescriptionScroll = 0;
        activatedDetail = true;
    }

    static void ShowActivatedDetail(Card card) => ShowPlayedCardDetail(card);

    static void UpdateDuelDetail()
    {
        // No object beneath the pointer is NOT a request to clear the panel.
        // Keep the last inspected face or back until another valid card
        // (including an unknown opponent card) is hovered.
        var target = FindHoveredDuelCard();
        bool enteredNewCard = target is { } hovering &&
            (!hadHoveredTarget ||
             !ReferenceEquals(hovering.Card, lastHoveredDetail) ||
             hovering.Back != lastHoveredWasBack);
        // A played card becomes the sidebar focus even if the pointer has
        // not moved from its previous card. Only a NEW hover takes over.
        hadHoveredTarget = target.HasValue;
        lastHoveredDetail = target?.Card;
        lastHoveredWasBack = target?.Back ?? false;
        if (activatedDetail || !enteredNewCard || target is not { } hovered) return;
        detailCard = hovered.Card;
        detailShowsBack = hovered.Back;
        duelDescriptionScroll = 0;
    }

    // A known card is available for the detail panel; an opponent's hidden
    // card is represented exclusively as a back; null means no hit at all.
    static (Card? Card, bool Back)? FindHoveredDuelCard()
    {
        var near = VisibleHand(ViewPlayer);
        for (int slot = near.Count - 1; slot >= 0; slot--)
        {
            if (IncomingTransferInFlight(ViewPlayer, slot, near[slot])) continue;
            if (Hit(HandBounds(slot))) return (near[slot], false);
        }

        if (cpuOpponent is not null)
        {
            int opponent = 1 - ViewPlayer;
            var far = VisibleHand(opponent);
            if (hoverCpuHand >= 0 && hoverCpuHand < far.Count &&
                !IncomingTransferInFlight(opponent, hoverCpuHand, far[hoverCpuHand]))
                return OpponentHandRevealed ? (far[hoverCpuHand], false) : (null, true);
        }

        for (int player = 0; player < 2; player++)
        {
            bool own = player == ViewPlayer;
            // The Graveyard is public: its top card is shown for either side.
            int graves = VisibleGraveCount(player);
            if (graves > 0 && Hit(ToRectangle(NativeDuelLayout.GraveBounds(own))))
                return (duel.Graveyard(player)[graves - 1], false);
            if (duel.FieldSpells[player] is Card fieldCard && Hit(FieldZoneBounds(player)))
                return !own && duel.FieldSpellFaceDown[player]
                    ? (null, true) : (fieldCard, false);
            for (int zone = 0; zone < 5; zone++)
            {
                if (Hit(ZoneBounds(player, zone, false)) &&
                    IsHiddenAttackTargetBeforeImpact(player, zone))
                    return (null, true);
                if (duel.Monsters[player, zone] is Card monster && !FusionResultHidden(player, zone) &&
                    !ControlTransferInFlight(player, zone, monster) && Hit(ZoneBounds(player, zone, false)))
                    return !own && duel.MonsterFaceDown[player, zone]
                        ? (null, true) : (monster, false);
                if (duel.Spells[player, zone] is Card spell &&
                    Hit(ZoneBounds(player, zone, true)))
                    return !own && duel.SpellFaceDown[player, zone]
                        ? (null, true) : (spell, false);
            }
        }
        return null;
    }

    // 0047C660: meter base, then the fill cropped to
    // floor(min(displayed, 8000) * fillWidth / 8000), both 1:1 at the
    // lifepoint.txt positions; the digits go on top.
    static void DrawLifeBar(int player, bool near)
    {
        if (graphics.LifePointLayout is not { } layout) return;
        var baseSprite = graphics.Texture(near ? DatGraphics.LifeBackgroundNear : DatGraphics.LifeBackgroundFar);
        var fillSprite = graphics.Texture(near ? DatGraphics.LifeFillNear : DatGraphics.LifeFillFar);
        var meter = near ? layout.MeterNear : layout.MeterFar;
        var fill = near ? layout.FillNear : layout.FillFar;
        Raylib.DrawTexture(baseSprite, meter.X, meter.Y, Color.White);
        int filled = NativeLifeHud.FilledBarPixels(lifeDisplays[player].Displayed, fillSprite.Width);
        if (filled <= 0) return;
        Raylib.DrawTextureRec(fillSprite, new Rectangle(0, 0, filled, fillSprite.Height),
            new Vector2(fill.X, fill.Y), Color.White);
    }

    static void DrawLifeDigits(int player, bool near)
    {
        int displayed = lifeDisplays[player].Displayed;
        if (graphics.LifePointLayout is not { } layout)
        {
            Label(displayed.ToString(), 74, near ? 557 : 9, 19, Gold);
            return;
        }
        // 004803C0: right to left from the manifest X, one glyph width per digit.
        var font = graphics.Texture(DatGraphics.LifeNumberFont);
        int glyphWidth = NativeLifeHud.GlyphWidth(font.Width, NativeLifeHud.DigitGlyphCount);
        int[] digits = NativeLifeHud.DecimalGlyphs(displayed);
        int x = layout.DigitRightX - digits.Length * glyphWidth;
        int y = near ? layout.DigitNearY : layout.DigitFarY;
        foreach (int digit in digits)
        {
            Raylib.DrawTextureRec(font, new Rectangle(digit * glyphWidth, 0, glyphWidth, font.Height),
                new Vector2(x, y), Color.White);
            x += glyphWidth;
        }
    }

    static void DrawLifeFloatingDigits()
    {
        if (!presentation.Style.PlayAnimations) return;
        // Draw 0047C660 invokes 004806F0 while the signed delta remains.
        // Use the actual 10..12 glyph atlas descriptor from number.txt.
        for (int player = 0; player < 2; player++)
        {
            var counter = lifeDisplays[player];
            if (counter.PendingDelta == 0) continue;
            int variant = counter.PendingDelta > 0 ? 1 : 0;
            if (graphics.LifeFloatingGlyphColumns[variant] is not int columns) continue;
            var texture = graphics.Texture(DatGraphics.LifeFloatingFonts[variant]);
            if (texture.Width % columns != 0) continue;

            int sourceGlyphWidth = NativeLifeHud.GlyphWidth(texture.Width, columns);
            int sourceGlyphHeight = texture.Height;
            // Actual number.txt: damage00/01.bmp each have 12 glyphs in a
            // 192x40 atlas, so preserve the 16x40 source samples. The 32px
            // height cap was an invented resize, not a verified native rule.
            int glyphWidth = sourceGlyphWidth, glyphHeight = sourceGlyphHeight;
            int phase = counter.RampCounter * 2; // native Draw forwards the full ramp
            var glyphs = NativeFloatingLifeDigits.Sample(counter.PendingDelta, phase,
                glyphWidth, glyphHeight, columns, effectCosine);
            bool near = player == ViewPlayer;
            // 0047C660 resolves the slot (or central spell slot for -1),
            // then centers the FULL signed number, not its right edge.
            var anchor = NativeLifeHud.FloatingNumberAnchor(near, counter.AnchorSlot);
            var origin = NativeLifeHud.FloatingNumberOrigin(anchor, counter.PendingDelta,
                glyphWidth, glyphHeight, columns);
            int right = origin.X, top = origin.Y;
            foreach (var glyph in glyphs)
                Raylib.DrawTexturePro(texture,
                    new Rectangle(glyph.GlyphIndex * sourceGlyphWidth, 0,
                                  sourceGlyphWidth, sourceGlyphHeight),
                    new Rectangle(right + glyph.XOffsetPixels, top + glyph.YOffsetPixels,
                                  glyphWidth, glyphHeight),
                    Vector2.Zero, 0, Color.White);
        }
    }

    static void DrawDuelDetail()
    {
        activatedDetail = false;

        // detail/detail.bmp has already been drawn as the background in
        // DuelScreen. Do NOT cover its native LP top/bottom frames or card
        // description area with solid raylib Panel rectangles.
        DrawLifeBar(1 - ViewPlayer, near: false);
        DrawLifeBar(ViewPlayer, near: true);
        DrawLifeDigits(1 - ViewPlayer, near: false);
        DrawLifeDigits(ViewPlayer, near: true);
        if (detailShowsBack)
        {
            var bounds = NativeDetailPanel.PreviewBounds;
            DrawCardBack(bounds.X, bounds.Y, bounds.Width, bounds.Height);
            return; // No identity, ATK/DEF, name or description for CPU cards.
        }
        if (detailCard is not { } card) return;

        var preview = NativeDetailPanel.PreviewBounds;
        DrawArtwork(card, preview.X, preview.Y, preview.Width, preview.Height);

        // 0041B3E0 builds native rich text: name, optional monster ATK/DEF,
        // description; 0041BE80 supplies the actual 184px text viewport.
        // English font GDI face comes from 0040F650 / 00544B80.
        const int size = NativeDetailPanel.EnglishTextSize;
        Font? normalFont = duelTheme.DetailTextFont(bold: false);
        Font? titleFont = duelTheme.DetailTextFont(bold: true);
        int Measure(string value) =>
            normalFont is Font font
                ? (int)MathF.Ceiling(Raylib.MeasureTextEx(font, value, size, 0).X)
                : Raylib.MeasureText(value, size);

        // 0041B3E0: name, then "[Type]" for monsters, then the description; ATK/DEF is drawn
        // apart, below the scrolling text (0041BB40).
        var lines = NativeDetailPanel.Wrap(card.Name,
            card.IsMonster ? NativeDetailPanel.TypeLine(card.ClassCode) : null, card.Description, Measure);
        int visibleLines = NativeDetailPanel.VisibleLineCount(card.IsMonster);
        // 0041C6D0 applies the mouse wheel to the description wherever the pointer is.
        if (!GraveyardBrowseOpen)
            duelDescriptionScroll -= (int)Raylib.GetMouseWheelMove() * 3;
        duelDescriptionScroll = NativeDetailPanel.ClampScroll(
            duelDescriptionScroll, lines.Count, visibleLines);

        // The native panel is clipped; unbounded text should never cover
        // the LP bar, card image or adjacent duel field.
        Raylib.BeginScissorMode(NativeDetailPanel.TextX,
            NativeDetailPanel.TextY, NativeDetailPanel.TextWidth,
            NativeDetailPanel.TextBottomFor(card.IsMonster) - NativeDetailPanel.TextY);
        for (int i = 0; i < visibleLines && i + duelDescriptionScroll < lines.Count; i++)
        {
            var line = lines[i + duelDescriptionScroll];
            uint sourceColor = line.Kind switch
            {
                NativeDetailPanel.LineKind.Name => NativeDetailPanel.NameColorRef,
                NativeDetailPanel.LineKind.Stats => NativeDetailPanel.StatsColorRef,
                _ => NativeDetailPanel.DescriptionColorRef
            };
            var (r, g, b) = NativeDetailPanel.DecodeColorRef(sourceColor);
            var color = new Color((int)r, (int)g, (int)b, 255);
            int y = NativeDetailPanel.TextY + i * NativeDetailPanel.EnglishLineAdvance;
            Font? font = line.Kind == NativeDetailPanel.LineKind.Name ? titleFont : normalFont;
            if (font is Font loaded)
                Raylib.DrawTextEx(loaded, line.Value,
                    new Vector2(NativeDetailPanel.TextX, y), size, 0, color);
            else
                Raylib.DrawText(line.Value, NativeDetailPanel.TextX, y, size, color);
        }
        Raylib.EndScissorMode();
        if (card.IsMonster) DrawDetailMonsterRow(card, titleFont, size);
    }

    // 0041BB40: Attribute and Type icons (icon.txt, frame = code - 1) and "ATK/%4d DEF/%4d" in bold,
    // right-aligned, on the row below the scrolling text.
    static void DrawDetailMonsterRow(Card card, Font? boldFont, int size)
    {
        int y = NativeDetailPanel.BottomRowY;
        void Icon(string resource, int frames, int code, int x)
        {
            if (code < 1 || code > frames) return;
            var texture = graphics.CornerKeyedBitmapTexture(resource);
            int width = texture.Width / frames;
            Raylib.DrawTextureRec(texture, new Rectangle((code - 1) * width, 0, width, texture.Height), new Vector2(x, y), Color.White);
        }
        Icon(NativeDetailPanel.AttributeIcons, NativeDetailPanel.AttributeIconFrames,
            NativeDetailPanel.AttributeCode(card.ClassCode, card.Properties), NativeDetailPanel.AttributeIconX);
        Icon(NativeDetailPanel.TypeIcons, NativeDetailPanel.TypeIconFrames, card.ClassCode, NativeDetailPanel.TypeIconX);
        string stats = NativeDetailPanel.StatsText(card.Attack, card.Defense);
        var (r, g, b) = NativeDetailPanel.DecodeColorRef(NativeDetailPanel.StatsTextColorRef);
        var color = new Color((int)r, (int)g, (int)b, 255);
        if (boldFont is Font font)
        {
            float width = Raylib.MeasureTextEx(font, stats, size, 0).X;
            Raylib.DrawTextEx(font, stats, new Vector2(NativeDetailPanel.StatsRight - MathF.Ceiling(width), y), size, 0, color);
        }
        else Raylib.DrawText(stats, NativeDetailPanel.StatsRight - Raylib.MeasureText(stats, size), y, size, color);
    }
}
