using Joey.LookAndFeel;
using Raylib_cs;
using System.Numerics;

static partial class Game
{
    // V52: the scene manager's transition (0055D4F0) for the other scene changes seen under Proton: menu → Joey's
    // opening, type 0x20 (0048AD46), and opening → rock-paper-scissors, type 0x4B (0041828B), both step 0x10 from 0
    // to 0x100. The last frame of the old scene (the canvas as it was left) is slot 1; the new scene draws its first
    // frame and does not update until the fader ends (00411336), and slot 1 stays on what the effect has not reached.
    static NativeSceneWipe? sceneWipe;
    static bool sceneCaptureDue;
    static double sceneWipeRemainder;
    static Texture2D? sceneSlot1;

    static bool SceneTransitionActive => sceneWipe is not null;

    static void RequestSceneTransition(int type)
    {
        if (!presentation.Style.PlayAnimations) return;
        sceneWipe = new NativeSceneWipe(type: type);
        sceneCaptureDue = true;
        sceneWipeRemainder = 0;
    }

    static void ResetSceneTransition()
    {
        sceneWipe = null;
        sceneCaptureDue = false;
        if (sceneSlot1 is { } slot) Raylib.UnloadTexture(slot);
        sceneSlot1 = null;
    }

    /// <summary>Runs before the canvas is drawn: keeps the last frame (no render target bound).</summary>
    static void CaptureSceneTransition(RenderTexture2D canvas)
    {
        if (!sceneCaptureDue) return;
        sceneCaptureDue = false;
        if (sceneSlot1 is { } old) Raylib.UnloadTexture(old);
        var image = Raylib.LoadImageFromTexture(canvas.Texture);
        try
        {
            Raylib.ImageFlipVertical(ref image);
            var slot = Raylib.LoadTextureFromImage(image);
            Raylib.SetTextureFilter(slot, TextureFilter.Point);
            sceneSlot1 = slot;
        }
        finally { Raylib.UnloadImage(image); }
    }

    /// <summary>Drawn last inside the canvas: slot 1 outside the effect's spans, then one fader step per update.</summary>
    static void DrawSceneTransition()
    {
        if (sceneWipe is not { } wipe || sceneSlot1 is not { } slot) return;
        float sx = slot.Width / (float)NativeSceneWipe.Width, sy = slot.Height / (float)NativeSceneWipe.Height;
        void Old(int x, int y, int width)
        {
            if (width <= 0) return;
            Raylib.DrawTexturePro(slot, new Rectangle(x * sx, y * sy, width * sx, sy),
                new Rectangle(x, y, width, 1), Vector2.Zero, 0, Color.White);
        }
        for (int y = 0; y < NativeSceneWipe.Height; y++)
        {
            var (x, width) = wipe.NewSpan(y);
            if (width <= 0) { Old(0, y, NativeSceneWipe.Width); continue; }
            Old(0, y, x);
            Old(x + width, y, NativeSceneWipe.Width - x - width);
        }
        double units = sceneWipeRemainder + Raylib.GetFrameTime() * presentation.Style.UpdatesPerSecond;
        int updates = (int)Math.Min(8, Math.Floor(units));
        sceneWipeRemainder = units - Math.Floor(units);
        for (int update = 0; update < updates && !wipe.Finished; update++) wipe.Step();
        if (wipe.Finished) ResetSceneTransition();
    }
}
