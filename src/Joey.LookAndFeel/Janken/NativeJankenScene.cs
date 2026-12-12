namespace Joey.LookAndFeel;

/// <summary>How a janken sprite reaches the screen (surface vtable 005DC6EC slots).</summary>
public enum JankenBlit
{
    /// <summary>+0C (0041AD20 → 004AD9C0): opaque copy, top-left at X/Y.</summary>
    Opaque,
    /// <summary>+08 / +4C (0041AD50 / 0041AB40 → 004B1760): copy that skips the source's corner key.</summary>
    Keyed,
    /// <summary>+18 (→ +7C): intensity blend, level <c>Alpha &gt;&gt; 4</c> of 15.</summary>
    Blend,
    /// <summary>004226C0 with 0x5A: opaque copy turned 90° clockwise, top-left of the turned image at X/Y.</summary>
    Turned90,
    /// <summary>00422A20 / 00422C00: keyed copy turned by <c>Angle</c> (512 = one turn) around the centre X/Y,
    /// clipped to <see cref="NativeJankenScene.Stage"/>.</summary>
    Rotated,
    /// <summary>+44 (004B1160): fill of <see cref="NativeJankenScene.Stage"/> with the surface's fill colour.</summary>
    ClearStage,
}

public readonly record struct JankenDraw(int Sprite, JankenBlit Blit, int X, int Y, int Alpha = 256, int Angle = 0);

/// <summary>Input groups read by the scene: 005664A0(1..4, 6) and the click virtual +2C of 005F33E0.
/// The physical keys behind the groups are configurable natively; the App's choice is not a native claim.</summary>
public readonly record struct JankenInput(int MouseX, int MouseY, bool Click, bool Up = false, bool Down = false,
    bool Left = false, bool Right = false, bool Confirm = false);

public enum JankenCue
{
    /// <summary>Sound table entry 0 (0x10000000, cursor.wav): the player's crate is picked.</summary>
    Pick,
    /// <summary>Sound table entry 1 (0x10000001, decide.wav): first or second is decided.</summary>
    Decide,
}

/// <summary>
/// V50: the rock-paper-scissors scene that decides who plays first (vtable 005DBB80: Init 0045E670, Update
/// 00460640). The Update both advances the state and draws; this model keeps the same counters (native
/// offsets in the comments) and records each Update's draw list. Draw routines: 0045E9F0 (belts, frame, banner),
/// 0045F0F0 (crates, walls, pillars), 0045FA60 (hands), 00460200 / 0045FFA0 (first / second crates).
/// Sprite indices are the line order of j\janken\janken.txt (<see cref="NativeJankenResources"/>).
/// Offline only: the link-mode messages of 00461210 / 00461370 resolve at once, as the native offline path does.
/// </summary>
public sealed class NativeJankenScene
{
    // Rectangle stored at Init (+EC..+100): the centre stage and the two crate rows.
    public const int StageLeft = 200, StageRight = 600, TopRow = 50, TopRowEnd = 250, BottomRow = 350, BottomRowEnd = 550;
    public static (int Left, int Top, int Right, int Bottom) Stage => (StageLeft, TopRow, StageRight, BottomRowEnd);

    public const int BeltFirst = 33, CrateEye = 25, WinBanner = 28, FirstCrate = 29, SecondCrate = 31;
    public const int Banner = 7, BannerText = 8, WallLeft = 39, WallRight = 40, FillLeft = 41, FillRight = 42;
    /// <summary>Intensity of the loser's hand after 004F64E0(0xA0) in state 4.</summary>
    public const int LoserIntensity = 0xA0;

    readonly Func<uint> random;
    readonly Func<int, (int Width, int Height)> size;
    readonly Func<int, int> position;
    readonly int[] cosine;
    readonly int localSeat;
    readonly List<JankenDraw> draws = [];

