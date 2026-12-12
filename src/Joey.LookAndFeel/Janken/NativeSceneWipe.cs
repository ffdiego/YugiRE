namespace Joey.LookAndFeel;

/// <summary>
/// V51: the scene transition the main loop (00411336..004113D3) runs after 0055D4F0(type, step, start, end).
/// While it runs the new scene is not updated; each frame copies slot 1 (the old frame) to the screen, then
/// 0054DC50 draws slot 2 through the effect of the type, at the fader level (0055C370: level += step until end).
/// Type 0x2A (00553A40) is a blind: row y of slot 2 is drawn when (y &amp; 15) &lt;= level &gt;&gt; 4; level 0 draws
/// nothing and 0x100 the whole of it. The fader steps after the draw, and the transition ends once it reaches the end.
/// </summary>
public sealed class NativeSceneWipe
{
    public const int BlindType = 0x2A;
    public const int Band = 16;

    readonly int step, end;

    public NativeSceneWipe(int step = 0x10, int start = 0, int end = 0x100)
    {
        if (step <= 0) throw new ArgumentOutOfRangeException(nameof(step));
        this.step = step;
        this.end = end;
        Level = start;
    }

    /// <summary>The fader level used by the next draw (0..0x100).</summary>
    public int Level { get; private set; }
    public bool Finished { get; private set; }

    /// <summary>True when row <paramref name="y"/> shows slot 2 at the current level.</summary>
    public bool ShowsNew(int y) => Level > 0 && (Level > 0xFF || (y & (Band - 1)) <= Level >> 4);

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
