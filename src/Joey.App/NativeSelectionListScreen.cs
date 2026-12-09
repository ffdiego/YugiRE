using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;
using System.Numerics;

static partial class Game
{
    static bool useLegacySelection;

    // A partial renderer of the stable branch of 0043B280, integrated
    // into live Core selections. The existing controls still submit the
    // same requests; no synthetic card effects or second rules queue.
    sealed class SelectionListView(NativeSelectionManifest manifest, int count, int mode, NativeListScrollBar? scroll)
    {
        public int Mode { get; } = mode;
        /// <summary>V48: the native scroll bar, when the list holds more than five cards (not the fusion mode 1).</summary>
        public NativeListScrollBar? Scroll { get; } = scroll;
        public PresentationTickClock ScrollClock { get; } = new();
        public bool ScrollPressPending { get; set; }
        public NativeSelectionManifest Manifest { get; } = manifest;
        public NativeSelectionWindow Window { get; } = new(count);
        public NativeSelectionBackground Background => Manifest.Background(Window.TotalCards);
        public Vector2? LastPointer { get; set; }
        /// <summary>V47: the list is a native window too (0043AD50 → 0043E140).</summary>
        public NativeWindowDrag Drag { get; } = new();

        public void EnterStableBranch()
        {
            // Skip, rather than approximate, the unresolved transition.
            // The clock and origin will be wired once evidenced.
            Window.AdvanceOpening(8);
        }
    }