    int state;          // +A0
    int ready;          // +A4, offline acknowledgements of 00461210
    int counter;        // +A8
    int playerScroll;   // +AC, 8.8 pixels
    int playerTarget;   // +B0
    int cpuScroll;      // +B4
    int cpuTarget;      // +B8
    int speed;          // +BC
    int ease;           // +C0
    int playerIndex;    // +C4, absolute crate index under the cursor, then the pick
    int cpuIndex;       // +C8
    int cpuPick;        // +CC, symbol 0..2 chosen by 00461210(0xFC65)
    int outcome;        // +D0: 0 tie, 1 player wins, 2 CPU wins
    int rounds;         // +D4
    int choice;         // +D8, seat that plays first (XOR the local seat 005F3288 selects the crate)
    readonly int crateWidth, crateHeight; // +E0 / +E4: size of sprite 0x19

    /// <param name="random">NextUiDeckMtUInt32 (0055C140): the UI random stream, never the duel's.</param>
    /// <param name="size">Width and height of a sprite (surface virtual +38).</param>
    /// <param name="position">The manifest's position field of a sprite (X * 1000 + Y).</param>
    /// <param name="localSeat">005F3288; only the XOR with it matters, so the default is arbitrary.</param>
    public NativeJankenScene(Func<uint> random, Func<int, (int Width, int Height)> size, Func<int, int> position,
        int[]? cosine = null, int localSeat = 0)
    {
        this.random = random;
        this.size = size;
        this.position = position;
        this.cosine = cosine ?? NativeCosineCapture.GenerateTable();
        if (this.cosine.Length != NativeCosineCapture.SampleCount) throw new ArgumentException("Expected 512 samples.", nameof(cosine));
        this.localSeat = localSeat;
        (crateWidth, crateHeight) = size(CrateEye);
        // Init 0045E670 (the branch that plays the game; the rematch branch that skips it is not modeled).
        playerScroll = (int)(random() % 3 + 5) * crateWidth * 0x100;
        cpuScroll = crateWidth * 0x500;
        cpuIndex = playerIndex = cpuPick = choice = -1;
    }

    public int State => state;
    public int Counter => counter;
    public int Outcome => outcome;
    public int PlayerIndex => playerIndex;
    public int CpuIndex => cpuIndex;
    /// <summary>Symbol of a crate index: 0 rock (gu), 1 scissors (cyo), 2 paper (pa).</summary>
    public static int Symbol(int crate) => crate % 3;
    public bool Finished { get; private set; }
    /// <summary>The sprite darkened to <see cref="LoserIntensity"/> in place, if any.</summary>
    public int? DarkenedSprite { get; private set; }
    /// <summary>True when the player plays first (005F328C equals the local seat).</summary>
    public bool? PlayerFirst => choice < 0 ? null : (choice ^ localSeat) == 0;
    /// <summary>The draw list of the last Update, in order.</summary>
    public IReadOnlyList<JankenDraw> Draws => draws;
    /// <summary>A cursor warp asked by 0047FC80 during the last Update (logical pixels), if any.</summary>
    public (int X, int Y)? Warp { get; private set; }

    int Selected => choice < 0 ? -1 : choice ^ localSeat;
    int Loop => crateWidth * 0x300;

