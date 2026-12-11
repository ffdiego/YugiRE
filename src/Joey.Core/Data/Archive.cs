using System.Buffers.Binary;
using System.Text;
namespace Joey.Core;

// RE evidence: RE/docs/02-file-formats.md, KCEJYUGI index and 0x0054A000.
public sealed class Archive : IDisposable
{
    private const int ResourceByteLimit = 16 * 1024 * 1024;
    public record Entry(string Name, uint Offset, uint Size, uint Stored);
    private readonly FileStream stream;
    private readonly Dictionary<string, Entry> entries = new(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyCollection<Entry> Entries => entries.Values;
    public Archive(string path)
    {
        stream = File.OpenRead(path);
        try
        {
            using var reader = new BinaryReader(stream, Encoding.ASCII, true);
            if (Encoding.ASCII.GetString(reader.ReadBytes(8)) != "KCEJYUGI") throw new InvalidDataException("Invalid DAT signature");
            uint count = reader.ReadUInt32();
            long end = 12L + count * 268L;
            if (end > stream.Length) throw new InvalidDataException("Truncated DAT index");
            for (uint i = 0; i < count; i++)
            {
                byte[] name = reader.ReadBytes(256);
                for (int j = 0; j < name.Length; j++) name[j] = (byte)((name[j] >> 4) | (name[j] << 4));
                int terminator = Array.IndexOf(name, (byte)0);
                if (terminator < 0) throw new InvalidDataException("Unterminated DAT name");
                var entry = new Entry(Encoding.ASCII.GetString(name, 0, terminator), reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32());
                if (entry.Offset < end || (long)entry.Offset + entry.Stored > stream.Length) throw new InvalidDataException("DAT entry outside payload");
                if (!entries.TryAdd(entry.Name, entry)) throw new InvalidDataException("Duplicate DAT name");
            }
        }
        catch { stream.Dispose(); throw; }
    }
    public byte[] Read(string name) => Read(name, ResourceByteLimit);

    /// <summary>Optional loose files that replace entries of the same path (presentation profiles only).</summary>
    public ResourceOverlay? Overlay { get; set; }

    /// <summary>Allows an explicit size limit for entries stored without compression.
    /// Compressed input and decompression retain the archive's default upper bound.</summary>
    public byte[] Read(string name, int maxUncompressedBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxUncompressedBytes);
        var e = entries[name];
        if (Overlay?.PathFor(name) is string loose)
        {
            if (new FileInfo(loose).Length > Math.Min(maxUncompressedBytes, ResourceByteLimit))
                throw new InvalidDataException("Overlay resource exceeds application limit: " + loose);
            return File.ReadAllBytes(loose);
        }
        int limit = e.Size == e.Stored ? maxUncompressedBytes : Math.Min(maxUncompressedBytes, ResourceByteLimit);
        if (e.Size > limit || e.Stored > limit) throw new InvalidDataException("Resource exceeds application limit");
        stream.Position = e.Offset;
        byte[] data = new byte[(int)e.Stored]; stream.ReadExactly(data);
        return e.Size == e.Stored ? data : Decode(data, checked((int)e.Size));
    }
    public static byte[] Decode(ReadOnlySpan<byte> input, int size)
    {
        if (size < 0 || size > ResourceByteLimit) throw new InvalidDataException("Invalid output size");
        byte[] ring = new byte[4096], output = new byte[size];
        int source = 0, dest = 0, pos = 0xfee, flags = 0;
        while (dest < size)
        {
            flags >>= 1;
            if ((flags & 256) == 0) flags = Next(input, ref source) | 0xff00;
            if ((flags & 1) != 0)
            {
                byte b = Next(input, ref source); output[dest++] = b; ring[pos] = b; pos = (pos + 1) & 4095;
            }
            else
            {
                int a = Next(input, ref source), b = Next(input, ref source), start = a | ((b & 240) << 4);
                for (int j = 0; j < (b & 15) + 3 && dest < size; j++)
                {
                    byte v = ring[(start + j) & 4095]; output[dest++] = v; ring[pos] = v; pos = (pos + 1) & 4095;
                }
            }
        }
        if (source != input.Length) throw new InvalidDataException("Unexpected compressed trailing bytes");
        return output;
    }
    private static byte Next(ReadOnlySpan<byte> input, ref int source) => source < input.Length ? input[source++] : throw new InvalidDataException("Truncated LZSS");
    public void Dispose() => stream.Dispose();
}

