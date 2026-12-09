namespace Joey.LookAndFeel;

/// <summary>
/// The window drag shared by every native dialog and list (0043E140, slot 5 of eleven window vtables;
/// the lists reach it through 0043AD50). Read from joey_pc.exe (db8fe7b7…, VA):
///
/// - A window is born centred at (525, 300) (+1Ch/+20h, 00487E98 and 0043A3D2), so every new window opens
///   in the middle again.
/// - Only a settled window that has not answered moves (+14h == 0, +19h == 0).
/// - Not dragging: the window's own input runs (+20h), then a fresh press on its body (004881E0, the rectangle
///   around the centre with +2Ch/+30h) sets +18h and keeps the grab = pointer − centre.
/// - Dragging: while the button stays down the centre is pointer − grab, X clamped to
///   [−width/4, 800 + width/4] and Y to [−height/4, 600 + height/4]; once it is up, +18h is cleared. The
///   window's own input does not run while dragging.
/// </summary>
public sealed class NativeWindowDrag
{
    public const int HomeX = 525, HomeY = 300;
    public const int ScreenWidth = 800, ScreenHeight = 600;

    public int CenterX { get; private set; } = HomeX;
    public int CenterY { get; private set; } = HomeY;
    public bool Dragging { get; private set; }
    int grabX, grabY;

    public int OffsetX => CenterX - HomeX;
    public int OffsetY => CenterY - HomeY;

    /// <summary>
    /// The dragging branch of 0043E140. Returns true when it took the input (the window's own input must not
    /// run this Update).
    /// </summary>
    public bool Continue(int pointerX, int pointerY, bool held, int width, int height)
    {
        if (!Dragging) return false;
        if (!held)
        {
            Dragging = false;
            return true;
        }
        int x = pointerX - grabX, y = pointerY - grabY;
        int marginX = width / 4, marginY = height / 4;
        CenterX = x > ScreenWidth + marginX ? ScreenWidth + marginX : x < -marginX ? -marginX : x;
        CenterY = y > ScreenHeight + marginY ? ScreenHeight + marginY : y < -marginY ? -marginY : y;
        return true;
    }

    /// <summary>After the window's own input: a press on the body starts the drag.</summary>
    public bool TryBegin(int pointerX, int pointerY, bool pressed, bool onBody)
    {
        if (Dragging || !pressed || !onBody) return false;
        Dragging = true;
        grabX = pointerX - CenterX;
        grabY = pointerY - CenterY;
        return true;
    }

    public void Release() => Dragging = false;
}