    /// <summary>One native Update. Returns the sound cues it requests.</summary>
    public IReadOnlyList<JankenCue> Update(JankenInput input)
    {
        if (Finished) return [];
        draws.Clear();
        Warp = null;
        var cues = new List<JankenCue>(1);
        bool hover = input.MouseX >= 0 && input.MouseX < 800 && input.MouseY >= BottomRow && input.MouseY < BottomRowEnd;
        bool accept = input.Click || input.Confirm;
        switch (state)
        {
            case 0:
                DrawBelts();
                DrawCrates();
                speed += speed < 0x200 ? 0x10 : 0;
                cpuScroll += speed;
                playerScroll += speed;
                if (counter++ == 0) ready = 1; // 00461210(0xFC64)
                if (counter >= 0x20 && ready >= 1)
                {
                    Warp = (400, crateHeight / 2 + BottomRow);
                    cpuIndex = -1;
                    Next();
                }
                break;
            case 1:
                if (counter == 0) playerTarget = 0;
                counter += counter < 8 ? 1 : 0;
                if (playerTarget == 0)
                    playerIndex = hover ? (Trunc256(playerScroll) + input.MouseX) / crateWidth : -1;
                DrawBelts();
                DrawCrates();
                if (playerTarget == 0)
                {
                    if (!hover) speed += speed < 0x200 ? 0x10 : 0;
                    else speed -= speed > 0 ? 0x10 : 0;
                    playerScroll = (speed + playerScroll) % Loop + Loop;
                    if (input.Right || input.Left)
                    {
                        if (playerIndex == -1) Warp = (400, crateHeight / 2 + BottomRow);
                        else
                        {
                            int x = crateWidth * ((input.Right ? 1 : 0) - (input.Left ? 1 : 0) + playerIndex)
                                - Trunc256(playerScroll) + crateWidth / 2;
                            if (x >= 0 && x < 800) Warp = (x, crateHeight / 2 + BottomRow);
                        }
                    }
                    if (hover && accept)
                    {
                        ease = 0;
                        playerTarget = (playerIndex * crateWidth - 400 + crateWidth / 2) * 0x100;
                        CpuPicks(); // 00461210(0xFC65)
                        cues.Add(JankenCue.Pick);
                    }
                }
                else
                {
                    ease += ease < 0x10 ? 1 : 0;
                    playerScroll = (playerScroll - playerTarget) * (0x10 - ease) / (0x11 - ease) + playerTarget;
                    if (cpuPick >= 0)
                    {
                        cpuIndex = Trunc256(cpuScroll) / crateWidth;
                        while (cpuIndex % 3 != cpuPick % 3) cpuIndex++;
                        cpuPick = -1;
                        counter = 0;
                        cpuTarget = (cpuIndex * crateWidth - 400 + crateWidth / 2) * 0x100;
                        state++;
                    }
                }
                cpuScroll = (cpuScroll + 0x200) % Loop + Loop;
                break;
            case 2:
                ease += ease < 0x10 ? 1 : 0;
                playerScroll = (playerScroll - playerTarget) * (0x10 - ease) / (0x11 - ease) + playerTarget;
                counter += counter < 0x10 ? 1 : 0;
                cpuScroll = (cpuScroll - cpuTarget) * (0x10 - counter) / (0x11 - counter) + cpuTarget;
                DrawBelts();
                DrawCrates();
                if (counter == 0x10)
                {
                    ready = 3;
                    Next();
                }
                break;
            case 3:
                counter += 0x10;
                DrawHands();
                DrawBelts();
                DrawCrates();
                if (counter == 0)
                {
                    // The tie path came back from -0x100: pick again.
                    cpuIndex = -1;
                    speed = 0;
                    state = 1;
                    counter = 0;
                }
                if (counter == 0x100)
                {
                    outcome = ((cpuIndex - playerIndex) % 3 + 3) % 3;
                    Next();
                }
                break;
            case 4:
                DrawHands();
                DrawBelts();
                DrawCrates();
                if (outcome == 0)
                {
                    if (++counter == 8)
                    {
                        counter = -0x100;
                        state--;
                    }
                }
                else
                {
                    if (++counter == 0x20) Next();
                    if (counter == 8)
                        DarkenedSprite = Symbol(outcome == 1 ? cpuIndex : playerIndex) * 5 + 13;
                }
                break;
            case 5:
                counter += 0x10;
                DrawHands();
                DrawChoiceCrates();
                DrawBelts();
                DrawCrates();
                if (counter >= 0x100)
                {
                    if (outcome != 2) Warp = (400, crateHeight / 2 + TopRow);
                    Next();
                }
                break;
            case 6:
                if (outcome != 2)
                {
                    choice = -1;
                    if (input.MouseX >= StageLeft && input.MouseX < StageRight)
                    {
                        if (input.MouseY >= TopRow && input.MouseY < TopRowEnd) choice = localSeat;
                        if (input.MouseY >= BottomRow && input.MouseY < BottomRowEnd) choice = localSeat == 0 ? 1 : 0;
                    }
                }
                DrawChoiceCrates();
                DrawBelts();
                DrawCrates();
                if (outcome == 2)
                {
                    if (choice < 0) break;
                }
                else
                {
                    if (input.Up) Warp = (400, crateHeight / 2 + TopRow);
                    else if (input.Down) Warp = (400, crateHeight / 2 + BottomRow);
                    if (choice < 0 || !accept) break;
                }
                state++;
                counter = 0;
                cues.Add(JankenCue.Decide);
                break;
            case 7:
                counter += 8;
                DrawChoiceCrates();
                DrawBelts();
                DrawCrates();
                if (counter == 0x180) ready = 7; // 00461210(0xFC67)
                else if (counter > 0x180 && ready > 6) Finished = true;
                break;
        }
        return cues;
    }

