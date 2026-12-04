namespace Joey.Core;

public sealed partial class DemoDuel
{
    /// <summary>Shuffles like the original: one CRT rand() value (15 bits) seeds the MSVC generator, then the
    /// backward pass of <see cref="NativeRng.ShuffleHighMode"/>. The native records carry that seed (0x60 for a Deck,
    /// 0xC6 for a hand), which is how a replay reproduces the order. The rare rand()==32767 index is clamped.</summary>
    internal static void ShuffleLikeNative<T>(T[] items, int seed)
    {
        var rng = new NativeRng((uint)seed);
        for (int remaining = items.Length; remaining > 0; remaining--)
        {
            int index = Math.Min(rng.NextIndexHighMode(remaining), remaining - 1);
            (items[remaining - 1], items[index]) = (items[index], items[remaining - 1]);
        }
    }

    internal int NextShuffleSeed() => effectRandom.Next(0x8000);
}
