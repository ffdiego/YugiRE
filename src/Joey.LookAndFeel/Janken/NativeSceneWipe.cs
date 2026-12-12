namespace Joey.LookAndFeel;

/// <summary>
/// V51: the scene transition the main loop (00411336..004113D3) runs after 0055D4F0(type, step, start, end).
/// While it runs the new scene is not updated; each frame copies slot 1 (the old frame) to the screen, then
/// 0054DC50 draws slot 2 through the effect of the type, at the fader level (0055C370: level += step until end).
/// Type 0x2A (00553A40) is a blind: row y of slot 2 is drawn when (y &amp; 15) &lt;= level &gt;&gt; 4; level 0 draws
/// nothing and 0x100 the whole of it. The fader steps after the draw, and the transition ends once it reaches the end.
/// Type 0x20 (00555570) is an iris: d = (W + H) * level &gt;&gt; 8, rows H/2 - d/2 .. H/2 + d/2, each row 2 * sqrt(d*d/4 - i*i)
/// wide (truncated) and centred. Type 0x4B (00557DE0 → 00558880, band 0x10, from the top) splits the screen into
/// (H + 17) / 16 strips; with p = (strips + 16) * level &gt;&gt; 8, strip k shows its first min(16, p - k) rows.
/// </summary>
public sealed class NativeSceneWipe
{
    public const int BlindType = 0x2A;
    public const int IrisType = 0x20;
    public const int StripType = 0x4B;
    public const int Band = 16;
    public const int Width = 800, Height = 600;

    readonly int step, end;

    public NativeSceneWipe(int step = 0x10, int start = 0, int end = 0x100, int type = BlindType)
    {
        if (type is not (BlindType or IrisType or StripType)) throw new ArgumentOutOfRangeException(nameof(type));
        Type = type;
        if (step <= 0) throw new ArgumentOutOfRangeException(nameof(step));
        this.step = step;
        this.end = end;
        Level = start;
    }

    /// <summary>The fader level used by the next draw (0..0x100).</summary>
    public int Level { get; private set; }
    public bool Finished { get; private set; }

    public int Type { get; }

    /// <summary>True when row <paramref name="y"/> shows slot 2 (any part of it) at the current level.</summary>
    public bool ShowsNew(int y) => NewSpan(y).Width > 0;

    /// <summary>The columns of row <paramref name="y"/> that show slot 2 at the current level.</summary>
    public (int X, int Width) NewSpan(int y)
    {
        if (Level < 1) return (0, 0);
        if (Level > 0xFF) return (0, Width);
        switch (Type)
        {
            case BlindType:
                return (y & (Band - 1)) <= Level >> 4 ? (0, Width) : (0, 0);
            case StripType:
            {
                int strips = (Height + Band + 1) / Band;
                int progress = (strips + Band) * Level >> 8;
                int k = y / Band;
                if (k >= strips || k >= progress) return (0, 0);
                int rows = Math.Min(Band, progress - k);
                int bottom = k * Band + rows;
                if (bottom > Height) bottom = Height - 1;
                return y < bottom ? (0, Width) : (0, 0);
            }
            default:
            {
                int diameter = (Width + Height) * Level >> 8;
                int radius = diameter >> 1;
                int i = y - (Height >> 1);
                if (i < -radius || i >= radius) return (0, 0);
                int span = (int)(Math.Sqrt(diameter * diameter / 4 - i * i) * 2);
                int x = Math.Max(0, (Width >> 1) - (span >> 1));
                if (x + span > Width) span = Width - x;
                return (x, span);
            }
        }
    }

    /// <summary>0055C370 after the frame's draw.</summary>
    public void Step()
    {
        if (Finished) return;
        Level += step;
        if (Level >= end)
        {
            Level = end;
            Finished = true;
        }
    }
}
