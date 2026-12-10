using Joey.LookAndFeel;

/// <summary>
/// V48: the native type-9 Ritual window, read from joey_pc.exe (db8fe7b7…, 00441780, Update 00441AD0, Draw
/// 00441B10; picks paid by 005995E0). Static reading; no Proton capture yet.
/// </summary>
internal static class NativeRitualDialogChecks
{
    public static void Run(Action<bool, string> check)
    {
        var model = new NativeRitualDialog();
        for (int i = 0; i < 8; i++) model.Update(8);
        check(model.Settled, "V48 ritual window: settles after the shared 8 opening Updates");
        model.Update(3);
        check(model.Settled, "V48 ritual window: stays open while stars are owed");
        model.Update(0);
        check(model.Closing, "V48 ritual window: closes itself once nothing is owed (00441AD0)");

        check(NativeRitualDialog.StarSprite(4, 8, 3) == NativeRitualDialog.PaidStar &&
              NativeRitualDialog.StarSprite(5, 8, 3) == NativeRitualDialog.OwedStar,
            "V48 ritual window: the last `remaining` stars use the owed sprite (i ≥ required − remaining)");
        var first = NativeRitualDialog.StarOrigin(0, 8, 360, 80, 22, 22);
        var second = NativeRitualDialog.StarOrigin(1, 8, 360, 80, 22, 22);
        check(first == (525 - 180, 300 + 40 - 11 - 0x19) && second.X - first.X == 24,
            "V48 ritual window: row starts at the text's left edge, step W + 2, centre 0x19 above the bottom");
        var tight = NativeRitualDialog.StarOrigin(1, 12, 200, 80, 22, 22);
        check(tight.X - NativeRitualDialog.StarOrigin(0, 12, 200, 80, 22, 22).X == (200 - 22) / 12,
            "V48 ritual window: the step shrinks to (text width − W) / n when the row does not fit");
    }
}
