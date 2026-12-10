using Joey.LookAndFeel;
using Joey.Core;
using Raylib_cs;

static partial class Game
{
    private const int CardSelectionPageSize = 10;
    private static int cardSelectionPage;
    private static PendingCardSelection? activeSelectionRequest;
    private static bool selectionFaceDownDefense;
    private static bool selectionPromptPending;
    const string ListTargetPrompt = "Select a card from the list that you wish to designate as target."; // dlg 0x5E
    private static SelectionListView? cardSelectionList;
    private static readonly List<(int Index, CardTarget Target)> queuedFieldPicks = [];

    // Native stable list when DAT supports it; legacy sandbox fallback otherwise.
    static void DrawCardSelectionOverlay()
    {
        var request = duel.PendingCardSelection;
        if (request is null)
        {
            activeSelectionRequest = null;
            queuedFieldPicks.Clear();
            cardSelectionList = null;
            return;
        }
        if (!ReferenceEquals(request, activeSelectionRequest))
        {
            activeSelectionRequest = request;
            queuedFieldPicks.Clear();
            handPickIntroShown = false;
            discardAskPending = false;
            selectionFaceDownDefense = false;
            cardSelectionPage = 0;
            // The native hand-reveal layout belongs to VISUALS. Use the
            // existing generic list instead of claiming deck/GY geometry.
            cardSelectionList = request.Source == CardSelectionSource.Hand ? null :
                CreateSelectionList(SelectionListMode(request), request.Owner,
                    request.EligibleCards.Select(option => option.Card).ToArray());
            // Proton capture 94 (Monster Reborn): 00593710 sets dlg 0x5E once 00599E30 finds candidates; the type-0
            // window shows it with OK and only then the list opens. Other sources use per-card texts (00592BB0),
            // not ported yet.
            // A card's own text (ChooseFromZone.Prompt, e.g. Elegant Egotist dlg 0x19) replaces it; "" opens the
            // list with no window (Skull Lair reopening its list, 0057CE80).
            selectionPromptPending = cardSelectionList is not null &&
                (request.Source == CardSelectionSource.Graveyard || request.Prompt is not null) &&
                request.Prompt is not "" && LoadDialogResources();
        }
        if (selectionPromptPending)
        {
            ShowPromptDialog(("list-prompt", request), request.Prompt ?? ListTargetPrompt,
                () => ReferenceEquals(duel.PendingCardSelection, request),
                () => { if (ReferenceEquals(activeSelectionRequest, request)) selectionPromptPending = false; });
            return;
        }

        if (IsOpponentHandPick(request))
        {
            ReadOpponentHandPick(request);
            return;
        }

        if (IsOwnHandPick(request))
        {
            ReadOwnHandPick(request);
            return;
        }

        int lastPage = Math.Max(0, (request.EligibleCards.Count - 1) / CardSelectionPageSize);
        cardSelectionPage = Math.Clamp(cardSelectionPage, 0, lastPage);
        if (cardSelectionList is { } native)
            DrawNativeSelectionBackground(native, i => request.EligibleCards[i].Card);
        else
        {
            Raylib.DrawRectangle(230, 80, 555, 502, new Color(9, 17, 26, 246));
            Raylib.DrawRectangleLines(230, 80, 555, 502, Gold);
        }
        bool nativeList = cardSelectionList is not null;
        string heading = $"P{request.Owner + 1}: {request.EffectResourceId} card selection";
        // Preserve the name that the legacy list printed below each card,
        // using the existing provisional heading (no new native geometry).
        if (cardSelectionList?.Window.SelectedCardIndex is int focus && focus >= 0 &&
            focus < request.EligibleCards.Count)
            heading = request.EligibleCards[focus].Card.Name;
        if (!nativeList) Label(heading, 250, 95, 21, Gold);
        string rule = request.RequiredAttributeCode is byte attribute
            ? $"attribute {attribute}, ATK <= 1500" : request.Filter.ToString();
        if (!nativeList) Label($"P{request.SourceSide + 1} {request.Source} -> {request.Destination} | {rule}", 250, 126, 17);
        if (!nativeList) Label(request.MinSelections == 0
            ? request.MaxSelections > 1
                ? $"Choose up to {request.MaxSelections} copies, then Done (or Skip)."
                : request.Destination == CardSelectionDestination.Hand
                    ? "Optional search: select a card to add to hand, or Skip."
                    : "Optional recruit: select a monster or Skip."
            : "Select one card (mandatory).", 250, 151, 13);

        bool queuedHandSelection = queuedDuel is not null && duel.UsesQueuedHandSelection(request);
        // A card-class selection (A10) collects picks like the field selection; the effect moves them.
        bool zoneChoice = queuedDuel is not null && duel.UsesZoneChoice(request);
        bool multiPick = zoneChoice;
        if (!queuedHandSelection && !multiPick)
        {
            message = "Legacy card selection is unsupported.";
            return;
        }
        int SelectedCount() => multiPick ? queuedFieldPicks.Count : 0;
        int visibleSlots = cardSelectionList?.Window.VisibleCount ?? CardSelectionPageSize;
        for (int slot = 0; slot < visibleSlots; slot++)
        {
            int index = cardSelectionList?.Window.CardIndexAtSlot(slot) ?? cardSelectionPage * CardSelectionPageSize + slot;
            if (index < 0 || index >= request.EligibleCards.Count) break;
            var option = request.EligibleCards[index];
            bool chosen = multiPick && queuedFieldPicks.Any(p => p.Index == option.SourceIndex);
            if (cardSelectionList is { } list ? DrawNativeSelectionCard(list, option.Card, slot, chosen)
                : DrawSelectionCard(option.Card, slot, chosen))
            {
                if (zoneChoice)
                {
                    if (chosen)
                    {
                        // 0043AF42: a click on a picked card takes it back and renumbers the rest.
                        if (nativeList) queuedFieldPicks.RemoveAll(p => p.Index == option.SourceIndex);
                        return;
                    }
                    queuedFieldPicks.Add((option.SourceIndex, default));
                    // 0043AF1D: the list ends by itself on the last pick it allows.
                    if (queuedFieldPicks.Count == request.MaxSelections) FinishZonePicks(request, option.Card);
                    else message = $"Selected {queuedFieldPicks.Count}/{request.MaxSelections}.";
                    return;
                }
                bool resolved = duel.Submit(new HandSelectionIntent(option.SourceIndex), out message);
                if (resolved && !ReferenceEquals(request, duel.PendingCardSelection))
                {
                    cardSelectionPage = 0;
                    ClearDuelSelection();
                }
                return;
            }
        }

        if (nativeList)
        {
            // 0043B047: no confirm button. The right button ends an "up to" list with its picks (modes
            // 0x18..0x27); with none picked, an optional list is skipped (inferred from the cancel of modes <= 5).
            if (!debugOverlay.CapturesPointerPress && PointerPressed(MouseButton.Right))
            {
                int count = SelectedCount();
                if (zoneChoice && count > 0 && count >= request.MinSelections)
                    FinishZonePicks(request, request.EligibleCards.First(o => o.SourceIndex == queuedFieldPicks[^1].Index).Card);
                else if (count == 0 && request.MinSelections == 0 &&
                         (queuedHandSelection ? duel.Submit(new HandSelectionIntent(null), out message)
                             : zoneChoice && SubmitZonePicks(request)))
                    ClearDuelSelection();
                return;
            }
            DrawNativeSelectionNavigation(cardSelectionList!);
            return;
        }

        if (request.MaySelectFaceDownDefense &&
            Button(selectionFaceDownDefense ? "Position: Set DEF" : "Position: ATK",
                250, 493, 190, 30))
            selectionFaceDownDefense = !selectionFaceDownDefense;

        if (request.MaxSelections > 1)
        {
            Label($"Selected: {SelectedCount()}/{request.MaxSelections}",
                449, 500, 13, Gold);
            if (Button("Done", 608, 493, 110, 30, SelectedCount() > 0 && SelectedCount() >= request.MinSelections))
            {
                if (zoneChoice && SubmitZonePicks(request))
                {
                    cardSelectionPage = 0;
                    ClearDuelSelection();
                }
                return;
            }
        }

        if (request.MinSelections == 0 &&
            SelectedCount() == 0 &&
            Button("Skip", 247, 531, 85, 30))
        {
            bool skipped = queuedHandSelection
                ? duel.Submit(new HandSelectionIntent(null), out message)
                : zoneChoice && SubmitZonePicks(request);
            if (skipped)
            {
                cardSelectionPage = 0;
                ClearDuelSelection();
            }
            return;
        }
        if (cardSelectionList is { } listView)
        {
            DrawNativeSelectionNavigation(listView);
            return;
        }
        if (Button("< Prev", 339, 531, 90, 30, cardSelectionPage > 0))
            cardSelectionPage--;
        Label($"{cardSelectionPage + 1}/{lastPage + 1}", 474, 537, 17, Gold);
        if (Button("Next >", 614, 531, 105, 30, cardSelectionPage < lastPage))
            cardSelectionPage++;
    }

