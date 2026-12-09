using Joey.LookAndFeel;

/// <summary>V47: the shared window drag 0043E140 (static reading of joey_pc.exe db8fe7b7…).</summary>
internal static class NativeWindowDragChecks
{
    public static void Run(Action<bool, string> check)
    {
        var drag = new NativeWindowDrag();
        check(drag is { CenterX: 525, CenterY: 300, OffsetX: 0, OffsetY: 0 }, "V47: a window is born at (525, 300)");
        check(!drag.Continue(600, 300, held: true, 400, 100), "V47: no drag before a press on the body");
        check(!drag.TryBegin(500, 290, pressed: true, onBody: false), "V47: a press off the body does not drag");
        check(drag.TryBegin(500, 290, pressed: true, onBody: true) && drag.Dragging, "V47: a press on the body grabs");

        check(drag.Continue(560, 330, held: true, 400, 100) && drag.CenterX == 585 && drag.CenterY == 340,
            "V47: centre follows pointer minus grab");
        drag.Continue(2000, -500, held: true, 400, 100);
        check(drag.CenterX == 900 && drag.CenterY == -25, "V47: clamped to a quarter of the size past the screen");
        drag.Continue(-900, 2000, held: true, 400, 100);
        check(drag.CenterX == -100 && drag.CenterY == 625, "V47: clamped on the other edges");

        check(drag.Continue(0, 0, held: false, 400, 100) && !drag.Dragging && drag.CenterX == -100,
            "V47: release ends the drag and keeps the position");
        check(!drag.Continue(0, 0, held: true, 400, 100), "V47: holding after release does not move");
    }
}
