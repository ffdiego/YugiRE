using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    // Clicking a pile in the human input loop (00597E90, case 0xB) calls
    // 0040C940(side, zone - 0xB, -1, zone): for the Graveyard (zone 0xE) the
    // gravelist window (0043A060 mode 3). Filter -1 (00599E30, 0xFFFF) copies
    // every card of that Graveyard in storage order. A card click does nothing
    // in this mode (0043AD90 needs mode >= 6); right click or cancel closes it
    // (0043B043 -> 0043E0A0). Hovering a card focuses it.
    sealed record GraveyardBrowse(int Owner, Card[] Cards, SelectionListView View, DuelZone Zone = DuelZone.Graveyard);

    static GraveyardBrowse? graveyardBrowse;

    static bool GraveyardBrowseOpen => graveyardBrowse is not null;

    static bool TryOpenGraveyardBrowse()
    {
        if (!PointerPressed(MouseButton.Left)) return false;
        for (int player = 0; player < 2; player++)
        {
            int count = VisibleGraveCount(player);
            if (count == 0 || !Hit(ToRectangle(NativeDuelLayout.GraveBounds(player == ViewPlayer)))) continue;
            var cards = duel.Graveyard(player).Take(count).ToArray();
            if (CreateSelectionList(3, player, cards) is not { } view) return false;
            graveyardBrowse = new(player, cards, view);
            return true;
        }
        // V46: the own Fusion Deck (zone 0xC) opens the fusionlist window (mode 1). Whether the
        // opponent's can be browsed is not settled from the 00599E30 filter, so it stays closed.
        var fusion = duel.FusionDeck(ViewPlayer).ToArray();
        if (fusion.Length > 0 && Hit(ToRectangle(NativeDuelLayout.FusionDeckBounds(true))))
        {
            if (CreateSelectionList(1, ViewPlayer, fusion) is not { } view) return false;
            graveyardBrowse = new(ViewPlayer, fusion, view, Zone: DuelZone.FusionDeck);
            return true;
        }
        // V40: the removed-from-play pile (region 0F) opens the excludelist window (mode 4).
        for (int player = 0; player < 2; player++)
        {
            var banished = duel.Banished(player).ToArray();
            if (banished.Length == 0 || !Hit(BanishedPileBounds(player == ViewPlayer))) continue;
            if (CreateSelectionList(4, player, banished) is not { } view) return false;
            graveyardBrowse = new(player, banished, view, Zone: DuelZone.Banished);
            return true;
        }
        return false;
    }

    static int BrowsedCount(GraveyardBrowse browse) => browse.Zone switch
    {
        DuelZone.Banished => duel.Banished(browse.Owner).Count,
        DuelZone.FusionDeck => duel.FusionDeck(browse.Owner).Count,
        _ => VisibleGraveCount(browse.Owner)
    };

    static void DrawGraveyardBrowse(bool canStayOpen)
    {
        if (graveyardBrowse is not { } browse) return;
        if (!canStayOpen || BrowsedCount(browse) != browse.Cards.Length ||
            PointerPressed(MouseButton.Right) || Raylib.IsKeyPressed(KeyboardKey.Escape))
        {
            graveyardBrowse = null;
            return;
        }
        var view = browse.View;
        DrawNativeSelectionBackground(view, i => browse.Cards[i]);
        for (int slot = 0; slot < view.Window.VisibleCount; slot++)
        {
            int index = view.Window.CardIndexAtSlot(slot);
            if (index < 0 || index >= browse.Cards.Length) break;
            DrawNativeSelectionCard(view, browse.Cards[index], slot, chosen: false);
        }
        DrawNativeSelectionNavigation(view);
        // The focused card is the one shown in the sidebar.
        if (view.Window.SelectedCardIndex is int focus && focus >= 0 && focus < browse.Cards.Length &&
            !ReferenceEquals(detailCard, browse.Cards[focus]))
        {
            detailCard = browse.Cards[focus];
            detailShowsBack = false;
            duelDescriptionScroll = 0;
            activatedDetail = false;
        }
    }
}