    /// <summary>A pick from the chooser's own hand is made on the hand itself, as in the original: its prompts say
    /// "Select a Monster card for discard from your hand." (dlg 0x29), "Please select the Spell Card you wish to
    /// discard from your hand." (0x0C), "Discard from your hand." (0xEB), with no list, where list picks say
    /// "Select ... from the list" (0x16, 0x33, 0x3C). No window opens; the cards in hand are clicked.</summary>
    static bool IsOwnHandPick(PendingCardSelection request) =>
        request is { Source: CardSelectionSource.Hand } && request.Owner == ViewPlayer &&
        request.SourceSide == ViewPlayer && queuedDuel is not null &&
        (duel.UsesQueuedHandSelection(request) || duel.UsesZoneChoice(request));

    /// <summary>The hand card under the pointer (hoverHand, lifted by the usual hand hover) answers the pick when
    /// it is eligible. The original marks no eligible card (maintainer, 09/12/2026), so nothing is outlined; the
    /// prompt line with the pick count and the Skip/Done buttons are client adapters (native hand-pick cursor pending).</summary>
    static void ReadOwnHandPick(PendingCardSelection request)
    {
        if (request.Discards && duel.UsesZoneChoice(request) && LoadDialogResources() && LoadDialogTable() is { } table)
        {
            ReadEffectDiscard(request, table);
            return;
        }
        if (duel.UsesZoneChoice(request) && LoadDialogResources() &&
            (request.Prompt is not null || request.MinSelections == request.MaxSelections))
        {
            ReadNativeHandPick(request);
            return;
        }
        bool zoneChoice = duel.UsesZoneChoice(request);
        var visible = VisibleHand(ViewPlayer);
        CardSelectionCandidate? OptionAt(int slot) => slot < 0 || slot >= visible.Count ? null :
            request.EligibleCards.FirstOrDefault(option => ReferenceEquals(option.Card, visible[slot]));
        string what = request.Destination == CardSelectionDestination.Graveyard ||
                      request.Destination == CardSelectionDestination.Effect && request.Source == CardSelectionSource.Hand
            ? "Select from your hand" : $"Select from your hand ({request.Destination})";
        Label(request.MaxSelections > 1 ? $"{what}: {queuedFieldPicks.Count}/{request.MaxSelections}" : what + ".",
            10, 587, 11, Gold);
        if (OptionAt(hoverHand) is { } hovered && PointerPressed(MouseButton.Left))
        {
            if (zoneChoice)
            {
                if (queuedFieldPicks.Any(p => p.Index == hovered.SourceIndex)) return;
                queuedFieldPicks.Add((hovered.SourceIndex, default));
                if (queuedFieldPicks.Count == request.MaxSelections && !SubmitZonePicks(request))
                    queuedFieldPicks.RemoveAt(queuedFieldPicks.Count - 1);
                return;
            }
            if (duel.Submit(new HandSelectionIntent(hovered.SourceIndex), out message) &&
                !ReferenceEquals(request, duel.PendingCardSelection))
                ClearDuelSelection();
            return;
        }
        if (request.MaxSelections > 1 && queuedFieldPicks.Count >= Math.Max(1, request.MinSelections) &&
            Button("Done", 608, 562, 110, 30) && zoneChoice && SubmitZonePicks(request))
        {
            ClearDuelSelection();
            return;
        }
        if (request.MinSelections == 0 && queuedFieldPicks.Count == 0 && Button("Skip", 247, 562, 85, 30))
        {
            bool skipped = zoneChoice ? SubmitZonePicks(request) : duel.Submit(new HandSelectionIntent(null), out message);
            if (skipped) ClearDuelSelection();
        }
    }

