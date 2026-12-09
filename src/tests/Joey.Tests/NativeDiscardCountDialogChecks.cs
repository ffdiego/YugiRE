using Joey.LookAndFeel;

/// <summary>
/// V48: the native type-8 end-of-turn discard window, read from joey_pc.exe (db8fe7b7…, 00441210, Update
/// 004415E0, Draw 00441620). Static reading plus the maintainer's memory (a window counts the discards, the
/// cards are picked in the hand); no Proton capture yet.
/// </summary>
internal static class NativeDiscardCountDialogChecks
{
    public static void Run(Action<bool, string> check)
    {
        var model = new NativeDiscardCountDialog();
        for (int i = 0; i < 8; i++) model.Update(2);
        check(model.Settled, "V48 discard: settles after the shared 8 opening Updates");
        model.Update(1);
        check(model.Settled, "V48 discard: stays open while discards are owed");
        model.Update(0);
        check(model.Closing, "V48 discard: closes itself once none is owed (005A9060)");
        int updates = 0;
        while (!model.Closed && updates++ < 32) model.Update(0);
        check(model.Closed, "V48 discard: closing rise ends");

        check(NativeDiscardCountDialog.FrameHeight(33) == 74, "V48 discard: text block + 0x28, rounded up to even");
        var first = NativeDiscardCountDialog.CardCenter(0, 2, 400, 74, 50, 72);
        var second = NativeDiscardCountDialog.CardCenter(1, 2, 400, 74, 50, 72);
        check(first == (525 - 200 + 50, 300 + 37 - 0x19) && second.X - first.X == 36,
            "V48 discard: first back one mini width in, step H/2, 25 px above the bottom");
        var tight = NativeDiscardCountDialog.CardCenter(1, 10, 400, 74, 50, 72);
        check(tight.X - NativeDiscardCountDialog.CardCenter(0, 10, 400, 74, 50, 72).X == 30,
            "V48 discard: the step shrinks to (width − 2W) / n when the row does not fit");
    }
}
