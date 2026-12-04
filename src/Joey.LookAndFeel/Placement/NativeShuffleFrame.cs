namespace Joey.LookAndFeel;

/// <summary>
/// Native shuffle 00453540 / 00453560: 41 Draw samples, five cyclic BMP
/// frames, and deck-to-center-to-deck travel to (DAT_005DB570 = 525, 0x12C = 300); the frame
/// deck_shuf_waku is drawn at Y 0x146 = 326 (00453560, 004536AF/004536C8).
/// </summary>
public readonly record struct NativeShuffleFrame(
    int Counter, int SpriteFrame, bool Moving, int DeckWeightFixed8)
{
    public const int UpdateIncrement = 8;
    public const int Updates = 41; // t=0,8,...320; next Update deactivates.

    /// <summary>00453560 (Draw) requests 0x1000000F (card_move.wav, entry 0x0F of the table before 005EFD88)
    /// while 0x40 <= t <= 0x100 and t % 0x40 == 0: t = 0x40, 0x80, 0xC0, 0x100, the samples of updates 8, 16, 24, 32.</summary>
    public static int SoundCount(int previousUpdates, int consumedUpdates)
    {
        int count = 0;
        for (int update = Math.Max(previousUpdates + 1, 0); update <= (long)previousUpdates + consumedUpdates && update < Updates; update++)
        {
            int counter = update * UpdateIncrement;
            if (counter is >= 0x40 and <= 0x100 && counter % 0x40 == 0) count++;
        }
        return count;
    }

    public static NativeShuffleFrame FromUpdate(int update)
    {
        if (update is < 0 or >= Updates)
            throw new ArgumentOutOfRangeException(nameof(update));
        int counter = update * UpdateIncrement;
        bool moving = counter < 0x40 || counter > 0x100;
        int nearEnd = Math.Min(counter, 0x140 - counter);
        int weight = moving ? 0x100 - 4 * nearEnd : 0;
        return new(counter, (counter / 8) % 5, moving, weight);
    }

    /// <summary>00453560 moving branch (0045377D): the frame (shuffle.txt key 0, deck_shuf_waku) is drawn at
    /// 0x80 + (0x100 - weight) / 2, from half size at the Deck to full size at the centre.</summary>
    public int FrameScaleFixed8 => Moving ? 0x80 + (0x100 - DeckWeightFixed8) / 2 : 0x100;

    /// <summary>Centre of the frame while it stands still (key 0 at Y 0x12C) and of the turning Deck sprite drawn
    /// in it (keys 1..5, deck_shuf1..5, at Y 0x146), both at X DAT_005DB570.</summary>
    public static readonly CardPoint FrameCenter = new(525, 0x12C);
    public static readonly CardPoint DeckSpriteCenter = new(525, 0x146);

    /// <summary>
    /// 00453560 lerps from the deck center to native shared center and
    /// returns on the last eight updates using the same 8.8 integer weight.
    /// </summary>
    public CardPoint Position(CardPoint deckCenter, CardPoint stageCenter)
    {
        int x = stageCenter.X + (int)((long)(deckCenter.X - stageCenter.X) * DeckWeightFixed8 >> 8);
        int y = stageCenter.Y + (int)((long)(deckCenter.Y - stageCenter.Y) * DeckWeightFixed8 >> 8);
        return new(x, y);
    }
}