    static SelectionListView? CreateSelectionList(int mode, int owner, IReadOnlyList<Card> candidates)
    {
        if (useLegacySelection) return null;
        var manifest = graphics.SelectionManifest(mode, owner, ViewPlayer);
        if (manifest is null) return null;
        if (candidates.Any(card => graphics.Artwork.MiniFor(card) is null))
        {
            Console.Error.WriteLine("[selection] legacy fallback: missing original miniature");
            return null;
        }
        NativeListScrollBar? scroll = null;
        if (candidates.Count > NativeSelectionWindow.VisibleSlots && mode != 1)
        {
            try
            {
                scroll = NativeListScrollBar.Parse(graphics.ReadText(manifest.ScrollManifest), @"j\duel\list\");
                scroll.SetRange(candidates.Count);
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or KeyNotFoundException)
            {
                Console.Error.WriteLine("[selection] provisional navigation: " + ex.Message);
            }
        }
        var view = new SelectionListView(manifest, candidates.Count, mode, scroll);
        view.EnterStableBranch();
        return view;
    }

    static void DrawNativeSelectionBackground(SelectionListView view, Func<int, Card> candidateAt)
    {
        var texture = graphics.Texture(view.Background.Resource);
        var bounds = NativeSelectionManifest.BackgroundBounds(texture.Width, texture.Height);
        bool dragging = ContinueWindowDrag(view.Drag, true, texture.Width, texture.Height);
        bool onCard = false;
        using (var space = new WindowSpace(view.Drag, draw: true))
        {
            Raylib.DrawTexture(texture, bounds.X, bounds.Y, Color.White);
            if (!dragging) onCard = FocusSelectionUnderPointer(view, candidateAt, texture.Height);
            // 0043B487: the scroll bar is drawn over the background, under the cards.
            if (view.Scroll is { } scroll && AdvanceAndDrawListScroll(view, scroll, bounds, dragging)) onCard = true;
        }
        if (!dragging) BeginWindowDrag(view.Drag, true, texture.Width, texture.Height, onCard);
    }

    /// <summary>Keyboard and pointer focus, in window space. True when the pointer is on a card.</summary>
    static bool FocusSelectionUnderPointer(SelectionListView view, Func<int, Card> candidateAt, int backgroundHeight)
    {
        bool onCard = false;
        for (int slot = 0; slot < view.Window.VisibleCount; slot++)
        {
            var art = graphics.Texture(graphics.Artwork.MiniFor(candidateAt(view.Window.CardIndexAtSlot(slot)))!);
            if (Hit(ToRectangle(NativeSelectionManifest.SlotBounds(slot, backgroundHeight,
                    view.Background.SlotYOffset, art.Width, art.Height)))) onCard = true;
        }
        if (Raylib.IsKeyPressed(KeyboardKey.Right)) view.Window.MoveNext();
        else if (Raylib.IsKeyPressed(KeyboardKey.Left)) view.Window.MovePrevious();
        else if (view.LastPointer != mouse)
        {
            // Client mouse adapter, not a claim about native input.
            // Focus before drawing all cards, so there is only one frame.
            for (int slot = 0; slot < view.Window.VisibleCount; slot++)
            {
                int index = view.Window.CardIndexAtSlot(slot);
                var card = candidateAt(index);
                var art = graphics.Texture(graphics.Artwork.MiniFor(card)!);
                var cardBounds = NativeSelectionManifest.SlotBounds(slot, backgroundHeight,
                    view.Background.SlotYOffset, art.Width, art.Height);
                if (Hit(ToRectangle(cardBounds)))
                {
                    view.Window.FocusVisibleSlot(slot);
                    break;
                }
            }
        }
        view.LastPointer = mouse;
        return onCard;
    }

    static bool DrawNativeSelectionCard(SelectionListView view, Card card, int slot,
        bool chosen, bool selectable = true)
    {
        var bg = graphics.Texture(view.Background.Resource);
        var texture = graphics.Texture(graphics.Artwork.MiniFor(card)!);
        var bounds = NativeSelectionManifest.SlotBounds(slot, bg.Height,
            view.Background.SlotYOffset, texture.Width, texture.Height);
        var rect = ToRectangle(bounds);
        using var space = new WindowSpace(view.Drag, draw: true);
        Raylib.DrawTexture(texture, bounds.X, bounds.Y, Color.White);
        bool focused = view.Window.SelectedSlot == slot;
        // Reuse the already integrated original mini focus sprite. The
        // selection-specific variant/disabled marker and selected count
        // are not claimed as recovered; retain existing client feedback.
        if (focused)
            DrawFieldSelectionFrame(new CardRenderGeometry(bounds, 0, false, null), true);
        if (chosen || !selectable)
            Raylib.DrawRectangleLinesEx(rect, chosen ? 3 : 1, chosen ? Color.Lime : Color.Gray);
        if (!selectable) return false;
        if (Hit(rect) && PointerPressed(MouseButton.Left))
        {
            view.Window.FocusVisibleSlot(slot);
            return true;
        }
        return focused && Raylib.IsKeyPressed(KeyboardKey.Enter);
    }

    /// <summary>004869A0 Updates and 0043BDE0, in window space. True when the bar took the press.</summary>
    static bool AdvanceAndDrawListScroll(SelectionListView view, NativeListScrollBar scroll, CardBounds background,
        bool dragging)
    {
        var (x0, y0) = NativeListScrollBar.Origin(scroll, background.X + background.Width / 2, background.Y,
            view.Manifest.ScrollAuxiliary);
        int along = (int)MathF.Floor(mouse.X) - x0, across = (int)MathF.Floor(mouse.Y) - y0;
        bool held = !dragging && !ConsoleCapturesInput && Raylib.IsMouseButtonDown(MouseButton.Left);
        bool pressed = !dragging && PointerPressed(MouseButton.Left);
        scroll.SetPosition(view.Window.ScrollOffset);
        // A press waits for the next native Update instead of being lost between ticks.
        view.ScrollPressPending |= pressed;
        int updates = presentation.Style.PlayAnimations
            ? view.ScrollClock.Advance(TimeSpan.FromSeconds(Raylib.GetFrameTime()), presentation.Style) : 1;
        bool taken = view.ScrollPressPending && scroll.Region(along, across) != 0;
        for (int i = 0; i < updates; i++)
        {
            scroll.Update(along, across, held, view.ScrollPressPending);
            view.ScrollPressPending = false;
        }
        view.Window.ScrollTo(scroll.Position);

        var bar = scroll.Sprites[0];
        if (!NativeListScrollBar.IsBlank(bar.Resource))
        {
            var texture = graphics.CornerKeyedBitmapTexture(bar.Resource);
            Raylib.DrawTexture(texture, background.X + background.Width / 2 - texture.Width / 2, y0, Color.White);
        }
        DrawScrollSprite(scroll.Sprites[1], x0 + scroll.Button + scroll.BoxPosition(), y0);
        DrawScrollSprite(scroll.Sprites[scroll.ArrowSprite(-1)], x0, y0);
        DrawScrollSprite(scroll.Sprites[scroll.ArrowSprite(1)], x0 + scroll.Button + scroll.Bar, y0);
        return taken || scroll.Region(along, across) != 0;
    }

    static void DrawScrollSprite(NativeScrollSprite sprite, int x, int y)
    {
        if (NativeListScrollBar.IsBlank(sprite.Resource)) return;
        var texture = sprite.Resource.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)
            ? graphics.CornerKeyedBitmapTexture(sprite.Resource) : graphics.Texture(sprite.Resource);
        Raylib.DrawTexture(texture, x - sprite.OffsetX, y - sprite.OffsetY, Color.White);
    }

    static void DrawNativeSelectionNavigation(SelectionListView view)
    {
        // V48: the native bar replaces these; without more than five cards the list has no navigation.
        if (view.Scroll is not null || view.Window.TotalCards <= NativeSelectionWindow.VisibleSlots) return;
        // Client adapters for the native event 3/4 navigation. Reuse the
        // provisional buttons until the scroll submanifest geometry is known.
        var window = view.Window;
        if (Button("< Prev", 339, 531, 90, 30, window.SelectedCardIndex > 0))
            window.MovePrevious();
        Label(window.TotalCards == 0 ? "0/0" : $"{window.SelectedCardIndex + 1}/{window.TotalCards}",
            474, 537, 17, Gold);
        if (Button("Next >", 614, 531, 105, 30,
            window.SelectedCardIndex >= 0 && window.SelectedCardIndex < window.TotalCards - 1))
            window.MoveNext();
    }
}