    void Next()
    {
        counter = 0;
        state++;
    }

    /// <summary>00461210(0xFC65), offline: the CPU's symbol, a reroll of a repeated tie, and its first/second choice.</summary>
    void CpuPicks()
    {
        cpuPick = (int)(random() % 3);
        int distance = playerIndex < cpuPick ? cpuPick - playerIndex : 3 - (playerIndex - cpuPick) % 3;
        if (rounds != 0 && distance % 3 == 0) cpuPick = (int)(random() % 3);
        rounds++;
        choice = (int)(random() & 1);
    }

    /// <summary>The x86 <c>(v + (v &gt;&gt; 31 &amp; 0xFF)) &gt;&gt; 8</c>: division by 256 toward zero.</summary>
    static int Trunc256(int value) => value / 0x100;

    void Add(int sprite, JankenBlit blit, int x, int y, int alpha = 256, int angle = 0) =>
        draws.Add(new(sprite, blit, x, y, alpha, angle));

    int Parting => state == 3 ? Math.Min(Math.Abs(counter), 0x80) : state > 3 ? 0x80 : 0;

    /// <summary>0045E9F0.</summary>
    void DrawBelts()
    {
        int shift = state == 3 ? (400 - crateWidth) / 2 * Parting * 2 : state > 3 ? (400 - crateWidth) / 2 << 8 : 0;
        for (int x = 0; x < 800; x += 200)
        {
            int frame = (cpuScroll + (x >= 400 ? -shift : shift)) / 0x300 % 6;
            Add(BeltFirst + frame, JankenBlit.Opaque, x, 0);
            if (x == 0 || x == 600) Add(BeltFirst + 5 - frame, JankenBlit.Opaque, x, TopRowEnd);
        }
        for (int x = 0; x < 800; x += 200)
        {
            int frame = ((x < 400 ? -shift : shift) + playerScroll) / 0x300 % 6;
            Add(BeltFirst + frame, JankenBlit.Opaque, x, BottomRowEnd);
            if (x == 0 || x == 600) Add(BeltFirst + 5 - frame, JankenBlit.Opaque, x, 300);
        }
        foreach (int sprite in (ReadOnlySpan<int>)[1, 6, 9, 4])
            Add(sprite, JankenBlit.Keyed, position(sprite) / 1000, position(sprite) % 1000);
        if (state > 3) return;
        int level = 0x100;
        if (state == 1) level = Math.Max(0x100, counter * 0x100 / 8 + 0x100);
        if (state == 2) level = Math.Max(0x100, 0x200 - counter * 0x100 / 8);
        if (state == 3) level = (0x80 - Parting) * 2;
        if (level == 0x200) Add(BannerText, JankenBlit.Opaque, StageLeft, TopRowEnd);
        else if (level > 0x100)
        {
            Add(Banner, JankenBlit.Opaque, StageLeft, TopRowEnd);
            Add(BannerText, JankenBlit.Blend, StageLeft, TopRowEnd, level - 0x100);
        }
        else if (level == 0x100) Add(Banner, JankenBlit.Opaque, StageLeft, TopRowEnd);
        else if (level != 0) Add(Banner, JankenBlit.Blend, StageLeft, TopRowEnd, level);
    }

