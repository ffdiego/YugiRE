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
    sealed record GraveyardBrowse(int Owner, Card[] Cards, SelectionListView View);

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
        return false;
    }

    static void DrawGraveyardBrowse(bool canStayOpen)
    {
        if (graveyardBrowse is not { } browse) return;
        if (!canStayOpen || VisibleGraveCount(browse.Owner) != browse.Cards.Length ||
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
