using System.Buffers.Binary;
using Joey.Core;

namespace Joey.Lab;

/// <summary>One 8-byte replay record: four little-endian uint16 (raw opcode word, three arguments).
/// Bit 15 of the raw word is the side (0 = first, 1 = second); bits 12-14 are unexplained flags.</summary>
public readonly record struct YdrRecord(int Index, ushort Raw, ushort A, ushort B, ushort C)
{
    public int Op => Raw & 0xFFF;
    public int Side => Raw >> 15;
    public int Flags => Raw & 0x7000;
    public override string ToString() => $"#{Index} {Raw:X4}({A},{B},{C})";
}

/// <summary>Main deck plus the two side groups serialized for one player. Group meaning is unconfirmed.</summary>
public sealed record YdrDeck(ushort[] Main, ushort[] Group1, ushort[] Group2);

/// <summary>Native <c>.ydr</c> replay (signature YGR\0). Layout checked against the structural notes in
/// docs/29-replay-ydr.md: header at 0x00, two decks of three groups from 0x1C, a uint32 record count, then
/// count x 8 bytes that must end exactly at the end of the file. Meaning of the records is NOT parsed here.</summary>
public sealed record YdrFile(string Sha256, uint Version, uint Association, uint FirstSide, uint Seed,
    IReadOnlyList<YdrDeck> Decks, IReadOnlyList<YdrRecord> Records)
{
    public const int HeaderBytes = 0x1C;

    public static YdrFile Read(string path) => Parse(File.ReadAllBytes(path));

    public static YdrFile Parse(byte[] data)
    {
        if (data.Length < HeaderBytes || !data.AsSpan(0, 4).SequenceEqual("YGR\0"u8))
            throw new InvalidDataException("Not a YGR replay (signature YGR\\0 expected).");
        uint U32(int at) => at + 4 <= data.Length ? BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(at))
            : throw new InvalidDataException($"Truncated replay at 0x{at:X}.");
        ushort U16(int at) => at + 2 <= data.Length ? BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(at))
            : throw new InvalidDataException($"Truncated replay at 0x{at:X}.");

        int cursor = HeaderBytes;
        var decks = new List<YdrDeck>();
        for (int side = 0; side < 2; side++)
        {
            var groups = new ushort[3][];
            for (int g = 0; g < 3; g++)
            {
                int count = U16(cursor); cursor += 2;
                if (count > 80) throw new InvalidDataException($"Implausible deck group size {count}.");
                groups[g] = new ushort[count];
                for (int i = 0; i < count; i++, cursor += 2) groups[g][i] = U16(cursor);
            }
            decks.Add(new(groups[0], groups[1], groups[2]));
        }
        long records = U32(cursor); cursor += 4;
        if (cursor + records * 8 != data.Length)
            throw new InvalidDataException($"Record count {records} does not close the file ({data.Length - cursor} bytes remain).");
        var list = new YdrRecord[records];
        for (int i = 0; i < records; i++, cursor += 8)
            list[i] = new(i, U16(cursor), U16(cursor + 2), U16(cursor + 4), U16(cursor + 6));
        return new(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)),
            U32(0x0C), U32(0x10), U32(0x14), U32(0x18), decks, list);
    }

    /// <summary>Shuffled main-deck order of both sides, top card first. Static reconstruction of the native
    /// shuffle (CRT rand, seed in the header, <see cref="YdrFile.FirstSide"/> shuffled first); the same rule as
    /// scripts/reconstruct_joey_replay_opening.py. Only the high-mode version 1300 layout is known.</summary>
    public ushort[][] ReconstructOpening()
    {
        if (Version != 1300 || Association > 1 || FirstSide > 1)
            throw new NotSupportedException($"Unsupported replay header (version {Version}, association {Association}, first {FirstSide}).");
        var order = new[] { Decks[0].Main.ToArray(), Decks[1].Main.ToArray() };
        if (order.Any(d => d.Length < 5)) throw new NotSupportedException("A main deck has fewer than five cards.");
        var rng = new NativeRng(Seed);
        foreach (int side in new[] { (int)FirstSide, 1 - (int)FirstSide })
        {
            var words = order[side].Select(id => (uint)id).ToArray();
            rng.ShuffleHighMode(words);
            order[side] = words.Select(w => (ushort)w).ToArray();
        }
        return order;
    }
}
