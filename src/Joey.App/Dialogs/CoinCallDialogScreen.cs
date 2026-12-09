using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    const string CoinCallText = "Coin-toss Selection:"; // dlg 0x38
    const string CoinStrip = NativeCoinResources.Prefix + "coin_rotate.bmp";

    /// <summary>The native type-7 coin call window (<see cref="NativeCoinCallDialog"/>) for one Core decision.</summary>
    sealed class CoinCallDialogView(long id)
    {
        public long Id { get; } = id;
        public NativeCoinCallDialog Model { get; } = new();
        public NativeWindowDrag Drag { get; } = new();
        public PresentationTickClock Clock { get; } = new();
        public bool Submitted { get; set; }
    }

    static CoinCallDialogView? coinCallDialog;

    static void ShowCoinCallDialog(long id)
    {
        if (coinCallDialog?.Id != id) coinCallDialog = new CoinCallDialogView(id);
    }

    /// <summary>Runs every duel frame so the closing rise outlives the Core decision.</summary>
    static void AdvanceAndDrawCoinCallDialog(TimeSpan elapsed)
    {
        if (coinCallDialog is not { } view || dialogFrameEntries is null) return;
        if (!view.Submitted && queuedDuel?.PendingDecision?.Id != view.Id)
        {
            coinCallDialog = null; // answered elsewhere (console, script, new duel)
            return;
        }
        var model = view.Model;
        var baseTexture = DialogTexture(dialogFrameEntries[0].Name);
        var (textWidth, textHeight) = MeasureDialogText(CoinCallText, DialogTextWrapWidth(baseTexture.Width));
        int frameHeight = NativeCoinCallDialog.FrameHeight(textHeight + NativeDialogText.BlockPadding);
        var strip = graphics.CornerKeyedBitmapTexture(CoinStrip);
        int coinWidth = strip.Width / NativeCoinCallDialog.CoinFrames;

        bool dragging = ContinueWindowDrag(view.Drag, model.AcceptsInput, baseTexture.Width, frameHeight);
        bool onCoin = false;
        if (model.AcceptsInput && !dragging && !ConsoleCapturesInput)
        {
            using var space = new WindowSpace(view.Drag, draw: false);
            // 00440FA5..00440FEC: left/right put the pointer on a coin.
            if (Raylib.IsKeyPressed(KeyboardKey.Left) || Raylib.IsKeyPressed(KeyboardKey.Right))
            {
                int coin = Raylib.IsKeyPressed(KeyboardKey.Left) ? 0 : 1;
                var (x, y) = NativeCoinCallDialog.CoinOrigin(coin, frameHeight, coinWidth, strip.Height);
                WarpPointer(x + coinWidth / 2 + view.Drag.OffsetX, y + strip.Height / 2 + view.Drag.OffsetY);
                mouse = new System.Numerics.Vector2(mouse.X - view.Drag.OffsetX, mouse.Y - view.Drag.OffsetY);
            }
            int? hovered = HoveredCoin(frameHeight, coinWidth, strip.Height);
            model.SetHover(hovered);
            onCoin = hovered is not null;
            if (PointerPressed(MouseButton.Left) || Raylib.IsKeyPressed(KeyboardKey.Enter)) model.Click();
        }
        if (!dragging) BeginWindowDrag(view.Drag, model.AcceptsInput, baseTexture.Width, frameHeight, onCoin);

        int updates = presentation.Style.PlayAnimations ? view.Clock.Advance(elapsed, presentation.Style) : 64;
        for (int i = 0; i < updates && !model.Closed; i++)
        {
            if (model.Update() && !view.Submitted && model.Call is int call)
            {
                view.Submitted = true;
                // Call 0 (left) is Heads.
                if (ResolvePresentedDecision(view.Id, call == 0 ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline))
                    ClearDuelSelection();
            }
        }
        if (model.Closed)
        {
            coinCallDialog = null;
            return;
        }

        using (new WindowSpace(view.Drag, draw: true))
            DrawCoinCallDialog(model, baseTexture, frameHeight, textWidth, strip, coinWidth);
    }

    static void DrawCoinCallDialog(NativeCoinCallDialog model, Texture2D baseTexture, int frameHeight, int textWidth,
        Texture2D strip, int coinWidth)
    {
        int centerY = NativeYesNoDialog.CenterY + NativeYesNoDialog.VerticalOffset(model.Counter, effectCosine);
        var bottomTexture = DialogTexture(dialogFrameEntries[1].Name);
        var rect = NativeYesNoDialog.BaseRect(centerY, frameHeight, baseTexture.Width, dialogFrameEntries[0].Value);
        Raylib.DrawTextureRec(baseTexture, new Rectangle(0, 0, rect.Width, Math.Min(rect.Height, baseTexture.Height)),
            new System.Numerics.Vector2(rect.X, rect.Y), Color.White);
        var (bx, by) = NativeYesNoDialog.BottomOrigin(centerY, frameHeight, baseTexture.Width, dialogFrameEntries[1].Value);
        Raylib.DrawTexture(bottomTexture, bx, by, Color.White);
        if (!model.Settled) return;

        var (tx, ty) = NativeYesNoDialog.TextOrigin(frameHeight, textWidth);
        DrawDialogText(CoinCallText, tx, ty, DialogTextWrapWidth(baseTexture.Width), model.RevealedUnits);
        for (int coin = 0; coin < 2; coin++)
        {
            var (x, y) = NativeCoinCallDialog.CoinOrigin(coin, frameHeight, coinWidth, strip.Height);
            byte alpha = model.Bright(coin) ? (byte)255 : (byte)NativeCoinCallDialog.DimIntensity;
            Raylib.DrawTextureRec(strip,
                new Rectangle(NativeCoinCallDialog.Frame(coin) * coinWidth, 0, coinWidth, strip.Height),
                new System.Numerics.Vector2(x, y), new Color((byte)255, (byte)255, (byte)255, alpha));
        }
    }

    /// <summary>00440D70: the coin whose opaque frame pixel is under the pointer.</summary>
    static int? HoveredCoin(int frameHeight, int coinWidth, int coinHeight)
    {
        var (stripWidth, opaque) = graphics.CornerKeyedMask(CoinStrip);
        for (int coin = 0; coin < 2; coin++)
        {
            var (x, y) = NativeCoinCallDialog.CoinOrigin(coin, frameHeight, coinWidth, coinHeight);
            int px = (int)MathF.Floor(mouse.X) - x, py = (int)MathF.Floor(mouse.Y) - y;
            if (px < 0 || py < 0 || px >= coinWidth || py >= coinHeight) continue;
            if (opaque[py * stripWidth + NativeCoinCallDialog.Frame(coin) * coinWidth + px]) return coin;
        }
        return null;
    }

    static void WarpPointer(int x, int y)
    {
        const int width = 800, height = 600;
        float scale = Math.Min(Raylib.GetScreenWidth() / (float)width, Raylib.GetScreenHeight() / (float)height);
        float ox = (Raylib.GetScreenWidth() - width * scale) / 2, oy = (Raylib.GetScreenHeight() - height * scale) / 2;
        Raylib.SetMousePosition((int)(ox + x * scale), (int)(oy + y * scale));
        mouse = new System.Numerics.Vector2(x, y);
    }
}