    /// <summary>0045F0F0.</summary>
    void DrawCrates()
    {
        int spread = 0, alpha = 0x100;
        if (state == 3)
        {
            spread = Trunc256((400 - crateWidth) / 2 * Parting * 2);
            alpha = (0x80 - Parting) * 2;
        }
        if (state > 3)
        {
            alpha = 0;
            spread = (400 - crateWidth) / 2;
        }
        // The CPU's belt: face-down crates, mirrored so that it runs the other way.
        int index = Trunc256(cpuScroll) / crateWidth;
        for (int x = -Trunc256(cpuScroll) % crateWidth; x < 800; x += crateWidth, index++)
        {
            int dx = index < cpuIndex ? spread : index > cpuIndex ? -spread : 0;
            int sprite = CrateEye + (index == cpuIndex ? 1 : 0);
            int left = dx - crateWidth - x + 800;
            if (index == cpuIndex && alpha < 0x100)
            {
                if (alpha != 0) Add(sprite, JankenBlit.Blend, left, TopRow, alpha);
            }
            else Add(sprite, JankenBlit.Opaque, left, TopRow);
        }
        index = Trunc256(playerScroll) / crateWidth;
        for (int x = -Trunc256(playerScroll) % crateWidth; x < 800; x += crateWidth, index++)
        {
            int dx = index < playerIndex ? -spread : index > playerIndex ? spread : 0;
            int sprite = (Symbol(index) + 2) * 5;
            if (index == playerIndex)
            {
                sprite += 1 + (state == 2 || state == 1 && playerTarget != 0 ? 1 : 0);
                if (alpha < 0x100)
                {
                    if (alpha != 0) Add(sprite, JankenBlit.Blend, dx + x, BottomRow, alpha);
                    continue;
                }
            }
            Add(sprite, JankenBlit.Opaque, dx + x, BottomRow);
        }
        if (state > 4)
        {
            int slide = state == 5 ? Math.Max(0, (0x80 - counter) * 2) : 0;
            int wall = slide * 200 / 0x100;
            if (state == 5 && counter < 0x80)
            {
                Add(BeltFirst, JankenBlit.Turned90, StageLeft - wall, TopRow);
                Add(BeltFirst, JankenBlit.Turned90, StageLeft - wall, BottomRow);
                Add(BeltFirst, JankenBlit.Turned90, wall + 550, TopRow);
                Add(BeltFirst, JankenBlit.Turned90, wall + 550, BottomRow);
            }
            Add(WallLeft, JankenBlit.Keyed, -wall - position(WallLeft) / 1000, TopRow);
            Add(WallLeft, JankenBlit.Keyed, -wall - position(WallLeft) / 1000, BottomRow);
            Add(WallRight, JankenBlit.Keyed, wall - position(WallRight) / 1000 + StageRight, TopRow);
            Add(WallRight, JankenBlit.Keyed, wall - position(WallRight) / 1000 + StageRight, BottomRow);
        }
        foreach (int sprite in (ReadOnlySpan<int>)[0, 3, 2, 5])
            Add(sprite, JankenBlit.Keyed, position(sprite) / 1000, position(sprite) % 1000);
    }

