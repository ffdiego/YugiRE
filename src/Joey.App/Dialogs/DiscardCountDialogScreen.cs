using System.Numerics;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    /// <summary>The native type-8 window (<see cref="NativeDiscardCountDialog"/>) of one end-of-turn discard.</summary>
    sealed class DiscardCountDialogView
    {
        public NativeDiscardCountDialog Model { get; } = new();
        public NativeWindowDrag Drag { get; } = new();
        public PresentationTickClock Clock { get; } = new();
    }

    static DiscardCountDialogView? discardCountDialog;

    /// <summary>Discards owed in the open window: end of turn, or a card effect's discard (005BCC70).</summary>
    static int OwedHandDiscards => HumanOwesEndDiscards ? duel.PendingEndDiscards : OwedEffectDiscards();

    static bool HumanOwesEndDiscards =>
        duel.PendingEndDiscards > 0 && !duel.GameOver && duel.ActivePlayer == ViewPlayer &&
        OnlineInputOpen && (HotSeat || duel.ActivePlayer == HumanSide);

    /// <summary>
    /// Runs every duel frame. The window opens while the viewed human owes discards and only informs: the cards
    /// are clicked in the hand (UseHandAction), as in the original.
    /// </summary>
    static void AdvanceAndDrawDiscardCountDialog(TimeSpan elapsed)
    {
        if (discardCountDialog is null)
        {
            if (OwedHandDiscards <= 0 || !LoadDialogResources()) return;
            discardCountDialog = new DiscardCountDialogView();
        }
        if (dialogFrameEntries is null) return;
        var view = discardCountDialog;
        var model = view.Model;
        int remaining = OwedHandDiscards;
        var baseTexture = DialogTexture(dialogFrameEntries[0].Name);
        string text = NativeDiscardCountDialog.DialogText;
        var (textWidth, textHeight) = MeasureDialogText(text, DialogTextWrapWidth(baseTexture.Width));
        int frameHeight = NativeDiscardCountDialog.FrameHeight(textHeight + NativeDialogText.BlockPadding);

        bool active = model.Settled && remaining > 0;
        if (!ContinueWindowDrag(view.Drag, active, baseTexture.Width, frameHeight))
            BeginWindowDrag(view.Drag, active, baseTexture.Width, frameHeight, onControl: false);

        int updates = presentation.Style.PlayAnimations ? view.Clock.Advance(elapsed, presentation.Style) : 64;
        for (int i = 0; i < updates && !model.Closed; i++) model.Update(remaining);
        if (model.Closed)
        {
            discardCountDialog = null;
            return;
        }

        using (new WindowSpace(view.Drag, draw: true))
            DrawDiscardCountDialog(model, remaining, baseTexture, frameHeight, textWidth);
    }

    static void DrawDiscardCountDialog(NativeDiscardCountDialog model, int remaining, Texture2D baseTexture,
        int frameHeight, int textWidth)
    {
        int centerY = NativeYesNoDialog.CenterY + NativeYesNoDialog.VerticalOffset(model.Counter, effectCosine);
        var bottomTexture = DialogTexture(dialogFrameEntries![1].Name);
        var rect = NativeYesNoDialog.BaseRect(centerY, frameHeight, baseTexture.Width, dialogFrameEntries[0].Value);
        Raylib.DrawTextureRec(baseTexture, new Rectangle(0, 0, rect.Width, Math.Min(rect.Height, baseTexture.Height)),
            new Vector2(rect.X, rect.Y), Color.White);
        var (bx, by) = NativeYesNoDialog.BottomOrigin(centerY, frameHeight, baseTexture.Width, dialogFrameEntries[1].Value);
        Raylib.DrawTexture(bottomTexture, bx, by, Color.White);
        if (!model.Settled) return;

        var (tx, ty) = NativeYesNoDialog.TextOrigin(frameHeight, textWidth);
        DrawDialogText(NativeDiscardCountDialog.DialogText, tx, ty, DialogTextWrapWidth(baseTexture.Width),
            model.RevealedUnits);
        // data/mini/list_card.txt entry 0 (card_ura.bmp), drawn at half the mini size.
        var back = graphics.Texture(DatGraphics.MiniCardBack);
        int w = back.Width, h = back.Height; // 005F3004/005F3008: the mini sprite size
        for (int i = 0; i < remaining; i++)
        {
            var (cx, cy) = NativeDiscardCountDialog.CardCenter(i, remaining, baseTexture.Width, frameHeight, w, h);
            Raylib.DrawTexturePro(back, new Rectangle(0, 0, back.Width, back.Height),
                new Rectangle(cx - w / 4, cy - h / 4, w / 2, h / 2), Vector2.Zero, 0, Color.White);
        }
    }
}