    static bool handPickIntroShown;
    static bool discardAskPending;

    /// <summary>
    /// A card effect's discard from the own hand, as 005BCC70 presents it: the type-8 window (DiscardCountDialogScreen)
    /// counts the cards still owed and the cards are clicked in the hand, with no caption or buttons. The Cheerful
    /// Coffin (00589030) shows dlg 0x29 with OK first, takes one card per window and asks dlg 0x28 before each next.
    /// </summary>
    static void ReadEffectDiscard(PendingCardSelection request, NativeDialogTable table)
    {
        bool coffin = NativeDiscardCountDialog.AsksBeforeEachDiscard(request.EffectResourceId);
        bool Current() => ReferenceEquals(duel.PendingCardSelection, request);
        if (coffin && !handPickIntroShown)
        {
            ShowPromptDialog(("discard-intro", request), table[NativeDiscardCountDialog.CoffinIntroText], Current,
                () => { if (Current()) handPickIntroShown = true; });
            return;
        }
        if (coffin && discardAskPending)
        {
            ShowYesNoDialog(("discard-more", request, queuedFieldPicks.Count),
                table[NativeDiscardCountDialog.CoffinContinueText], Current, yes =>
                {
                    if (!Current()) return;
                    discardAskPending = false;
                    if (!yes && SubmitZonePicks(request)) ClearDuelSelection();
                });
            return;
        }
        if (yesNoDialog is not null || !PointerPressed(MouseButton.Left)) return;
        var visible = VisibleHand(ViewPlayer);
        if (hoverHand < 0 || hoverHand >= visible.Count) return;
        var hovered = request.EligibleCards.FirstOrDefault(option => ReferenceEquals(option.Card, visible[hoverHand]));
        if (hovered is null || queuedFieldPicks.Any(p => p.Index == hovered.SourceIndex)) return;
        queuedFieldPicks.Add((hovered.SourceIndex, default));
        bool more = queuedFieldPicks.Count < request.MaxSelections && request.EligibleCards
            .Any(option => queuedFieldPicks.All(p => p.Index != option.SourceIndex));
        if (coffin && more) discardAskPending = true;
        else if (queuedFieldPicks.Count >= request.MaxSelections || coffin)
        {
            if (SubmitZonePicks(request)) ClearDuelSelection();
            else queuedFieldPicks.RemoveAt(queuedFieldPicks.Count - 1);
        }
    }

