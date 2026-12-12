using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;
using System.Numerics;
using System.Text;

/// <summary>
/// V50: the rock-paper-scissors scene between Joey's opening and the duel (vtable 005DBB80). The model
/// (<see cref="NativeJankenScene"/>) advances one native Update per tick and lists its draws; this screen ticks it,
/// maps the input groups, renders the list with the original DAT sprites and hands the result to
/// <see cref="Duel.ChooseFirstPlayer"/>. CPU duel only: headless, replay timing, console lab, online and hotseat
/// keep side 0 first.
/// </summary>
static partial class Game
{
    /// <summary>Rate used when the profile does not animate (Instant): the scene is a game and still has to run.</summary>
    const int JankenFallbackUpdatesPerSecond = 30;

    static NativeJankenResources? liveJankenResources;
    static NativeJankenScene? liveJanken;
    static bool pendingJanken;
    static double liveJankenRemainder;
    static bool jankenClick, jankenUp, jankenDown, jankenLeft, jankenRight, jankenConfirm;

    static void ConfigureLiveJanken(Archive archive)
    {
        try
        {
            liveJankenResources = NativeJankenResources.Parse(Encoding.Latin1.GetString(archive.Read(NativeJankenResources.Manifest)));
            var entries = archive.Entries.Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (liveJankenResources.Names.FirstOrDefault(name => !entries.Contains(name)) is { } missing)
                throw new InvalidDataException($"{NativeJankenResources.Manifest}: missing {missing}.");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
        {
            liveJankenResources = null;
            Console.Error.WriteLine("[janken] Skipping unsupported DAT bank: " + ex.Message);
        }
    }

    static void BeginLiveJanken()
    {
        pendingJanken = false;
        // CPU duel only: the console lab, online and hotseat keep side 0 first.
        if (liveJankenResources is not { } resources || duel is null || cpuOpponent is null || labSession is not null || online is not null)
            return;
        try
        {
            liveJanken = new NativeJankenScene(
                () => (uint)Random.Shared.NextInt64(0, 1L << 32),
                sprite => JankenTextureSize(resources, sprite),
                resources.Position);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
        {
            Console.Error.WriteLine("[janken] Skipping unsupported presentation: " + ex.Message);
            liveJanken = null;
            return;
        }
        liveJankenRemainder = 0;
        jankenClick = jankenUp = jankenDown = jankenLeft = jankenRight = jankenConfirm = false;
        screen = "janken";
    }

    static void ResetLiveJanken()
    {
        liveJanken = null;
        pendingJanken = false;
        jankenWipe = null;
        jankenCaptureDue = false;
        UnloadJankenExit();
    }

    // V51: the exit of 004610xx. The last frame goes to slot 1 and a copy darkened by 004F64E0(0x80) to slot 2
    // (the 004611A8 path; the same pattern as 00421CC3 and 0044DEDE); 0055D4F0(0x2A, 0x10, 0, 0x100) then blinds
    // slot 1 into slot 2, and the Duel Start Draw (00451980) paints slot 2 under its logo.
    const int JankenExitIntensity = 0x80;
    static NativeSceneWipe? jankenWipe;
    static bool jankenCaptureDue;
    static double jankenWipeRemainder;
    static Texture2D? jankenExitFrame, jankenExitDark;

    static void UnloadJankenExit()
    {
        if (jankenExitFrame is { } frame) Raylib.UnloadTexture(frame);
        if (jankenExitDark is { } dark) Raylib.UnloadTexture(dark);
        jankenExitFrame = jankenExitDark = null;
    }

    /// <summary>Runs between frames (no render target bound): redraws the janken's last draw list at 800x600.</summary>
    static void CaptureJankenExit()
    {
        if (!jankenCaptureDue) return;
        jankenCaptureDue = false;
        if (liveJanken is not { } scene || liveJankenResources is not { } resources) return;
        UnloadJankenExit();
        var target = Raylib.LoadRenderTexture(800, 600);
        float zoom = canvasZoom;
        canvasZoom = 1;
        try
        {
            Raylib.BeginTextureMode(target);
            Raylib.ClearBackground(Color.Black);
            DrawJankenList(scene, resources);
            Raylib.EndTextureMode();
        }
        finally { canvasZoom = zoom; }
        var image = Raylib.LoadImageFromTexture(target.Texture);
        Raylib.UnloadRenderTexture(target);
        try
        {
            Raylib.ImageFlipVertical(ref image);
            Raylib.ImageFormat(ref image, PixelFormat.UncompressedR8G8B8A8);
            var frame = Raylib.LoadTextureFromImage(image);
            DatGraphics.ScaleIntensity(image, JankenExitIntensity);
            var dark = Raylib.LoadTextureFromImage(image);
            Raylib.SetTextureFilter(frame, TextureFilter.Point);
            Raylib.SetTextureFilter(dark, TextureFilter.Point);
            jankenExitFrame = frame;
            jankenExitDark = dark;
        }
        finally { Raylib.UnloadImage(image); }
    }

    static void DrawJankenWipe()
    {
        if (jankenWipe is not { } wipe || jankenExitFrame is not { } frame || jankenExitDark is not { } dark)
        {
            jankenWipe = null;
            screen = "duel";
            return;
        }
        // The new scene does not update during the transition; one fader step per native update.
        double rate = presentation.Style.PlayAnimations ? presentation.Style.UpdatesPerSecond : JankenFallbackUpdatesPerSecond;
        double units = jankenWipeRemainder + Raylib.GetFrameTime() * rate;
        int updates = (int)Math.Min(8, Math.Floor(units));
        jankenWipeRemainder = units - Math.Floor(units);
        for (int update = 0; update < updates && !wipe.Finished; update++) wipe.Step();
        Raylib.DrawTexture(frame, 0, 0, Color.White);
        for (int y = 0; y < 600; y++)
            if (wipe.ShowsNew(y))
                Raylib.DrawTextureRec(dark, new Rectangle(0, y, 800, 1), new Vector2(0, y), Color.White);
        if (wipe.Finished)
        {
            jankenWipe = null;
            screen = "duel";
        }
    }

    /// <summary>00451980 paints slot 2 over the whole screen before the Duel Start logo.</summary>
    static void DrawDuelStartBackdrop()
    {
        if (jankenExitDark is { } dark) Raylib.DrawTexture(dark, 0, 0, Color.White);
    }

    static (int Width, int Height) JankenTextureSize(NativeJankenResources resources, int sprite)
    {
        var texture = graphics.Texture(resources.Name(sprite));
        return (texture.Width, texture.Height);
    }

    static void DrawLiveJanken()
    {
        if (liveJanken is not { } scene || liveJankenResources is not { } resources)
        {
            ResetLiveJanken();
            screen = "duel";
            return;
        }
        // Input groups 005664A0(1..4, 6) and the click are latched until an Update reads them: the scene ticks at
        // the native rate, slower than the host frame.
        jankenClick |= Raylib.IsMouseButtonPressed(MouseButton.Left);
        jankenUp |= Raylib.IsKeyPressed(KeyboardKey.Up);
        jankenDown |= Raylib.IsKeyPressed(KeyboardKey.Down);
        jankenLeft |= Raylib.IsKeyPressed(KeyboardKey.Left);
        jankenRight |= Raylib.IsKeyPressed(KeyboardKey.Right);
        jankenConfirm |= Raylib.IsKeyPressed(KeyboardKey.Enter) || Raylib.IsKeyPressed(KeyboardKey.KpEnter);
        double rate = presentation.Style.PlayAnimations ? presentation.Style.UpdatesPerSecond : JankenFallbackUpdatesPerSecond;
        double units = liveJankenRemainder + Raylib.GetFrameTime() * rate;
        int updates = (int)Math.Min(8, Math.Floor(units));
        liveJankenRemainder = units - Math.Floor(units);
        try
        {
            for (int update = 0; update < updates && !scene.Finished; update++)
            {
                var input = new JankenInput((int)mouse.X, (int)mouse.Y, jankenClick, jankenUp, jankenDown, jankenLeft, jankenRight, jankenConfirm);
                bool keyboard = jankenUp || jankenDown || jankenLeft || jankenRight;
                jankenClick = jankenUp = jankenDown = jankenLeft = jankenRight = jankenConfirm = false;
                foreach (var cue in scene.Update(input))
                    duelAudio?.Play(cue == JankenCue.Pick ? DuelSoundCue.Cursor : DuelSoundCue.Decide);
                // 0047FC80 has a gate that is not recovered; the warp follows keyboard navigation only.
                if (keyboard && scene.Warp is { } warp) WarpLogicalMouse(warp.X, warp.Y);
            }
            DrawJankenList(scene, resources);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
        {
            Console.Error.WriteLine("[janken] Skipping unsupported presentation: " + ex.Message);
            ResetLiveJanken();
            screen = "duel";
            return;
        }
        if (scene.Finished) FinishLiveJanken(scene);
    }

    static void FinishLiveJanken(NativeJankenScene scene)
    {
        bool playerFirst = scene.PlayerFirst ?? true;
        try { duel.ChooseFirstPlayer(playerFirst ? 0 : 1); }
        catch (InvalidOperationException ex)
        {
            // Something already acted (e.g. a replay driver): the duel keeps side 0 first.
            Console.Error.WriteLine("[janken] " + ex.Message);
            playerFirst = duel.ActivePlayer == 0;
        }
        message = playerFirst ? "Your turn." : "Opponent's turn.";
        pendingJanken = false;
        jankenCaptureDue = true;
        jankenWipe = new NativeSceneWipe();
        jankenWipeRemainder = 0;
        screen = "janken-wipe";
    }

    static void WarpLogicalMouse(int x, int y)
    {
        float scale = Math.Min(Raylib.GetScreenWidth() / 800f, Raylib.GetScreenHeight() / 600f);
        Vector2 origin = new((Raylib.GetScreenWidth() - 800 * scale) / 2, (Raylib.GetScreenHeight() - 600 * scale) / 2);
        Raylib.SetMousePosition((int)(origin.X + x * scale), (int)(origin.Y + y * scale));
        mouse = new(x, y);
    }

    static void DrawJankenList(NativeJankenScene scene, NativeJankenResources resources)
    {
        // Each native Update covers the whole 800x600 surface, so starting from black is equivalent.
        Raylib.DrawRectangle(0, 0, 800, 600, Color.Black);
        var (left, top, right, bottom) = NativeJankenScene.Stage;
        foreach (var draw in scene.Draws)
        {
            if (draw.Blit == JankenBlit.ClearStage)
            {
                // +44 fills with the surface's fill colour; black is inferred.
                Raylib.DrawRectangle(left, top, right - left, bottom - top, Color.Black);
                continue;
            }
            string name = resources.Name(draw.Sprite);
            bool bitmap = name.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase);
            switch (draw.Blit)
            {
                case JankenBlit.Opaque:
                    Raylib.DrawTexture(graphics.Texture(name), draw.X, draw.Y, Color.White);
                    break;
                case JankenBlit.Keyed:
                    Raylib.DrawTexture(JankenKeyed(scene, draw.Sprite, name, bitmap), draw.X, draw.Y, Color.White);
                    break;
                case JankenBlit.Blend:
                {
                    int level = Math.Clamp(draw.Alpha, 0, 255) >> 4;
                    Raylib.DrawTexture(graphics.Texture(name), draw.X, draw.Y, new Color(255, 255, 255, level * 17));
                    break;
                }
                case JankenBlit.Turned90:
                {
                    var texture = graphics.Texture(name);
                    Raylib.DrawTexturePro(texture, new Rectangle(0, 0, texture.Width, texture.Height),
                        new Rectangle(draw.X + texture.Height, draw.Y, texture.Width, texture.Height), Vector2.Zero, 90, Color.White);
                    break;
                }
                case JankenBlit.Rotated:
                {
                    var texture = JankenKeyed(scene, draw.Sprite, name, bitmap);
                    BeginLogicalScissor(left, top, right - left, bottom - top);
                    Raylib.DrawTexturePro(texture, new Rectangle(0, 0, texture.Width, texture.Height),
                        new Rectangle(draw.X, draw.Y, texture.Width, texture.Height),
                        new Vector2((texture.Width - 1) / 2, (texture.Height - 1) / 2), draw.Angle * 360f / 512f, Color.White);
                    Raylib.EndScissorMode();
                    break;
                }
            }
        }
    }

    static Texture2D JankenKeyed(NativeJankenScene scene, int sprite, string name, bool bitmap) =>
        !bitmap ? graphics.Texture(name)
        : scene.DarkenedSprite == sprite ? graphics.DimmedCornerKeyedBitmapTexture(name, NativeJankenScene.LoserIntensity)
        : graphics.CornerKeyedBitmapTexture(name);
}
