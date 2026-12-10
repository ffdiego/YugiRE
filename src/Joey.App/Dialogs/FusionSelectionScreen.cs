using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    private static PendingFusionSummon? activeFusionRequest;
    private static FusionSummonOption? selectedFusionResult;
    private static readonly List<FusionMaterial> selectedFusionMaterials = [];
    private static int fusionPage;
    private static bool fusionDefensePosition;
    private static SelectionListView? fusionSelectionList;
    private static bool fusionListInitialized;

    enum FusionStage { ResultPrompt, ResultList, MaterialPrompt, Materials }
    private static FusionStage fusionStage;

    /// <summary>
    /// Polymerization's selector 005921C0 (also Fusion Gate, via 00591739), human side: state 0x80 sets dlg 0x5B
    /// (type-0 OK window); 0x7F opens the list in mode 6 (0040C940(side, 6, …)), one pick that ends it; after it,
    /// dlg 0x5C/0x5D (2/3 materials, 005919B0) in the OK window; 0x7D takes the materials by clicks on the own field
    /// (region 0) or hand (region 0xB), refusing silently what 00592040/00568580/0056A030 reject; the right button
    /// (00A54E54 &amp; 0x102) clears the marks (00486D20) and goes back to 0x7E, which asks 0x5C/0x5D again. When the
    /// last one is taken the summon goes through 005ADB10 (position window). The native selector has no cancel;
    /// Backspace is a client adapter. Without the DAT the procedural fallback stays.
    /// </summary>
    static void DrawFusionSelection(PendingFusionSummon request)
    {
        if (!ReferenceEquals(request, activeFusionRequest))
        {
            activeFusionRequest = request;
            ResetFusionChoice();
        }
        if (Raylib.IsKeyPressed(KeyboardKey.Backspace))
        {
            duel.Submit(new CancelFusionIntent(), out message);
            ClearDuelSelection();
            ResetFusionChoice();
            return;
        }
        if (request.Owner == ViewPlayer && LoadDialogResources() && LoadDialogTable() is { } table)
            DrawNativeFusionSelection(request, table);
        else DrawLegacyFusionSelection(request);
    }

    static void DrawNativeFusionSelection(PendingFusionSummon request, NativeDialogTable table)
    {
        bool Current() => ReferenceEquals(duel.PendingFusionSummon, request);
        switch (fusionStage)
        {
            case FusionStage.ResultPrompt:
                ShowPromptDialog(("fusion-result", request), table[0x5B], Current, () =>
                {
                    if (ReferenceEquals(activeFusionRequest, request)) fusionStage = FusionStage.ResultList;
                });
                return;
            case FusionStage.ResultList:
                if (!fusionListInitialized)
                {
                    fusionSelectionList = CreateSelectionList(6, request.Owner,
                        request.Options.Select(option => option.Result).ToArray());
                    fusionListInitialized = true;
                }
                if (fusionSelectionList is not { } list)
                {
                    DrawLegacyFusionSelection(request);
                    return;
                }
                DrawNativeSelectionBackground(list, i => request.Options[i].Result);
                for (int slot = 0; slot < list.Window.VisibleCount; slot++)
                {
                    int index = list.Window.CardIndexAtSlot(slot);
                    if (index < 0 || index >= request.Options.Count) break;
                    if (!DrawNativeSelectionCard(list, request.Options[index].Result, slot, false)) continue;
                    // Mode 6: one pick ends the list (0043AD90).
                    selectedFusionResult = request.Options[index];
                    fusionSelectionList = null;
                    fusionListInitialized = false;
                    fusionStage = FusionStage.MaterialPrompt;
                    return;
                }
                return;
            case FusionStage.MaterialPrompt:
                if (selectedFusionResult is not { } chosen) { fusionStage = FusionStage.ResultPrompt; return; }
                selectedFusionMaterials.Clear();
                // 005919B0 counts 2 or 3; only those set a text.
                int? text = chosen.Recipe.Count switch { 2 => 0x5C, 3 => 0x5D, _ => null };
                if (text is int id)
                    ShowPromptDialog(("fusion-materials", request, chosen, fusionMaterialRound), table[id], Current, () =>
                    {
                        if (ReferenceEquals(activeFusionRequest, request)) fusionStage = FusionStage.Materials;
                    });
                else fusionStage = FusionStage.Materials;
                return;
            case FusionStage.Materials:
                if (selectedFusionResult is not { } result) return;
                if (!fusionMarksReleasing)
                {
                    ReadFusionMaterialPick(request, result);
                    return;
                }
                if (!PickMarksReleased) return;
                // Then 005ADB10 asks the position: the Core's SummonPosition decision after the materials leave.
                var materials = selectedFusionMaterials.Select(m => new FusionMaterialRef(m.Zone, m.Index)).ToArray();
                if (duel.Submit(new FusionSummonIntent(result.DeckIndex, materials, null), out message))
                {
                    ClearDuelSelection();
                    ResetFusionChoice();
                }
                else fusionMarksReleasing = false;
                return;
        }
    }

    /// <summary>Materials picked on the hand/field in the native flow, for the attached marks.</summary>
    static IReadOnlyList<FusionMaterial> PickedFusionMaterials() =>
        fusionStage == FusionStage.Materials && activeFusionRequest is { } request &&
        ReferenceEquals(duel.PendingFusionSummon, request) ? selectedFusionMaterials : [];

    // The picks are complete and their marks play the release outro before the materials leave.
    private static bool fusionMarksReleasing;

    // Bumped by each right-button restart so the 0x5C/0x5D window opens again.
    private static int fusionMaterialRound;

    static void ReadFusionMaterialPick(PendingFusionSummon request, FusionSummonOption result)
    {
        var visible = VisibleHand(ViewPlayer);
        // The picks carry the attached fusion mark (DrawPickMarks).
        if (Raylib.IsMouseButtonReleased(MouseButton.Right))
        {
            selectedFusionMaterials.Clear();
            fusionMaterialRound++;
            fusionStage = FusionStage.MaterialPrompt;
            return;
        }
        if (!PointerPressed(MouseButton.Left)) return;
        FusionMaterial? clicked = null;
        if (hoverHand >= 0 && hoverHand < visible.Count)
            clicked = result.Materials.FirstOrDefault(m => m.Zone == FusionMaterialZone.Hand &&
                ReferenceEquals(m.Card, visible[hoverHand]));
        clicked ??= result.Materials.FirstOrDefault(m => m.Zone == FusionMaterialZone.Field &&
            Hit(ZoneBounds(request.Owner, m.Index, false)));
        // 0x7D answers a refused click by staying put, with no message.
        if (clicked is null || selectedFusionMaterials.Contains(clicked) ||
            !duel.CanCompleteFusionSelection(result, [.. selectedFusionMaterials, clicked])) return;
        selectedFusionMaterials.Add(clicked);
        // Complete: state 100 releases every mark (00407B70); the materials leave once all marks are done.
        if (selectedFusionMaterials.Count == result.Recipe.Count) fusionMarksReleasing = true;
    }

    static void DrawLegacyFusionSelection(PendingFusionSummon request)
    {

        var result = selectedFusionResult;
        int options = result?.Materials.Count ?? request.Options.Count;
        if (!fusionListInitialized)
        {
            fusionSelectionList = CreateSelectionList(1, request.Owner, result is null
                ? request.Options.Select(option => option.Result).ToArray()
                : result.Materials.Select(material => material.Card).ToArray());
            fusionListInitialized = true;
        }
        if (fusionSelectionList is { } native)
            DrawNativeSelectionBackground(native, i => result is null ? request.Options[i].Result : result.Materials[i].Card);
        else
        {
            Raylib.DrawRectangle(230, 80, 555, 502, new Color(9, 17, 26, 246));
            Raylib.DrawRectangleLines(230, 80, 555, 502, Gold);
        }
        string heading = request.Spell.Name;
        if (result is null && fusionSelectionList?.Window.SelectedCardIndex is int selectedIndex &&
            selectedIndex >= 0 && selectedIndex < options)
            heading = request.Options[selectedIndex].Result.Name;
        Label(heading, 250, 95, 21, Gold);
        int lastPage = (options - 1) / CardSelectionPageSize;
        Label(result is null ? "Choose a Fusion Monster." : $"Choose materials for {result.Result.Name}.",
            250, 126, 16);
        if (result is not null)
        {
            string help = duel.FirstFreeMonsterZone() < 0
                ? "Use a monster from the field to free a zone."
                : "Choose materials from your hand or field.";
            // Preserve source-occurrence identity in the provisional help
            // line, since identical miniature art can appear in both zones.
            if (fusionSelectionList?.Window.SelectedCardIndex is int focus && focus >= 0 && focus < options)
            {
                var material = result.Materials[focus];
                help = $"{material.Card.Name} | {material.Zone} {material.Index + 1}";
            }
            Label(help, 250, 151, 13);
        }

        int visibleSlots = fusionSelectionList?.Window.VisibleCount ?? CardSelectionPageSize;
        for (int slot = 0; slot < visibleSlots; slot++)
        {
            int index = fusionSelectionList?.Window.CardIndexAtSlot(slot) ?? fusionPage * CardSelectionPageSize + slot;
            if (index < 0 || index >= options) break;
            if (result is null)
            {
                bool picked = fusionSelectionList is { } list
                    ? DrawNativeSelectionCard(list, request.Options[index].Result, slot, false)
                    : DrawSelectionCard(request.Options[index].Result, slot, false);
                if (!picked) continue;
                selectedFusionResult = request.Options[index];
                fusionPage = 0;
                fusionSelectionList = null;
                fusionListInitialized = false;
                return;
            }
            var material = result.Materials[index];
            bool chosen = selectedFusionMaterials.Contains(material);
            bool selectable = chosen || duel.CanCompleteFusionSelection(result, [.. selectedFusionMaterials, material]);
            bool pickedMaterial = fusionSelectionList is { } materialList
                ? DrawNativeSelectionCard(materialList, material.Card, slot, chosen, selectable)
                : DrawSelectionCard(material.Card, slot, chosen, $"{material.Zone} {material.Index + 1}", selectable);
            if (!pickedMaterial)
                continue;
            if (chosen) selectedFusionMaterials.Remove(material);
            else selectedFusionMaterials.Add(material);
            return;
        }

        if (result is not null)
        {
            if (Button("Choose result", 247, 493, 135, 30))
            {
                ResetFusionChoice();
                return;
            }
            Label($"{selectedFusionMaterials.Count}/{result.Recipe.Count}", 394, 502, 15);
            bool complete = selectedFusionMaterials.Count == result.Recipe.Count &&
                (duel.FirstFreeMonsterZone() >= 0 ||
                 selectedFusionMaterials.Any(material => material.Zone == FusionMaterialZone.Field));
            if (Button("Summon", 614, 493, 105, 30, complete))
            {
                CommitHumanFusion(request, result);
                return;
            }
        }

        if (Button("Cancel", 247, 531, 85, 30))
        {
            duel.Submit(new CancelFusionIntent(), out message);
            ClearDuelSelection();
            ResetFusionChoice();
            return;
        }
        if (fusionSelectionList is { } listView)
        {
            DrawNativeSelectionNavigation(listView);
            return;
        }
        if (Button("< Prev", 339, 531, 90, 30, fusionPage > 0)) fusionPage--;
        Label($"{fusionPage + 1}/{lastPage + 1}", 474, 537, 17, Gold);
        if (Button("Next >", 614, 531, 105, 30, fusionPage < lastPage)) fusionPage++;
    }

    static void ResetFusionChoice()
    {
        selectedFusionResult = null;
        selectedFusionMaterials.Clear();
        fusionPage = 0;
        fusionSelectionList = null;
        fusionListInitialized = false;
        fusionDefensePosition = false;
        fusionStage = FusionStage.ResultPrompt;
        fusionMarksReleasing = false;
    }

    static void CommitHumanFusion(PendingFusionSummon request, FusionSummonOption result)
    {
        // Polymerization's primary 005921C0 summons through 005ADB10: position window 0xF7.
        if (LoadDialogResources())
        {
            var materials = selectedFusionMaterials.ToList();
            ShowPositionDialog(("fusion", request), result.Result, defenseFaceDown: false,
                () => ReferenceEquals(duel.PendingFusionSummon, request),
                defense =>
                {
                    if (duel.Submit(new FusionSummonIntent(result.DeckIndex,
                        [.. materials.Select(m => new FusionMaterialRef(m.Zone, m.Index))], defense), out message))
                    {
                        ClearDuelSelection();
                        ResetFusionChoice();
                    }
                });
            return;
        }
        if (duel.Submit(new FusionSummonIntent(result.DeckIndex,
            [.. selectedFusionMaterials.Select(m => new FusionMaterialRef(m.Zone, m.Index))], fusionDefensePosition), out message))
        {
            ClearDuelSelection();
            ResetFusionChoice();
        }
    }
}