    /// <summary>
    /// A card effect's pick from the own hand as the original asks it: the card's text with OK first when it has
    /// one (Chosen One 0x49/0x4B, The Flute of Summoning Dragon 0x24), then clicks in the hand, with no caption or
    /// buttons; the picks are admitted once the count is reached.
    /// </summary>
    static void ReadNativeHandPick(PendingCardSelection request)
    {
        bool Current() => ReferenceEquals(duel.PendingCardSelection, request);
        if (request.Prompt is { } prompt && !handPickIntroShown)
        {
            ShowPromptDialog(("hand-pick-prompt", request), prompt, Current,
                () => { if (Current()) handPickIntroShown = true; });
            return;
        }
        if (yesNoDialog is not null || !PointerPressed(MouseButton.Left)) return;
        var visible = VisibleHand(ViewPlayer);
        if (hoverHand < 0 || hoverHand >= visible.Count) return;
        var hovered = request.EligibleCards.FirstOrDefault(option => ReferenceEquals(option.Card, visible[hoverHand]));
        if (hovered is null || queuedFieldPicks.Any(p => p.Index == hovered.SourceIndex)) return;
        queuedFieldPicks.Add((hovered.SourceIndex, default));
        if (queuedFieldPicks.Count < request.MaxSelections) return;
        if (SubmitZonePicks(request)) ClearDuelSelection();
        else queuedFieldPicks.RemoveAt(queuedFieldPicks.Count - 1);
    }

    /// <summary>
    /// 005BCEC0 (005BCC70 kind 5, 005A9B50): a pick from the opponent's hand (Confiscation, The Forceful Sentry).
    /// The human sees OK dlg 0xF4, then the opponent's hand turns face-up in place (00579930 bits 3 and 4) and the
    /// hovered card is clicked (005AA440(0x10000)); the hand turns face-down again at once. Proton capture
    /// (10/12/2026): the cards stay rotated, the hover drop, frame and detail panel are the usual ones.
    /// </summary>
    static bool IsOpponentHandPick(PendingCardSelection request) =>
        request is { Source: CardSelectionSource.Hand } && request.Owner == ViewPlayer &&
        request.SourceSide != ViewPlayer && cpuOpponent is not null && queuedDuel is not null &&
        duel.UsesZoneChoice(request) && LoadDialogResources() && LoadDialogTable() is not null;

    const int OpponentHandPromptText = 0xF4; // "Select 1 card from your opponent's hand."

    /// <summary>The opponent's hand is face-up while its pick is open, after the OK of dlg 0xF4.</summary>
    static bool OpponentHandRevealed => duel.PendingCardSelection is { } request &&
        ReferenceEquals(request, activeSelectionRequest) && handPickIntroShown && IsOpponentHandPick(request);

