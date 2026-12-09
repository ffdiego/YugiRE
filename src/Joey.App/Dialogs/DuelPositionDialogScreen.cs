using System.Numerics;
using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    const string PositionDialogText = "Select display position of card."; // dlg 0xF7

    /// <summary>One native type-6 window; <paramref name="answer"/> gets true for Defense.</summary>
    sealed class PositionDialogView(object key, Card card, bool defenseFaceDown, Func<bool> isCurrent, Action<bool> answer)
    {
        public object Key { get; } = key;
        public Card Card { get; } = card;
        public bool DefenseFaceDown { get; } = defenseFaceDown;
        public Func<bool> IsCurrent { get; } = isCurrent;
        public Action<bool> Answer { get; } = answer;
        public NativePositionDialog Model { get; } = new();
        public NativeWindowDrag Drag { get; } = new();
        public PresentationTickClock Clock { get; } = new();
        public bool Submitted { get; set; }
    }

    static PositionDialogView? positionDialog;

    static bool PositionDefenseFaceDown(PendingEffectDecision request) => request.DefenseFaceDown;

    static void ShowPositionDialog(object key, Card card, bool defenseFaceDown, Func<bool> isCurrent, Action<bool> answer)
    {
        if (positionDialog is null || !Equals(positionDialog.Key, key))
            positionDialog = new PositionDialogView(key, card, defenseFaceDown, isCurrent, answer);
    }

    static Rectangle PositionCardBounds(int index, int centerY, int frameHeight)
    {
        var (x, y) = NativePositionDialog.CardCenter(index, centerY, frameHeight);
        bool defense = index == 1;
        int w = defense ? DuelCardLayout.MiniHeight : DuelCardLayout.MiniWidth;
        int h = defense ? DuelCardLayout.MiniWidth : DuelCardLayout.MiniHeight;
        return new Rectangle(x - w / 2, y - h / 2, w, h);
    }

    /// <summary>Runs every duel frame so the closing slide outlives the Core decision.</summary>
    static void AdvanceAndDrawPositionDialog(TimeSpan elapsed)
    {
        if (positionDialog is not { } view || dialogFrameEntries is null) return;
        if (!view.Submitted && !view.IsCurrent())
        {
            positionDialog = null;
            return;
        }
        var model = view.Model;
        var baseTexture = DialogTexture(dialogFrameEntries[0].Name);
        var (textWidth, textHeight) = MeasureDialogText(PositionDialogText, DialogTextWrapWidth(baseTexture.Width));
        int frameHeight = NativePositionDialog.FrameHeight(textHeight + NativeDialogText.BlockPadding);

        bool active = model.Settled && model.Selected is null && !view.Submitted;
        bool dragging = ContinueWindowDrag(view.Drag, active, baseTexture.Width, frameHeight);
        bool onCard = false;
        if (active && !dragging && !ConsoleCapturesInput)
        {
            using var space = new WindowSpace(view.Drag, draw: false);
            int? hovered = null;
            for (int i = 0; i < 2; i++)
                if (Hit(PositionCardBounds(i, NativeYesNoDialog.CenterY, frameHeight))) hovered = i;
            model.SetHover(hovered);
            int? pick = PointerPressed(MouseButton.Left) ? hovered
                : Raylib.IsKeyPressed(KeyboardKey.Enter) ? hovered : null;
            if (pick is int chosen && model.Select(chosen)) PlayDuelSound(DuelSoundCue.Decide);
            onCard = hovered is not null;
        }
        if (!dragging) BeginWindowDrag(view.Drag, active && model.Selected is null, baseTexture.Width, frameHeight, onCard);

        int updates = presentation.Style.PlayAnimations ? view.Clock.Advance(elapsed, presentation.Style) : 64;
        for (int i = 0; i < updates && !model.Closed; i++) model.Update();
        if (model.Closing && !view.Submitted && model.Answer is int index)
        {
            view.Submitted = true;
            view.Answer(index == 1);
        }
        if (model.Closed)
        {
            positionDialog = null;
            return;
        }

        using (new WindowSpace(view.Drag, draw: true))
            DrawPositionDialog(view, baseTexture, frameHeight, textWidth);
    }

    static void DrawPositionDialog(PositionDialogView view, Texture2D baseTexture, int frameHeight, int textWidth)
    {
        var model = view.Model;
        int centerY = NativeYesNoDialog.CenterY + NativeYesNoDialog.VerticalOffset(model.Counter, effectCosine);
        var bottomTexture = DialogTexture(dialogFrameEntries[1].Name);
        var rect = NativeYesNoDialog.BaseRect(centerY, frameHeight, baseTexture.Width, dialogFrameEntries[0].Value);
        Raylib.DrawTextureRec(baseTexture, new Rectangle(0, 0, rect.Width, Math.Min(rect.Height, baseTexture.Height)),
            new Vector2(rect.X, rect.Y), Color.White);
        var (bx, by) = NativeYesNoDialog.BottomOrigin(centerY, frameHeight, baseTexture.Width, dialogFrameEntries[1].Value);
        Raylib.DrawTexture(bottomTexture, bx, by, Color.White);
        if (!model.DrawsContents) return;

        var (tx, ty) = NativeYesNoDialog.TextOrigin(frameHeight, textWidth);
        DrawDialogText(PositionDialogText, tx, ty, DialogTextWrapWidth(baseTexture.Width), model.RevealedUnits);
        for (int i = 0; i < 2; i++)
        {
            bool defense = i == 1;
            var bounds = PositionCardBounds(i, centerY, frameHeight);
            var geometry = DuelCardLayout.InTransit(DuelCardLayout.BoardPortrait(DuelCardLayout.FrameCenter(ToCardBounds(bounds))),
                nearSide: true, defense, faceDown: defense && view.DefenseFaceDown);
            DrawDuelCard(view.Card, geometry);
            if (model.Blinking(i))
                Raylib.DrawRectangleRec(bounds, new Color(255, 255, 255, 0x40));
            if (model.Hovered == i && model.Selected is null) DrawFieldSelectionFrame(geometry, true);
        }
    }
}
