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
        jankenPrimed = false;
        jankenClick = jankenUp = jankenDown = jankenLeft = jankenRight = jankenConfirm = false;
        if (openingJustEnded) RequestSceneTransition(NativeSceneWipe.StripType);
        openingJustEnded = false;
        screen = "janken";
    }

    static void ResetLiveJanken()
    {
        liveJanken = null;
        pendingJanken = false;
        jankenWipe = null;
        jankenCaptureDue = false;
        openingJustEnded = false;
        UnloadJankenExit();
        ResetSceneTransition();
    }

    // V51: the offline exit 00461080 (observed under Proton). The last janken frame goes to slot 1 and the scene
    // switches to the duel (scene 3, 0044C3E0); 0055D4F0(0x2A, 0x10, 0, 0x100) then blinds slot 1 into the duel
    // board, which does not update meanwhile (00411336). No darkening here: that is the duel's dim (NativeDuelDim).
    static NativeSceneWipe? jankenWipe;
    static bool openingJustEnded, jankenPrimed;
    static bool jankenCaptureDue;
    static double jankenWipeRemainder;
    static Texture2D? jankenExitFrame;
    static bool JankenWipeActive => jankenWipe is not null;

    static void UnloadJankenExit()
    {
        if (jankenExitFrame is { } frame) Raylib.UnloadTexture(frame);
        jankenExitFrame = null;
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
            var frame = Raylib.LoadTextureFromImage(image);
            Raylib.SetTextureFilter(frame, TextureFilter.Point);
            jankenExitFrame = frame;
        }
        finally { Raylib.UnloadImage(image); }
        liveJanken = null;
    }

    /// <summary>Called at the end of DrawDuel: the janken frame stays on the rows the blind has not reached.</summary>
    static void DrawJankenWipe()
    {
        if (jankenWipe is not { } wipe) return;
        if (jankenExitFrame is not { } frame)
        {
            if (!jankenCaptureDue) jankenWipe = null;
            return;
        }
        double rate = presentation.Style.PlayAnimations ? presentation.Style.UpdatesPerSecond : JankenFallbackUpdatesPerSecond;
        double units = jankenWipeRemainder + Raylib.GetFrameTime() * rate;
        int updates = (int)Math.Min(8, Math.Floor(units));
        jankenWipeRemainder = units - Math.Floor(units);
        for (int y = 0; y < 600; y++)
            if (!wipe.ShowsNew(y))
                Raylib.DrawTextureRec(frame, new Rectangle(0, y, 800, 1), new Vector2(0, y), Color.White);
        for (int update = 0; update < updates && !wipe.Finished; update++) wipe.Step();
        if (wipe.Finished)
        {
            jankenWipe = null;
            UnloadJankenExit();
        }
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
        if (SceneTransitionActive || !jankenPrimed) jankenClick = jankenUp = jankenDown = jankenLeft = jankenRight = jankenConfirm = false;
        double rate = presentation.Style.PlayAnimations ? presentation.Style.UpdatesPerSecond : JankenFallbackUpdatesPerSecond;
        double units = liveJankenRemainder + Raylib.GetFrameTime() * rate;
        // The scene's first Update/Draw gives the transition its new frame; then it waits for the fader.
        bool frozen = SceneTransitionActive && jankenPrimed;
        int updates = frozen ? 0 : jankenPrimed ? (int)Math.Min(8, Math.Floor(units)) : 1;
        liveJankenRemainder = frozen || !jankenPrimed ? 0 : units - Math.Floor(units);
        jankenPrimed = true;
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
        screen = "duel";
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