    static void ReadOpponentHandPick(PendingCardSelection request)
    {
        bool Current() => ReferenceEquals(duel.PendingCardSelection, request);
        if (!handPickIntroShown)
        {
            ShowPromptDialog(("opponent-hand-prompt", request), LoadDialogTable()![OpponentHandPromptText], Current,
                () => { if (Current()) handPickIntroShown = true; });
            return;
        }
        if (yesNoDialog is not null || !PointerPressed(MouseButton.Left)) return;
        var visible = VisibleHand(1 - ViewPlayer);
        if (hoverCpuHand < 0 || hoverCpuHand >= visible.Count) return;
        var hovered = request.EligibleCards.FirstOrDefault(option => ReferenceEquals(option.Card, visible[hoverCpuHand]));
        if (hovered is null || queuedFieldPicks.Any(p => p.Index == hovered.SourceIndex)) return;
        queuedFieldPicks.Add((hovered.SourceIndex, default));
        if (queuedFieldPicks.Count < request.MaxSelections) return;
        if (SubmitZonePicks(request)) ClearDuelSelection();
        else queuedFieldPicks.RemoveAt(queuedFieldPicks.Count - 1);
    }

    /// <summary>Cards a card effect still asks the viewed human to discard in the current native window.</summary>
    static int OwedEffectDiscards()
    {
        if (duel.PendingCardSelection is not { Discards: true } request || !IsOwnHandPick(request) ||
            !ReferenceEquals(request, activeSelectionRequest) || !duel.UsesZoneChoice(request)) return 0;
        if (!NativeDiscardCountDialog.AsksBeforeEachDiscard(request.EffectResourceId))
            return Math.Max(0, request.MaxSelections - queuedFieldPicks.Count);
        return handPickIntroShown && !discardAskPending && yesNoDialog is null ? 1 : 0;
    }

    /// <summary>
    /// The picks are complete. A summon that may be Set asks the position first, with the native type-6 window
    /// (generic Special Summon processor 005AB830 → 005BF9C0 case 6), instead of a list button.
    /// </summary>
    static void FinishZonePicks(PendingCardSelection request, Card shown)
    {
        if (request.MaySelectFaceDownDefense && queuedFieldPicks.Count == 1 && cardSelectionList is not null)
        {
            var picks = queuedFieldPicks.ToList();
            ShowPositionDialog(request, shown, defenseFaceDown: true,
                () => ReferenceEquals(duel.PendingCardSelection, request),
                defense =>
                {
                    queuedFieldPicks.Clear();
                    queuedFieldPicks.AddRange(picks);
                    selectionFaceDownDefense = defense;
                    if (SubmitZonePicks(request)) ClearDuelSelection();
                });
            return;
        }
        if (SubmitZonePicks(request)) ClearDuelSelection();
        else queuedFieldPicks.RemoveAt(queuedFieldPicks.Count - 1);
    }

    /// <summary>
    /// The 0040C940 mode of an effect's list. A pick from the Graveyard is a selectlist mode, not the gravelist browse
    /// (3): Monster Reborn opens mode 6 (005936D4, Proton capture 94); multi-picks follow 0043AD90 (6 + N exactly N,
    /// 0x17 + N up to N). Banished keeps the Graveyard layout and the Deck mode 2 (both provisional).
    /// </summary>
    static int SelectionListMode(PendingCardSelection request) => request.HandAndDeck ? 6 : request.Source switch
    {
        CardSelectionSource.Graveyard => request.MaxSelections <= 1 ? 6
            : request.MinSelections == request.MaxSelections ? 6 + request.MaxSelections : 0x17 + request.MaxSelections,
        CardSelectionSource.Banished => 3,
        _ => 2
    };

    static bool SubmitZonePicks(PendingCardSelection request)
    {
        if (!duel.Submit(new ZoneChoiceIntent(queuedFieldPicks.Select(p => p.Index).ToArray(),
                request.MaySelectFaceDownDefense && selectionFaceDownDefense), out message)) return false;
        queuedFieldPicks.Clear();
        return true;
    }

    static bool DrawSelectionCard(Card card, int slot, bool chosen, string? source = null, bool selectable = true)
    {
        int x = 247 + slot % 5 * 106, y = 182 + slot / 5 * 155;
        var bounds = new Rectangle(x, y, 87, 112);
        Raylib.DrawRectangleRec(bounds, Panel);
        DrawArtwork(card, x + 3, y + 3, 81, 104);
        bool hovered = selectable && Hit(bounds);
        Raylib.DrawRectangleLinesEx(bounds, chosen || hovered ? 3 : 1,
            chosen ? Color.Lime : hovered ? Color.White : selectable ? Gold : Color.Gray);
        string name = card.Name;
        while (name.Length > 4 && MeasureLabel(name, 12) > 98) name = name[..^1];
        if (name.Length < card.Name.Length) name = name[..^3] + "...";
        Label(name, x, y + 116, 12);
        if (source is not null) Label(source, x, y + 131, 12, Gold);
        return hovered && PointerPressed(MouseButton.Left);
    }
}
