using Joey.LookAndFeel;

/// <summary>V50: the rock-paper-scissors model (0045E670 / 00460640) end to end, offline.</summary>
internal static class NativeJankenChecks
{
    internal static void Run(Action<bool, string> check)
    {
        bool sawTie = false, sawPlayerWin = false, sawCpuWin = false, allFinished = true, rulesHold = true;
        for (int seed = 0; seed < 64; seed++)
        {
            var source = new Random(seed);
            var values = new List<uint>();
            uint Next() { uint value = (uint)source.NextInt64(0, 1L << 32); values.Add(value); return value; }
            var scene = new NativeJankenScene(Next, sprite => sprite == NativeJankenScene.CrateEye ? (206, 200) : (200, 200), _ => 0);
            int picks = 0, decides = 0, rounds = 0, updates = 0, lastState = -1;
            while (!scene.Finished && updates++ < 5000)
            {
                bool click = scene.State is 1 or 6 && updates % 4 == 0;
                int mouseY = scene.State == 6 ? 150 : 450; // state 6: the top crate is the player's own seat (First)
                int before = values.Count;
                foreach (var cue in scene.Update(new JankenInput(400, mouseY, click)))
                {
                    if (cue == JankenCue.Pick) picks++;
                    else decides++;
                }
                if (values.Count > before) rounds++;
                if (lastState == 4 && scene.State == 3) sawTie = true;
                if (scene.State == 4 && scene.Counter == 8 && scene.Outcome != 0)
                {
                    int loser = scene.Outcome == 1 ? scene.CpuIndex : scene.PlayerIndex;
                    rulesHold &= scene.DarkenedSprite == NativeJankenScene.Symbol(loser) * 5 + 13;
                }
                lastState = scene.State;
            }
            allFinished &= scene.Finished;
            int outcome = scene.Outcome;
            rulesHold &= outcome == ((scene.CpuIndex - scene.PlayerIndex) % 3 + 3) % 3 && outcome != 0;
            rulesHold &= picks == rounds && decides == 1;
            if (outcome == 1) { sawPlayerWin = true; rulesHold &= scene.PlayerFirst == true; }
            if (outcome == 2)
            {
                sawCpuWin = true;
                // The CPU's first/second choice is the last pick's rand & 1 (005F328C), local seat 0.
                rulesHold &= scene.PlayerFirst == ((values[^1] & 1) == 0);
            }
        }
        check(allFinished, "V50 janken finishes for 64 seeds with a scripted player");
        check(rulesHold, "V50 janken outcome, loser darkening, pick/decide cues and first player follow the model");
        check(sawTie && sawPlayerWin && sawCpuWin, "V50 janken seeds cover a tie replay, a player win and a CPU win");

        // V51: 0055C370 / 00553A40 blind, 0x10 per update from 0 to 0x100.
        var wipe = new NativeSceneWipe();
        var levels = new List<int>();
        bool bands = true;
        while (!wipe.Finished)
        {
            levels.Add(wipe.Level);
            for (int y = 0; y < 32; y++) bands &= wipe.ShowsNew(y) == (wipe.Level > 0 && (y & 15) <= wipe.Level >> 4);
            wipe.Step();
        }
        check(levels.Count == 16 && levels[0] == 0 && levels[^1] == 0xF0 && bands && wipe.Level == 0x100,
            "V51 scene blind draws 16 frames, 16-row bands growing one row per 0x10");

        // V52: 0x20 iris (00555570) and 0x4B strips (00558880, band 0x10, from the top).
        var iris = new NativeSceneWipe(type: NativeSceneWipe.IrisType);
        iris.Step(); // level 0x10: d = 1400 * 16 >> 8 = 87, rows 257..342
        var irisCentre = iris.NewSpan(300);
        check(irisCentre == (400 - 43, 86) && iris.NewSpan(256).Width == 0 && iris.NewSpan(257).Width > 0 &&
              iris.NewSpan(343).Width == 0 && new NativeSceneWipe(type: NativeSceneWipe.IrisType).NewSpan(300).Width == 0,
            "V52 iris: centred circle of diameter (W + H) * level >> 8");
        var strips = new NativeSceneWipe(type: NativeSceneWipe.StripType);
        for (int i = 0; i < 4; i++) strips.Step(); // level 0x40: p = 54 * 64 >> 8 = 13
        check(strips.ShowsNew(0) && strips.ShowsNew(12) && !strips.ShowsNew(13) && strips.ShowsNew(12 * 16) && !strips.ShowsNew(12 * 16 + 1) &&
              !strips.ShowsNew(13 * 16) && strips.ShowsNew(11 * 16 + 1) && !strips.ShowsNew(11 * 16 + 2),
            "V52 strips: strip k shows min(16, p - k) rows from its top");

        // V51: duel dim (00486290 / 004246F0) around Duel Start, speed 0x20.
        var opening = NativeDuelDim.Opening(NativeDuelStartFrame.Updates);
        int firstLogo = opening.ToList().FindIndex(step => step.LogoUpdate == 0);
        var logos = opening.Where(step => step.LogoUpdate >= 0).Select(step => step.LogoUpdate).ToList();
        check(opening[0].Draw == DuelDimDraw.Capture && firstLogo == 9 &&
              logos.SequenceEqual(Enumerable.Range(0, NativeDuelStartFrame.Updates)) &&
              opening[firstLogo + logos.Count].Draw == DuelDimDraw.Dark && opening[^1].Draw == DuelDimDraw.Band &&
              opening.Count == firstLogo + logos.Count + 9,
            "V51 duel dim: capture, 8 band steps, Duel Start only while dark, then dark and 8 band steps out");
        check(NativeDuelDim.RowIntensity(300, 0x10) == 256 && NativeDuelDim.RowIntensity(0, 0x80) == 0 &&
              NativeDuelDim.Band(0x80) == (150, 450) && NativeDuelDim.RowIntensity(149, 0x80) == 248 &&
              NativeDuelDim.RowIntensity(118, 0x80) == 0 && NativeDuelDim.RowIntensity(450, 0x80) == 248 &&
              NativeDuelDim.RowIntensity(0, 0x100) == 256,
            "V51 duel dim band: middle rows dark, 32-row edge at i*8, full at 0x100");

        const string manifest = "// comment\nbg_l1.yga 0\nbg_top.bmp\nbg_r1.yga\nbg_l2.yga\nbg_bot.bmp\nbg_r2.yga\n" +
            "bg_mid_l.bmp\nbg_mid_m1.bmp\nbg_mid_m2_?.bmp\nbg_mid_r.bmp\n" +
            "gu1.bmp\ngu2.bmp\ngu3.bmp\ngu4.bmp\ngu5.bmp\ncyo1.bmp\ncyo2.bmp\ncyo3.bmp\ncyo4.bmp\ncyo5.bmp\n" +
            "pa1.bmp\npa2.bmp\npa3.bmp\npa4.bmp\npa5.bmp\njya_eye_1.bmp\njya_eye_2.bmp\njya_eye_3.bmp\njya_win_?.yga\n" +
            "start_first_?1.bmp\nstart_first_?2.bmp\nstart_second_?1.bmp\nstart_second_?2.bmp\n" +
            "belt1.bmp\nbelt2.bmp\nbelt3.bmp\nbelt4.bmp\nbelt5.bmp\nbelt6.bmp\nbg_kabe_l.bmp 001000\nbg_kabe_r.bmp 009000\nbg_plus1.bmp\nbg_plus2.bmp\n";
        var resources = NativeJankenResources.Parse(manifest);
        check(resources.Count == 43 && resources.Name(8) == @"j\janken\bg_mid_m2_e.bmp" && resources.Position(40) == 9000,
            "V50 janken.txt order, language letter and positions");
    }
}
