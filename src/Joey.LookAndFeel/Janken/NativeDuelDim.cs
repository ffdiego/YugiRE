namespace Joey.LookAndFeel;

/// <summary>What one Update of <see cref="NativeDuelDim"/> puts on the screen.</summary>
public enum DuelDimDraw
{
    /// <summary>Nothing: the scene's own frame stays.</summary>
    None,
    /// <summary>Slot 1 and slot 2 take the screen; slot 2 is darkened by 004F64E0(0x80). The screen stays.</summary>
    Capture,
    /// <summary>004246F0 at <see cref="NativeDuelDim.Level"/>: slot 2 in a band around the middle row.</summary>
    Band,
    /// <summary>Slot 2 (the dark copy) over the whole screen.</summary>
    Dark,
}

/// <summary>
/// V51: the duel scene's dim object (scene + 0x10, global 005F3400, Update 00486290 called from 0044DD98), in mode 0.
/// The Duel Start object turns it on when built (00451738: target 1, mode 0, speed 0x20) and off from its Draw at
/// counter 0x140 (00451980). While it is on or its level is not 0, the duel scene does not update; fully dark
/// (on, level 0x100) only effect layer 2, where Duel Start lives, updates and draws (0044DD67).
/// </summary>
public sealed class NativeDuelDim
{
    public const int DarkIntensity = 0x80;
    public const int Height = 600;
    public const int EdgeRows = 0x20;

    public NativeDuelDim(int speed = 0x20) => Speed = speed;

    public int Speed { get; }
    /// <summary>+5: the state asked for.</summary>
    public bool Target { get; set; }
    /// <summary>+4: the state the last Update ran with.</summary>
    public bool On { get; private set; }
    /// <summary>+C: 0..0x100.</summary>
    public int Level { get; private set; }
    /// <summary>The duel scene runs normally only when the dim is off and clear.</summary>
    public bool Idle => !On && Level == 0;
    /// <summary>Fully dark: only effect layer 2 runs.</summary>
    public bool Dark => On && Level == 0x100;

    /// <summary>One 00486290. Returns the draw; for <see cref="DuelDimDraw.Band"/> the level is <see cref="DrawLevel"/>.</summary>
    public DuelDimDraw Update()
    {
        On = Target;
        if (!On && Level == 0x100)
        {
            Level -= Speed / 2;
            return DuelDimDraw.Dark;
        }
        if (On && Level == 0)
        {
            Level += Speed / 2;
            return DuelDimDraw.Capture;
        }
        if ((On ? 0x100 : 0) == Level) return DuelDimDraw.None;
        DrawLevel = Level;
        Level += On ? Speed : -Speed;
        if (Level >= 0x100) Level = 0x100;
        else if (Level < 1) Level = 0;
        return DuelDimDraw.Band;
    }

    public int DrawLevel { get; private set; }

    /// <summary>004246F0 rows of slot 2 at <paramref name="level"/>: [Top, Bottom) opaque, then the 32 soft rows on each
    /// side, row <c>top - 32 + i</c> and <c>bottom + 32 - i</c> blended at intensity <c>i * 8</c>.</summary>
    public static (int Top, int Bottom) Band(int level)
    {
        int half = Height / 2;
        int offset = half * level >> 8;
        return (half - offset, half + offset);
    }

    /// <summary>Intensity (0..255) of slot 2 on row <paramref name="y"/> at <paramref name="level"/>.</summary>
    public static int RowIntensity(int y, int level)
    {
        if (level >= 0x100) return 256;
        var (top, bottom) = Band(level);
        if (y >= top && y < bottom) return 256;
        int i = y - (top - EdgeRows);
        if (i is >= 0 and < EdgeRows) return i * 8;
        // Lower edge taken as the mirror of the upper one (the row order of 004246F0 is not fully verified).
        i = bottom + EdgeRows - 1 - y;
        if (i is >= 0 and < EdgeRows) return i * 8;
        return 0;
    }

    /// <summary>
    /// The whole opening as native updates: the dim comes in (Duel Start built, target 1), Duel Start updates only
    /// while fully dark (counter += 8, logo sample <c>LogoUpdate</c>), its Draw at counter 0x140 clears the target,
    /// and the dim goes out until the scene is idle again.
    /// </summary>
    public static IReadOnlyList<DuelStartStep> Opening(int logoUpdates, int speed = 0x20)
    {
        var dim = new NativeDuelDim(speed) { Target = true };
        var steps = new List<DuelStartStep>();
        int logo = 0;
        for (int guard = 0; guard < 4096; guard++)
        {
            var draw = dim.Update();
            if (draw == DuelDimDraw.None && dim.Dark)
            {
                steps.Add(new(DuelDimDraw.Dark, 0x100, logo++));
                if (logo == logoUpdates) dim.Target = false;
                continue;
            }
            steps.Add(new(draw, draw == DuelDimDraw.Band ? dim.DrawLevel : draw == DuelDimDraw.Dark ? 0x100 : 0, -1));
            if (!dim.Target && dim.Idle) return steps;
        }
        throw new InvalidOperationException("The dim did not settle.");
    }
}

/// <summary>One native update of the opening: what the dim draws and, while dark, the Duel Start sample (or -1).</summary>
public readonly record struct DuelStartStep(DuelDimDraw Draw, int Level, int LogoUpdate);