    /// <summary>0045FA60: the two hands rise from the crates, then the winner glows.</summary>
    void DrawHands()
    {
        int reveal = state == 3 ? Math.Abs(counter) : 0x100;
        bool glow = state > 4 || state == 4 && counter > 8;
        Add(-1, JankenBlit.ClearStage, 0, 0);
        if (reveal == 0x100)
        {
            int player = Symbol(playerIndex) * 5 + 13 + (glow && outcome == 1 ? 1 : 0);
            var (w, h) = size(player);
            Add(player, JankenBlit.Keyed, 400 - w / 2, BottomRowEnd - h + 0x20);
            int winY = outcome == 1 ? BottomRowEnd - h / 2 + 0x20 : 0;
            int cpu = Symbol(cpuIndex) * 5 + 13 + (glow && outcome == 2 ? 1 : 0);
            (_, h) = size(cpu);
            Add(cpu, JankenBlit.Rotated, 400, h / 2 + TopRow - 0x20, angle: 0x100);
            if (outcome == 2) winY = h / 2 + TopRow - 0x20;
            if (glow && winY != 0)
            {
                var (bw, bh) = size(WinBanner);
                Add(WinBanner, JankenBlit.Keyed, 400 - bw / 2, winY - bh / 2);
            }
        }
        else if (reveal > 0x80)
        {
            int player = Symbol(playerIndex) * 5 + 13;
            var (_, h) = size(player);
            Add(player, JankenBlit.Rotated, 400, BottomRowEnd - (reveal - 0x80) * h / 0x80 + h / 2 + 0x20,
                angle: 0x80 - reveal / 2);
            int cpu = Symbol(cpuIndex) * 5 + 13;
            (_, h) = size(cpu);
            Add(cpu, JankenBlit.Rotated, 400, (reveal - 0x80) * h / 0x80 + TopRow + h / 2 - h - 0x20,
                angle: 0x180 - reveal / 2);
        }
    }

    /// <summary>00460200: the "first to go" / "second to go" crates.</summary>
    void DrawChoiceCrates()
    {
        int selected = Selected;
        if (state == 5)
        {
            int offset = counter < 0x80 ? 0 : cosine[(counter - 0x100) & 0x1FF] * crateHeight >> 16;
            ChoiceCrate(0, TopRow - crateHeight + offset, 0x100);
            Add(Banner, JankenBlit.Blend, StageLeft, TopRowEnd, Math.Min(counter, 0xFF));
            ChoiceCrate(1, BottomRowEnd - offset, 0x100);
        }
        else if (state == 6)
        {
            ChoiceCrate(0, TopRow, 0x100);
            Add(Banner, JankenBlit.Opaque, StageLeft, TopRowEnd);
            ChoiceCrate(1, BottomRow, 0x100);
        }
        else if (state == 7)
        {
            int travel = Math.Clamp(counter - 0x80, 0, 0x80);
            Add(-1, JankenBlit.ClearStage, 0, 0);
            Add(FillLeft, JankenBlit.Opaque, StageLeft, TopRowEnd);
            Add(FillRight, JankenBlit.Opaque, 550, TopRowEnd);
            if (counter < 0x80) Add(Banner, JankenBlit.Blend, StageLeft, TopRowEnd, (0x80 - counter) * 2);
            ChoiceCrate(selected == 0 ? 1 : 0, selected != 0 ? TopRow : BottomRow, (0x80 - counter) * 2);
            int row = selected == 0 ? TopRow : BottomRow;
            ChoiceCrate(selected, (300 - crateHeight / 2 - row) * travel / 0x80 + row, 0x100);
        }
    }

    /// <summary>0045FFA0: a crate between two upright belts that roll as it moves.</summary>
    void ChoiceCrate(int which, int y, int alpha)
    {
        int row = which == 0 ? TopRow : BottomRow;
        if (!(state == 5 && counter < 0x80))
        {
            int frame = (y + 600) / 2 % 6;
            Add(BeltFirst + frame, JankenBlit.Turned90, StageLeft, row);
            Add(BeltFirst + 5 - frame, JankenBlit.Turned90, StageLeft + 350, row);
        }
        int sprite = FirstCrate + (which != 0 ? 2 : 0) + (Selected == which ? 1 : 0);
        if (alpha >= 0x100) Add(sprite, JankenBlit.Opaque, StageLeft + 50, y);
        else if (alpha >= 0) Add(sprite, JankenBlit.Blend, StageLeft + 50, y, alpha);
    }
}
