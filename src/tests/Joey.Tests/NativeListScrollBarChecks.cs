using Joey.LookAndFeel;

/// <summary>V48: the native list scroll bar (0043BA30, 004867F0, 004869A0, 0043BDE0), static reading.</summary>
internal static class NativeListScrollBarChecks
{
    // grave_scroll1.txt from the local DAT (comments dropped).
    const string Grave = "grave_bar_jibu.bmp\t212617260\r\ngrave_box_jibu.bmp\t000000\r\nnull.bmp\t000000\r\n" +
        "null.bmp\t000000\r\ngra_yaji_ji_l.bmp\t001003\r\ngra_yaji_ji_r.bmp\t000003\r\nnull.bmp\t000000\r\nnull.bmp\t000000\r\n";

    public static void Run(Action<bool, string> check)
    {
        var bar = NativeListScrollBar.Parse(Grave, @"j\duel\list\");
        check(bar is { Thickness: 21, Button: 26, Box: 17, Bar: 260, Length: 312 }, "V48: scroll number = thickness/button/box/bar");
        check(bar.Sprites[4] is { OffsetX: 1, OffsetY: 3 } && NativeListScrollBar.IsBlank(bar.Sprites[2].Resource),
            "V48: sprite display offsets xxxyyy");
        check(NativeListScrollBar.Origin(bar, 525, 198, 153) == (369, 341), "V48: bar centred, centre Y = top + manifest");

        bar.SetRange(12);
        check(bar.Maximum == 7 && bar.BoxPosition() == 0, "V48: range 0..total-5");
        check(bar.Region(5, 10) == -1 && bar.Region(300, 10) == 1 && bar.Region(30, 10) == 3 &&
              bar.Region(100, 10) == 2 && bar.Region(5, 21) == 0, "V48: hit regions along the bar");

        bar.Update(300, 10, held: true, pressed: true);
        check(bar.Position == 1 && bar.Active == 1 && bar.ArrowSprite(1) == 7 && bar.ArrowSprite(-1) == 2,
            "V48: a press on the right button steps at once, pressed sprite");
        for (int i = 0; i < 15; i++) bar.Update(300, 10, true, false);
        check(bar.Position == 1, "V48: no repeat during the first 16 Updates");
        bar.Update(300, 10, true, false);
        bar.Update(300, 10, true, false);
        check(bar.Position == 3, "V48: then it repeats every Update");
        bar.Update(300, 10, false, false);
        check(bar.Pressed == 0 && bar.ArrowSprite(1) == 5, "V48: release; hover alone lights the arrow");

        bar.Update(250, 10, true, true);
        check(bar.Position == 7, "V48: the track after the box pages by 5, clamped");
        bar.Update(250, 10, false, false);
        bar.Update(26 + bar.BoxPosition() + 2, 10, true, true);
        bar.Update(26 + 2, 10, true, false);
        check(bar.Position == 0 && bar.BoxPosition() == 0, "V48: dragging the box to the start");
    }
}
