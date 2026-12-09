using Joey.LookAndFeel;

/// <summary>
/// V44: the native type-7 coin call window, read from joey_pc.exe (db8fe7b7…, 004409F0 and its Update/Draw).
/// Static reading only: no Proton capture of this window yet.
/// </summary>
internal static class NativeCoinCallDialogChecks
{
    public static void Run(Action<bool, string> check)
    {
        var model = new NativeCoinCallDialog();
        model.SetHover(0);
        check(model.Hovered is null && !model.Click(), "V44: no hover or call while the window drops in");
        for (int i = 0; i < 8; i++) model.Update();
        check(model.Settled && model.AcceptsInput, "V44: settles after the shared 8 opening Updates");

        model.SetHover(1);
        check(model.Bright(1) && !model.Bright(0), "V44: hovered coin full, the other at 0x80");
        check(model.Click() && model.Call == 1 && !model.AcceptsInput, "V44: click calls the hovered coin");
        model.SetHover(0);
        check(model.Hovered == 1, "V44: hover frozen after the call");

        List<bool> bright = [];
        int done = 0;
        for (int i = 0; i < NativeCoinCallDialog.DoneUpdates; i++)
        {
            if (model.Update()) done = i + 1;
            bright.Add(model.Bright(1));
        }
        check(done == NativeCoinCallDialog.DoneUpdates && model.Closing, "V44: done on the 16th Update after the call");
        check(bright.Take(6).SequenceEqual([true, false, false, true, true, false]), "V44: blink on bit 1 of +178h");

        int closing = 0;
        while (!model.Closed && closing < 20) { model.Update(); closing++; }
        check(model.Closed && closing == 8, "V44: shared closing rise");

        check(NativeCoinCallDialog.Frame(0) == 6 && NativeCoinCallDialog.Frame(1) == 13, "V44: coin frames (i ? 7 : 0) + 6");
        check(NativeCoinCallDialog.FrameHeight(0x1F) == 0x52, "V44: text block + 0x32, even, no button band");
        var left = NativeCoinCallDialog.CoinOrigin(0, 0x52, 40, 40);
        var right = NativeCoinCallDialog.CoinOrigin(1, 0x52, 40, 40);
        check(left == (455, 296) && right.X - left.X == 100 && right.Y == left.Y,
            "V44: coins centred at 525∓50, 25 above the frame bottom");
    }
}
