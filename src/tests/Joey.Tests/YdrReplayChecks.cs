using System.Buffers.Binary;
using Joey.Core;
using Joey.Lab;

/// <summary>Infrastructure checks for the .ydr reader and the lockstep runner. The replay is synthetic (built here);
/// it proves the plumbing, not rule parity with the original.</summary>
internal static class YdrReplayChecks
{
    private static byte[] Build(ushort[] main0, ushort[] main1, params (ushort Raw, ushort A, ushort B, ushort C)[] records)
    {
        var bytes = new List<byte>();
        void U16(int v) { var b = new byte[2]; BinaryPrimitives.WriteUInt16LittleEndian(b, (ushort)v); bytes.AddRange(b); }
        void U32(uint v) { var b = new byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, v); bytes.AddRange(b); }
        bytes.AddRange("YGR\0"u8.ToArray());
        U32(0); U32(0); // 8-byte identifier at 0x04
        U32(1300); U32(1); U32(0); U32(12345); // 0x0C version, 0x10 association, 0x14 first side, 0x18 seed
        foreach (var deck in new[] { main0, main1 })
        {
            U16(deck.Length); foreach (var id in deck) U16(id);
            U16(0); U16(0);
        }
        U32((uint)records.Length);
        foreach (var r in records) { U16(r.Raw); U16(r.A); U16(r.B); U16(r.C); }
        return bytes.ToArray();
    }

    public static void Run(Action<bool, string> check)
    {
        var card = DuelConsoleRunner.FixtureCard(); // resource 24
        ushort[] deck = Enumerable.Repeat((ushort)24, 40).ToArray();
        var opening = new (ushort, ushort, ushort, ushort)[]
        { (0x14,0,0,0), (0x10,0,0,0), (0x61,0,5,0), (0x8061,0,5,0) };
        (ushort, ushort, ushort, ushort)[] Replay(ushort placed) => [.. opening,
            (0x01,0,0,0), (0x50,0,0,0), (0x61,1,1,0), (0x51,0,0,0), (0x52,0,0,0),
            (0xCE,placed,0,1), (0x55,0,0,0), (0x02,0,0,0), (0x03,0,0,0)];

        var file = YdrFile.Parse(Build(deck, deck, Replay(24)));
        check(file.Version == 1300 && file.FirstSide == 0 && file.Seed == 12345 && file.Records.Count == 13 &&
              file.Records[9] is { Op: 0xCE, A: 24, C: 1 } && file.Decks[1].Main.Length == 40, "YDR reader parses header, decks and records");
        check(Throws(() => YdrFile.Parse(Build(deck, deck, Replay(24))[..^1])), "YDR reader rejects a size that does not close");
        check(Throws(() => YdrFile.Parse([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28])), "YDR reader rejects a wrong signature");

        var order = file.ReconstructOpening();
        check(order.Length == 2 && order.All(o => o.Length == 40), "YDR opening keeps both main decks complete");
        var mixed = Enumerable.Range(1, 40).Select(i => (ushort)i).ToArray();
        var shuffled = YdrFile.Parse(Build(mixed, mixed, Replay(24))).ReconstructOpening();
        check(shuffled[0].OrderBy(x => x).SequenceEqual(mixed) && !shuffled[0].SequenceEqual(mixed) && !shuffled[0].SequenceEqual(shuffled[1]),
            "YDR opening shuffles each side as a permutation, side 1 after side 0 on the same RNG stream");

        var (keyedOrder, keys) = YdrFile.Parse(Build(mixed, mixed, Replay(24))).ReconstructOpeningWithKeys();
        check(keyedOrder[0].SequenceEqual(shuffled[0]) && keyedOrder[1].SequenceEqual(shuffled[1]) &&
              Enumerable.Range(0, 2).All(side => Enumerable.Range(0, 40).All(i =>
                  (keys[side][i] & 1) == side && mixed[(keys[side][i] >> 1) - 1] == keyedOrder[side][i])),
            "YDR opening keys identify each shuffled card by its serialized position and side");
        var hands = DemoDuel.FromOrderedDecks(mixed.Select(i => card with { Id = i }).ToArray(), mixed.Select(i => card with { Id = i }).ToArray());
        check(hands.Hand.Select(c => (int)c.Id).SequenceEqual(new[] { 1, 2, 3, 4, 5 }) && hands.DeckCount(1) == 35, "Ordered decks deal the first five cards and keep the rest in order");

        var catalog = new[] { card };
        var ok = YdrReplayRunner.Run(file, catalog);
        check(ok.Status == YdrReplayStatus.Match && ok.Decisions == 3 && ok.ComparedRows == 3 && ok.FirstDivergence is null && ok.NextRecord == 13,
            $"YDR replay matches draw, summon and turn advance ({ok.Status}: {ok.StopReason}{ok.FirstDivergence})");
        var wrong = YdrReplayRunner.Run(YdrFile.Parse(Build(deck, deck, Replay(25))), [card, card with { Id = 25 }]);
        check(wrong.Status == YdrReplayStatus.Mismatch && wrong.FirstDivergence is { Record: 9, Kind: "placement" }, "YDR replay reports a hand/placement divergence at its record");
        var unknown = YdrReplayRunner.Run(YdrFile.Parse(Build(deck, deck, [.. opening, (0x01,0,0,0), (0x50,0,0,0), (0x61,1,1,0), (0x77,0,0,0)])), catalog);
        check(unknown.Status == YdrReplayStatus.Inconclusive && unknown.UnmappedOpcodes.ContainsKey("0x77") && unknown.NextRecord == 7,
            "YDR replay stops inconclusive on an unmapped opcode instead of skipping it");
    }

    private static bool Throws(Action action)
    {
        try { action(); return false; } catch (InvalidDataException) { return true; }
    }
}
