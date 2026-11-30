namespace Joey.LookAndFeel;

/// <summary>
/// The removed-from-play pile (region 0F), drawn by 0043D670 and updated by 0043D630.
/// Static evidence (joey_pc.exe SHA256 db8fe7b7…, VAs):
/// <list type="bullet">
/// <item>Nothing is drawn while the pile is empty ([obj+0xB8] == 0).</item>
/// <item>Centre: 0045C280 region 0F, table 005DB5F0: (762, 308) near, (292, 292) far.</item>
/// <item>Sprite: duel/card/deck.txt entries 3/4 (jyogai_ji1/2.yga) for the near side and 5/6
/// (jyogai_ai1/2.yga) for the far side, blitted at the centre minus the entry's parameter
/// x*1000+y (034013 near, 039013 far).</item>
/// <item>The second frame shows while the pile is hovered (005F2FDC/005F2FE0), or blinking:
/// a card arriving (0043D4B0) sets mode 1 with counter 0x100; each update lowers it by 8, and
/// below 0x80 the frame alternates every 16 units, until 0.</item>
/// <item>The count: 00480690 with number.txt font #0, centred on (x, y - 1).</item>
/// </list>
/// </summary>
public static class NativeBanishedPile
{
    public static string Sprite(bool nearSide, bool secondFrame) =>
        (nearSide ? @"j\duel\card\jyogai_ji" : @"j\duel\card\jyogai_ai") + (secondFrame ? "2.yga" : "1.yga");

    public static CardPoint Center(bool nearSide) => nearSide ? new(762, 308) : new(292, 292);

    public static CardPoint Hotspot(bool nearSide) => nearSide ? new(34, 13) : new(39, 13);

    public static CardPoint TopLeft(bool nearSide)
    {
        CardPoint center = Center(nearSide), hotspot = Hotspot(nearSide);
        return new(center.X - hotspot.X, center.Y - hotspot.Y);
    }

    public const int BlinkStart = 0x100;
    public const int BlinkStep = 8;

    /// <summary>The blink counter after a number of updates since a card arrived.</summary>
    public static int BlinkCounter(int updatesSinceArrival) =>
        Math.Max(0, BlinkStart - BlinkStep * Math.Max(0, updatesSinceArrival));

    public static bool SecondFrame(int blinkCounter, bool hovered) =>
        hovered || blinkCounter is > 0 and < 0x80 && (blinkCounter >> 4 & 1) != 0;

    /// <summary>Count digits centred on (x, y - 1), units first (00480690/004803C0).</summary>
    public static NativeCardStatusDigitPass[] CountPasses(bool nearSide, int count, int atlasWidth, int atlasHeight)
    {
        if (count <= 0) return [];
        var center = Center(nearSide);
        int length = count.ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
        int x = center.X + length * NativePileCount.Advance / 2;
        int top = center.Y - 1 - atlasHeight / 2;
        var passes = new List<NativeCardStatusDigitPass>();
        do
        {
            x -= NativePileCount.Advance;
            int digit = count % 10;
            passes.Add(new(digit, NativeCardStatusGeometry.SourceFrame(atlasWidth, atlasHeight, NativePileCount.Columns, digit),
                new CardPoint(x, top)));
            count /= 10;
        } while (count != 0);
        return [.. passes];
    }
}
