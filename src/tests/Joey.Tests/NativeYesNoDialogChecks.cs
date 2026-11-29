using Joey.LookAndFeel;

/// <summary>
/// V33: the native yes/no window against capture 81 (Proton, joey_pc.exe
/// db8fe7b7…, dlg 0x10D text, click on "no"). Numbers below are the
/// probe's per-Draw records and the 800x600 frames, not client choices.
/// </summary>
internal static class NativeYesNoDialogChecks
{
    public static void Run(Action<bool, string> check)
    {
        int[] cosine = NativeCosineCapture.GenerateTable();

        // Draw-by-Draw sequence observed in the original: Update precedes Draw.
        var model = new NativeYesNoDialog();
        List<int> counters = [];
        for (int i = 0; i < 8; i++)
        {
            model.Update();
            counters.Add(model.Counter);
        }
        check(counters.SequenceEqual([224, 192, 160, 128, 96, 64, 32, 0]),
            "V33: opening Draws observed as 224..32 then settled");

        check(new[] { 192, 160, 96, 64, 32, -1 }
                .Select(c => 227 + NativeYesNoDialog.VerticalOffset(c, cosine))
                .SequenceEqual([-73, 77, 204, 195, 204, 226]),
            "V33: base top per counter matches the captured frames");
        check(NativeYesNoDialog.VerticalOffset(224, cosine) == -450 &&
              NativeYesNoDialog.VerticalOffset(-225, cosine) < -480,
            "V33: first opening and last closing Draws stay off the dialog area");

        // H = one 22-px line + 0x0C + 0x28 = 74 (+30h in the probe).
        int height = NativeYesNoDialog.FrameHeight(22 + NativeDialogText.BlockPadding);
        check(height == 74, "V33: frame height for one line equals the captured 74");
        check(NativeYesNoDialog.BaseRect(300, height, 412, 16036) == new NativeDialogRect(319, 227, 412, 110),
            "V33: dial_base drawn at (319,227) cropped to H+36");
        check(NativeYesNoDialog.BottomOrigin(300, height, 412, 22) == (319, 315),
            "V33: dial_bott drawn at bottom - 22");
        check(NativeYesNoDialog.ButtonCenter(height, -64, -19) == (461, 318) &&
              NativeYesNoDialog.ButtonCenter(height, 64, -22) == (589, 315),
            "V33: button centres equal the captured (lx+ox, ly+oy)");

        // Click on "no": eight press Draws (256..32), then closing at -1.
        model.SetHover(NativeYesNoButton.No);
        model.PointerDown();
        model.PointerUp();
        List<int> circles = [];
        int pressDraws = 0;
        while (model.Counter == 0)
        {
            if (model.Update()) break;
            if (model.CircleFrame(NativeYesNoButton.No) is int frame) circles.Add(frame);
            if (model.PressRemaining > 0) pressDraws++;
            model.AfterButtonsDrawn();
        }
        check(pressDraws == 8 && circles.SequenceEqual([0, 1, 2, 3, 3, 3, 3, 3]),
            "V33: press animation lasts 8 Draws with y_n_cir1..4");
        check(model.Counter == -1 && model.Answer == false,
            "V33: answer 0 written when closing starts at -1");
        int closingDraws = 1;
        while (true)
        {
            model.Update();
            if (model.Closed) break;
            closingDraws++;
        }
        check(closingDraws == 8, "V33: closing Draws -1..-225, deactivated at -257");

        var cancel = new NativeYesNoDialog();
        for (int i = 0; i < 8; i++) cancel.Update();
        check(cancel.Cancel() && cancel.Counter == -1 && cancel.Answer == false &&
              cancel.CircleFrame(NativeYesNoButton.No) is null,
            "V33: cancel closes immediately with answer 0 and no button animation");

        var runs = NativeDialogText.Runs("Do you wish to @3activate@0 a @2Trap@0 card?");
        check(runs.Select(r => (r.Text, r.Color)).SequenceEqual(
                [("Do you wish to ", 0), ("activate", 3), (" a ", 0), ("Trap", 2), (" card?", 0)]),
            "V33: @n colour switches split into runs");
    }
}
