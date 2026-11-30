using Joey.Core;
using Raylib_cs;

static partial class Game
{
    private const int CardSelectionPageSize = 10;
    private static int cardSelectionPage;
    private static PendingCardSelection? activeSelectionRequest;
    private static bool selectionFaceDownDefense;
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
            selectionFaceDownDefense = false;
            cardSelectionPage = 0;
            // The native hand-reveal layout belongs to VISUALS. Use the
            // existing generic list instead of claiming deck/GY geometry.
            cardSelectionList = request.Source == CardSelectionSource.Hand ? null :
                CreateSelectionList(request.Source == CardSelectionSource.Graveyard ? 3 : 2,
                    request.Owner, request.EligibleCards.Select(option => option.Card).ToArray());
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
        string heading = $"P{request.Owner + 1}: {request.EffectResourceId} card selection";
        // Preserve the name that the legacy list printed below each card,
        // using the existing provisional heading (no new native geometry).
        if (cardSelectionList?.Window.SelectedCardIndex is int focus && focus >= 0 &&
            focus < request.EligibleCards.Count)
            heading = request.EligibleCards[focus].Card.Name;
        Label(heading, 250, 95, 21, Gold);
        string rule = request.RequiredAttributeCode is byte attribute
            ? $"attribute {attribute}, ATK <= 1500" : request.Filter.ToString();
        Label($"P{request.SourceSide + 1} {request.Source} -> {request.Destination} | {rule}", 250, 126, 17);
        Label(request.MinSelections == 0
            ? request.MaxSelections > 1
                ? $"Choose up to {request.MaxSelections} copies, then Done (or Skip)."
                : request.Destination == CardSelectionDestination.Hand
                    ? "Optional search: select a card to add to hand, or Skip."
                    : "Optional recruit: select a monster or Skip."
            : "Select one card (mandatory).", 250, 151, 13);

        bool queuedHandSelection = queuedDuel is not null && duel.UsesQueuedHandSelection(request);
        bool queuedFieldSelection = queuedDuel is not null && duel.UsesQueuedFieldSelection(request);
        // A card-class selection (A10) collects picks like the field selection; the effect moves them.
        bool zoneChoice = queuedDuel is not null && duel.UsesZoneChoice(request);
        bool multiPick = queuedFieldSelection || zoneChoice;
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
                    if (chosen) return;
                    queuedFieldPicks.Add((option.SourceIndex, default));
                    if (queuedFieldPicks.Count == request.MaxSelections)
                    {
                        if (SubmitZonePicks(request)) ClearDuelSelection();
                        else queuedFieldPicks.RemoveAt(queuedFieldPicks.Count - 1);
                    }
                    else message = $"Selected {queuedFieldPicks.Count}/{request.MaxSelections}.";
                    return;
                }
                if (queuedFieldSelection)
                {
                    if (chosen || !duel.TryCaptureQueuedFieldSelection(request, option.SourceIndex, out var target))
                    {
                        message = "Choose a distinct current occurrence.";
                        return;
                    }
                    queuedFieldPicks.Add((option.SourceIndex, target));
                    // Monster Reborn (005886C0 → 005ADB10) asks the position: window 0xF7.
                    if (queuedFieldPicks.Count == request.MaxSelections && duel.SelectionAsksPosition(request) &&
                        LoadDialogResources())
                    {
                        var picked = queuedFieldPicks.Select(p => p.Target).ToArray();
                        queuedFieldPicks.Clear();
                        ShowPositionDialog(("revival", request), option.Card, defenseFaceDown: false,
                            () => ReferenceEquals(duel.PendingCardSelection, request),
                            defense =>
                            {
                                if (duel.TrySubmitQueuedFieldSelection(request, picked, false, out message,
                                        faceUpDefense: defense)) ClearDuelSelection();
                            });
                        return;
                    }
                    if (queuedFieldPicks.Count == request.MaxSelections)
                    {
                        if (SubmitQueuedFieldPicks(request)) ClearDuelSelection();
                        else queuedFieldPicks.RemoveAt(queuedFieldPicks.Count - 1);
                    }
                    else message = $"Selected {queuedFieldPicks.Count}/{request.MaxSelections} copies.";
                    return;
                }
                bool resolved = duel.TrySubmitQueuedHandSelection(request, option.SourceIndex, out message);
                if (resolved && !ReferenceEquals(request, duel.PendingCardSelection))
                {
                    cardSelectionPage = 0;
                    ClearDuelSelection();
                }
                return;
            }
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
                if (zoneChoice ? SubmitZonePicks(request) : queuedFieldSelection && SubmitQueuedFieldPicks(request))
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
                ? duel.TrySubmitQueuedHandSelection(request, null, out message)
                : zoneChoice ? SubmitZonePicks(request) : queuedFieldSelection && SubmitQueuedFieldPicks(request);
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

    static bool SubmitZonePicks(PendingCardSelection request)
    {
        if (!duel.TrySubmitZoneChoice(request, queuedFieldPicks.Select(p => p.Index).ToArray(), out message,
                faceDownDefense: request.MaySelectFaceDownDefense && selectionFaceDownDefense)) return false;
        queuedFieldPicks.Clear();
        return true;
    }

    static bool SubmitQueuedFieldPicks(PendingCardSelection request)
    {
        if (!duel.TrySubmitQueuedFieldSelection(request, queuedFieldPicks.Select(p => p.Target).ToArray(),
                request.MaySelectFaceDownDefense && selectionFaceDownDefense, out message)) return false;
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