public record Card(int Index, ushort Id, string Name, string Description, uint Properties)
{
    public int ClassCode => (int)((Properties >> 20) & 31);
    // Native 0x00402690 accepts classes 1 through 20, excluding the empty class 0.
    public bool IsMonster => ClassCode is >= 1 and <= 20;
    public int Attack => (int)((Properties >> 9) & 511) * 10;
    public int Defense => (int)(Properties & 511) * 10;
    public int Level => (int)((Properties >> 25) & 15);
    // 00402700: bits 17-19 of a Spell (22) or Trap (21); 1 Counter, 2 Field, 3 Equip,
    // 4 Continuous, 5 Quick-Play, 6 Ritual, 0 Normal.
    public int SpellSubtype => ClassCode is 21 or 22 ? (int)((Properties >> 17) & 7) : 0;
    public bool IsQuickPlay => ClassCode == 22 && SpellSubtype == 5;
    public bool IsContinuous => ClassCode is 21 or 22 && SpellSubtype == 4;

    /// <summary>
    /// Spell Speed (0057E0C0): Counter Traps 3, other Traps and Quick-Play Spells 2,
    /// other Spells 1. Monsters are 1 here; the native speed-2 monsters (0x39, 0x172-0x174,
    /// 0x5F5, 0x76D) have no card class yet.
    /// </summary>
    public int ChainSpeed => ClassCode == 21 ? SpellSubtype == 1 ? 3 : 2 : IsQuickPlay ? 2 : 1;
}

public static class Catalog
{
    private static readonly Dictionary<ushort, Card> loaded = [];

    /// <summary>A card of the last loaded catalogue, used to create tokens during a duel.</summary>
    public static Card? Find(ushort id)
    {
        lock (loaded) return loaded.GetValueOrDefault(id);
    }

    public static List<Card> Load(Archive archive)
    {
        var ids = archive.Read(@"bin#\card_id.bin");
        var names = archive.Read(@"bin#\card_nameeng.bin");
        var properties = archive.Read(@"bin#\card_prop.bin");
        var descriptions = archive.Read(@"bin#\card_desceng.bin");
        var offsets = archive.Read(@"bin#\card_indxeng.bin");
        int count = ids.Length / 2;
        if (ids.Length % 2 != 0 || names.Length != count * 64 || properties.Length != count * 4 || offsets.Length < count * 4) throw new InvalidDataException("Inconsistent card resource lengths");
        var cards = new List<Card>();
        for (int i = 0; i < count; i++)
        {
            ushort id = BinaryPrimitives.ReadUInt16LittleEndian(ids.AsSpan(i * 2));
            if (id == ushort.MaxValue) continue;
            uint offset = BinaryPrimitives.ReadUInt32LittleEndian(offsets.AsSpan(i * 4));
            if (offset >= descriptions.Length) throw new InvalidDataException("Invalid description offset");
            cards.Add(new(i, id, Text(names.AsSpan(i * 64, 64)), Text(descriptions.AsSpan((int)offset)), BinaryPrimitives.ReadUInt32LittleEndian(properties.AsSpan(i * 4))));
        }
        lock (loaded)
        {
            loaded.Clear();
            foreach (var card in cards) loaded.TryAdd(card.Id, card);
        }
        return cards;
    }
    private static string Text(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOf((byte)0);
        if (end < 0) throw new InvalidDataException("Unterminated card text");
        return Encoding.ASCII.GetString(bytes[..end]);
    }
}
