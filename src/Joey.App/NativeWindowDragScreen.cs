using System.Numerics;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    /// <summary>
    /// Window geometry is computed at the home centre (525, 300); a dragged window is drawn translated by
    /// its offset and hit-tested with the pointer moved back by the same offset.
    /// </summary>
    readonly struct WindowSpace : IDisposable
    {
        readonly Vector2 saved;
        readonly bool translated;

        public WindowSpace(NativeWindowDrag drag, bool draw)
        {
            saved = mouse;
            mouse = new Vector2(mouse.X - drag.OffsetX, mouse.Y - drag.OffsetY);
            translated = draw && (drag.OffsetX != 0 || drag.OffsetY != 0);
            if (translated)
            {
                Rlgl.PushMatrix();
                Rlgl.Translatef(drag.OffsetX, drag.OffsetY, 0);
            }
        }

        public void Dispose()
        {
            if (translated) Rlgl.PopMatrix();
            mouse = saved;
        }
    }

    /// <summary>The body rectangle 004881E0 tests, at the home centre (+2Ch width, +30h height).</summary>
    static Rectangle WindowBody(int width, int height) =>
        new(NativeWindowDrag.HomeX - width / 2, NativeWindowDrag.HomeY - height / 2, width, height);

    /// <summary>
    /// 0043E140 before the window's own input. Returns true while dragging: the window must skip its input.
    /// <paramref name="active"/> is the settled, unanswered state; otherwise a drag in progress ends.
    /// </summary>
    static bool ContinueWindowDrag(NativeWindowDrag drag, bool active, int width, int height)
    {
        if (!active || ConsoleCapturesInput)
        {
            drag.Release();
            return false;
        }
        return drag.Continue((int)MathF.Floor(mouse.X), (int)MathF.Floor(mouse.Y),
            Raylib.IsMouseButtonDown(MouseButton.Left), width, height);
    }

    /// <summary>
    /// 0043E140 after the window's own input: a fresh press on the body, away from the window's own
    /// controls (<paramref name="onControl"/>, in window space), starts the drag.
    /// </summary>
    static void BeginWindowDrag(NativeWindowDrag drag, bool active, int width, int height, bool onControl)
    {
        if (!active || drag.Dragging) return;
        bool onBody;
        using (new WindowSpace(drag, draw: false))
            onBody = Raylib.CheckCollisionPointRec(mouse, WindowBody(width, height));
        drag.TryBegin((int)MathF.Floor(mouse.X), (int)MathF.Floor(mouse.Y),
            PointerPressed(MouseButton.Left), onBody && !onControl);
    }
}
