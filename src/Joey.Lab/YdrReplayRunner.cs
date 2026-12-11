using System.Text.Json;
using Joey.Core;

namespace Joey.Lab;

/// <summary>Outcome of a replay run. <c>Match</c> means only that the covered prefix agrees; it never means rule parity.</summary>
public enum YdrReplayStatus { Match, Mismatch, Inconclusive }

public sealed record YdrDivergence(int Record, string Kind, string Expected, string Actual);

public sealed record YdrReplayReport(string Schema, string ReplaySha256, string? OpeningSha256, YdrReplayStatus Status,
    int RecordCount, int NextRecord, int Decisions, int ComparedRows, string? StopReason,
    YdrDivergence? FirstDivergence, IReadOnlyDictionary<string, int> UnmappedOpcodes,
    IReadOnlyDictionary<string, string> IgnoredOpcodes, IReadOnlyDictionary<string, int> SkippedInEffects, int AnsweredDecisions, int AnsweredSelections, int InferredDecisions, string Scope);

/// <summary>Lockstep replay: the recorded <i>decisions</i> (placements, attacks, phase changes, turn start) are fed
/// to the Core through the shared console command API; the recorded <i>results</i> (draws, LP, battle removal, turn
/// advance) are never fed in, only compared with what the engine produced. The run stops at the first difference,
/// the first opcode it cannot classify, or the first question the engine asks that the replay does not answer.</summary>
public static class YdrReplayRunner
{
    public const string SchemaName = "yugire-ydr-replay-v1";

    // Opcodes skipped without effect on the run. Each entry is an UNVERIFIED reading, listed in every report.
    // 0D/50/51/52 are the ones the opening check of reconstruct_joey_replay_opening.py already skips; 02 sits
    // between phase marker 55 and the 03 turn advance. Anything outside this set stops the run.
    private static readonly IReadOnlyDictionary<int, string> Ignored = new Dictionary<int, string>
    {
        [0x0D] = "notice/presentation record seen before placements (unverified)",
        [0x50] = "Draw Phase marker (hypothesis)",
        [0x51] = "Standby Phase marker (hypothesis)",
        [0x52] = "Main Phase 1 marker (hypothesis)",
        [0x02] = "end-of-turn cleanup preceding 03 (hypothesis)",
        [0x88] = "marker of a face-up card's automatic trigger (5,1,1 / 5,0,0 before its 072 payout: Solemn Wishes) or of a Type menu (DNA Surgery) (hypothesis)",
        [0xA5] = "token summon detail record after E6 (Slime Token of Jam Breeding Machine) (hypothesis)",
        [0x0C] = "marker seen around battle and effect windows, with a small count (hypothesis)",
        [0xC6] = "hand shuffle: its seed is fed to the engine's own hand shuffle (the engine must shuffle where the original did)",
        [0x60] = "Deck shuffle: seed fed to the engine's Deck shuffle",
        [0xAE] = "field shuffle of face-down monsters: seed fed to the engine's shuffle",
        [0x75] = "a card is shown to both players (a drawn card checked by Crush Card, a flip); the state change has its own records (hypothesis)",
        [0x1F] = "the shown card goes back to the hand (hypothesis)",
        [0x73] = "notice that a face-up card's automatic effect starts (Standby Phase: Lightforce Sword's return, a Spell's upkeep); the state change follows in its own records (hypothesis)",
        [0x8E] = "card moved between zones (key in the high byte); answers that use it consume it first, others are only notices here (hypothesis)",
        [0x87] = "a restriction ends at a Draw Phase (Cold Wave lifted; the engine lifts its own lock); 086 starts it and is skipped inside the effect block",
        [0x91] = "player chose to activate a Set card at a prompt (always followed by 0E yes and the 72 of that card; declines are not recorded; hypothesis); the engine's own question is answered from the 72 that follows",
        [0x0E] = "response/chain prompt record (5,1,1 yes / 5,1,0 no, hypothesis)",
        [0x8B] = "notice after the End Phase marker, seen with a timed Spell on the field (hypothesis)",
        [0x95] = "tribute card leaving the field, after its 57 (hypothesis)",
        [0xE6] = "card-id notice immediately before a monster placement; also used when a monster returns (hypothesis)",
        [0x6F] = "notice immediately after a monster placement (hypothesis)",
        [0x92] = "notice after placements (hypothesis)",
    };

    /// <summary>Lets another host (the App's presentation gate) drive the same replay: it creates the console session
    /// with its own gate, advances one frame whenever the queue is busy, and sees every mapped row (sequence, native words).</summary>
    public sealed class Host
    {
        public Func<Duel, IReadOnlyList<Card>, DuelConsoleSession>? CreateSession { get; init; }
        public Func<DuelConsoleSession, ActionTickResult>? Step { get; init; }
        public Action<long, ushort[]>? OnMappedRow { get; init; }
        /// <summary>True while the presentation still plays (banners, flights) though the queue is idle: the next decision waits for it, as a player would.</summary>
        public Func<bool>? VisualsBusy { get; init; }
    }

    public static YdrReplayReport Run(YdrFile replay, IReadOnlyList<Card> catalog, int maxRecords = int.MaxValue, Host? host = null)
    {
        var byId = catalog.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var wantedIndex in (Environment.GetEnvironmentVariable("YDR_INDEX") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            if (int.TryParse(wantedIndex, out var wi) && catalog.FirstOrDefault(c => c.Index == wi) is { } ic) Console.Error.WriteLine($"index {wi}: resource {ic.Id} {ic.Name}");
        foreach (var wanted in (Environment.GetEnvironmentVariable("YDR_CARD") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            if (ushort.TryParse(wanted, out var wid) && byId.TryGetValue(wid, out var wc)) Console.Error.WriteLine($"card {wid}: index {wc.Index} props {wc.Properties:X8} {wc.Name} :: {wc.Description}");
        var unmapped = new SortedDictionary<string, int>();
        var skippedInEffects = new SortedDictionary<string, int>();
        int answeredDecisions = 0, answeredSelections = 0, inferredDecisions = 0;
        var usedPositions = new HashSet<int>();
        var usedActivations = new HashSet<int>();
        // Field picks already answered from a record, and the card whose effect made the last one: a follow-up
        // question of the same effect ("return another monster?") is answered by whether another pick record follows.
        var usedPickRecords = new HashSet<int>();
        int? lastPickSourceId = null;
        var moreCopies = new Dictionary<int, int>(); // extra accepted questions of a recruiter, from the 070 records of one effect
        var pendingTributes = new List<int>(); // 057 names a field slot offered as a Tribute; the CE that follows uses them
        var reshuffledAt = new int?[2]; // engine side -> record of the effect that reshuffled its Deck
        bool inEffect = false; // between a face-up activation and the next decision record
        int decisions = 0, compared = 0, cursor = 0;
        YdrDivergence? divergence = null;
        string? stop = null;
        string? openingHash = null;
        YdrReplayReport Finish(YdrReplayStatus status) => new(SchemaName, replay.Sha256, openingHash, status, replay.Records.Count,
            cursor, decisions, compared, stop, divergence, unmapped,
            Ignored.ToDictionary(p => $"0x{p.Key:X2}", p => p.Value), skippedInEffects, answeredDecisions, answeredSelections, inferredDecisions,
            "ordered projection of draws, LP deltas, placements, battle declaration/removal and turn advance; " +
            "opening hands come from the static shuffle reconstruction; not rule parity");

        ushort[][] order;
        int[][] nativeKeys;
        try { (order, nativeKeys) = replay.ReconstructOpeningWithKeys(); }
        catch (NotSupportedException ex) { stop = ex.Message; return Finish(YdrReplayStatus.Inconclusive); }
        openingHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(
            string.Join(';', order.Select(d => string.Join(',', d))))));
        var missing = order.SelectMany(d => d).Distinct().Where(id => !byId.ContainsKey(id)).ToArray();
        if (missing.Length > 0) { stop = "Catalogue lacks resource IDs: " + string.Join(",", missing.Take(8)); return Finish(YdrReplayStatus.Inconclusive); }

        // Opening: 14, 10, then 5 cards for each side (first side first). Hands come from the reconstruction.
        var r = replay.Records;
        bool Opening(int i, int op, int side, int a, int b) =>
            r.Count > i && r[i].Op == op && r[i].Side == side && r[i].A == a && r[i].B == b && r[i].C == 0;
        if (!(Opening(0, 0x14, 0, 0, 0) && Opening(1, 0x10, 0, 0, 0) &&
              Opening(2, 0x61, (int)replay.FirstSide, 0, 5) && Opening(3, 0x61, 1 - (int)replay.FirstSide, 0, 5)))
        { stop = "Replay does not open with 14, 10 and two 5-card draws."; return Finish(YdrReplayStatus.Inconclusive); }
        // The engine's side 0 is the player who takes turn 1, which is native side FirstSide: native = engine ^ first.
        int first = (int)replay.FirstSide;
        var duel = Duel.FromOrderedDecks(order[first].Select(id => byId[id]).ToArray(), order[1 - first].Select(id => byId[id]).ToArray());
        var session = host?.CreateSession?.Invoke(duel, catalog) ?? new DuelConsoleSession(duel, cards: catalog);
        var scripted = new ScriptedRandom(unchecked(1979 ^ 0x4D4A3220)); // the engine's own stream, as FromOrderedDecks seeds it
        duel.UseEffectRandom(scripted);
        // Native card keys mirrored for each engine side, so that two copies of one card can be told apart.
        var handKeys = new List<int>[2];
        var deckKeys = new List<int>[2];
        for (int e = 0; e < 2; e++)
        {
            handKeys[e] = nativeKeys[e ^ first].Take(5).ToList();
            deckKeys[e] = nativeKeys[e ^ first].Skip(5).ToList();
        }
        bool KeysSynced(int e) => handKeys[e].Count == duel.HandFor(e).Count && deckKeys[e].Count == duel.DeckCount(e);
        var usedRandomKeys = new HashSet<int>();
        var usedTypeRecords = new HashSet<int>();
        // DNA Surgery: 088 (5, Type, 0) carries the Type the player chose in the menu.
        duel.UseTypeChooser(_ =>
        {
            var menu = Lookahead(12).Where(x => x.Op == 0x88 && x.B is >= 1 and <= 20 && x.C == 0 && !usedTypeRecords.Contains(x.Index)).Cast<YdrRecord?>().FirstOrDefault();
            if (menu is not { } m) return null;
            usedTypeRecords.Add(m.Index);
            return m.B;
        });
        var usedSeeds = new HashSet<int>();
        // A Deck (0x60) or hand (0xC6) shuffle is seeded with one 15-bit value, and the record carries it: feed them in record order.
        scripted.SeedProvider = () =>
        {
            foreach (var x in Lookahead(100).Where(x => x.Op is 0x60 or 0xC6 or 0xAE && !usedSeeds.Contains(x.Index)))
            {
                usedSeeds.Add(x.Index);
                if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   shuffle seed {x.A} from #{x.Index} ({(x.Op == 0x60 ? "deck" : x.Op == 0xAE ? "field" : "hand")})");
                return x.A;
            }
            reshuffledAt[0] ??= cursor; // no recorded seed: this shuffle follows the engine's own stream
            reshuffledAt[1] ??= cursor;
            return null;
        };
        bool randomArmed = false; // only an activation may script a random pick, and only once
        // A random pick from a hand: the original's pick is the next 8E key (not yet used) that sits in a hand of that size.
        scripted.Provider = max =>
        {
            if (!randomArmed) return null;
            if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   random asked for {max}: lookahead 8E {string.Join(',', Lookahead().Where(x => x.Op == 0x8E).Select(x => x.A >> 8))} hands {duel.HandFor(0).Count}/{duel.HandFor(1).Count}");
            foreach (var x in Lookahead().Where(x => x.Op == 0x8E && !usedRandomKeys.Contains(x.Index)))
                for (int e = 0; e < 2; e++)
                    if (duel.HandFor(e).Count == max && handKeys[e].IndexOf(x.A >> 8) is >= 0 and var at && at < max &&
                        KeyedResource(x.A) == duel.HandFor(e)[at].Id)
                    {
                        usedRandomKeys.Add(x.Index);
                        randomArmed = false;
                        if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   random pick -> hand index {at} of side {e} (record #{x.Index})");
                        handKeys[e].RemoveAt(at);
                        return at;
                    }
            return null;
        };
        var expected = new List<(YdrRecord Record, ushort[] Words)>();
        int traceCursor = 0;
        var actual = new List<ushort[]>();
        cursor = 4;

        // Drains the queue; returns false (with stop set) when it blocks on a question or faults.
        int? KeyedResource(ushort word)
        {
            int key = word >> 8, owner = key & 1, ordinal = (key >> 1) - 1;
            var main = replay.Decks[owner].Main;
            return ordinal >= 0 && ordinal < main.Length ? main[ordinal] : null;
        }

        // Records that may answer a question the engine raises now: what follows the current record, up to the next
        // record that starts a new player action (or 40 records).
        IEnumerable<YdrRecord> Lookahead(int reach = 40)
        {
            for (int i = cursor + 1; i < r.Count && i < cursor + 1 + reach; i++)
            {
                int o = r[i].Op;
                if (o is 0x01 or 0xCE or 0x33 or 0x34 or 0x32 or 0x55 || o == 0xCF && r[i].C == 0) yield break;
                yield return r[i];
            }
        }

        bool Drain()
        {
            for (int guard = 0; guard < 24; guard++)
            {
                try
                {
                    for (int i = 0; i < 2048 && (session.Queue.IsBusy || host?.VisualsBusy?.Invoke() == true); i++)
                    {
                        var tick = host?.Step is { } step ? step(session) : session.Queue.Tick();
                        if (tick is ActionTickResult.WaitingForDecision or ActionTickResult.Blocked) break;
                    }
                }
                catch (InvalidOperationException ex) { stop = "Engine fault: " + ex.Message; return false; }
                if (session.Queue.PendingDecision is { } d)
                {
                    // Optional activation windows: the replay says yes by recording that card's effect (0x72) right after;
                    // silence means the player declined. Other kinds (LP payment, position, coin) are not mapped.
                    if (d.Kind == EffectDecisionKind.SummonPosition)
                    {
                        // The position of a Special Summon: 0x70's last word is 1 for face-up Attack, 0x100 for Defense (accept = Attack).
                        // Linked to the card by the DF record naming it (same second word), even when an earlier pick already read it.
                        var linkOfCard = Lookahead(100).Where(x => x.Op == 0xDF && x.A == d.Source.Id).Select(x => (int?)x.B).FirstOrDefault();
                        var posRecord = Lookahead(100).Where(x => x.Op == 0x70 && !usedPositions.Contains(x.Index)).Cast<YdrRecord?>().FirstOrDefault();
                        if (linkOfCard is { } linkedB && Lookahead(100).Where(x => x.Op == 0x70 && x.B == linkedB).Cast<YdrRecord?>().FirstOrDefault() is { } linked)
                            posRecord = linked;
                        if (posRecord is not { } rec70) { stop = $"Engine asks the summon position of {d.Source.Name} and no 070 record follows."; return false; }
                        usedPositions.Add(rec70.Index);
                        if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   position {d.Source.Name} -> {((rec70.C & 0x100) != 0 ? "defense" : "attack")} (#{rec70.Index})");
                        var posAnswer = session.Execute($"decision {d.Id} {((rec70.C & 0x100) != 0 ? "decline" : "accept")}");
                        if (!posAnswer.Success) { stop = $"Position answer rejected: {posAnswer.Message}"; return false; }
                        answeredDecisions++;
                        inEffect = true;
                        continue;
                    }
                    if (d.Kind == EffectDecisionKind.PayLifePointsForRevival)
                    {
                        // Revival Jam: the player pays when a Life Points payment of that cost (043, last word 0) follows.
                        bool pays = Lookahead().Any(x => (x.Side ^ first) == d.Owner && x.Op == 0x43 && x.C == 0 && x.A == d.LifePointCost); // the declaration (072) is a separate question; the payment (043, last word 0) comes when it resolves
                        var payAnswer = session.Execute($"decision {d.Id} {(pays ? "accept" : "decline")}");
                        if (!payAnswer.Success) { stop = $"Payment answer rejected: {payAnswer.Message}"; return false; }
                        if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   revival payment {d.LifePointCost} (LP {duel.Life[0]}/{duel.Life[1]}) -> {(pays ? "pay" : "decline")}");
                        answeredDecisions++;
                        inEffect = true;
                        continue;
                    }
                    if (d.Kind is not (EffectDecisionKind.ActivateCard or EffectDecisionKind.OptionalEffect))
                    { stop = $"Engine asks a {d.Kind} question for {d.Source.Name} (resource {d.Source.Id}) that is not mapped."; return false; }
                    var activations = Lookahead().Where(x => x.Op == 0x72 && (x.Side ^ first) == d.Owner && !usedActivations.Contains(x.Index)).ToList();
                    var activatedIds = activations.Select(x => (int)x.A).ToHashSet();
                    bool yes = activatedIds.Contains(d.Source.Id);
                    // A same-name recruiter (Nimble Momonga) asks once per copy but the replay records one 072 and one 070 per copy.
                    if (!yes && d.Kind == EffectDecisionKind.OptionalEffect && moreCopies.TryGetValue(d.Source.Id, out int copiesLeft) && copiesLeft > 0)
                    { yes = true; moreCopies[d.Source.Id] = copiesLeft - 1; }
                    // A further question of the effect that just picked on the field (Penguin Soldier's "another monster?"):
                    // yes when the replay names one more field pick for it.
                    if (!yes && d.Kind == EffectDecisionKind.OptionalEffect && lastPickSourceId == d.Source.Id &&
                        Lookahead().Any(x => !usedPickRecords.Contains(x.Index) && x.Op is 0x79 or 0x08))
                        yes = true;
                    // The window offers several Set cards (Source is only the first): accept the one the replay activates.
                    string pickArgs = "";
                    if (!yes && d.Kind == EffectDecisionKind.ActivateCard && d.Choices is { Count: > 1 })
                        for (int slot = 0; slot < 5; slot++)
                            if (duel.Spells[d.Owner, slot] is { } candidate && duel.SpellFaceDown[d.Owner, slot] && activatedIds.Contains(candidate.Id))
                            { yes = true; pickArgs = $" {d.Owner} {slot}"; break; }
                    if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   decision {d.Kind} {d.Source.Name}({d.Source.Id}) owner {d.Owner} choices {d.Choices?.Count ?? 0} sets [{string.Join(",", Enumerable.Range(0, 5).Select(sl => duel.Spells[d.Owner, sl] is { } sc ? sc.Id + (duel.SpellFaceDown[d.Owner, sl] ? "f" : "u") : "-"))}] activated-in-replay [{string.Join(",", activatedIds)}] -> {(yes ? "accept" : "decline")}");
                    if (yes)
                    {
                        // Each recorded activation answers one question only (two copies of a trap are two activations).
                        int activatedId = pickArgs.Length > 0 ? duel.Spells[d.Owner, int.Parse(pickArgs.Split(' ')[2])]!.Id : d.Source.Id;
                        if (activations.FirstOrDefault(x => x.A == activatedId) is { Raw: not 0 } used)
                        {
                            usedActivations.Add(used.Index);
                            if (d.Kind == EffectDecisionKind.OptionalEffect)
                                moreCopies[d.Source.Id] = Math.Max(0, r.Count(x => x.Index > used.Index && x.Index <= used.Index + 10 && x.Op == 0x70) - 1);
                        }
                    }
                    if (yes) randomArmed = true; // a trap's own random pick (Lightforce Sword) reads the 8E that follows
                    var answer = session.Execute($"decision {d.Id} {(yes ? "accept" : "decline")}{(yes ? pickArgs : "")}");
                    if (!answer.Success) { stop = $"Decision answer rejected: {answer.Message}"; return false; }
                    answeredDecisions++;
                    if (yes) inEffect = true;
                    continue;
                }
                if (session.HasPendingEndDiscard)
                {
                    // End Phase with too many cards: 08E names the card sent to the Graveyard (key in its high byte).
                    int discardSide = duel.ActivePlayer;
                    var hand = duel.HandFor(discardSide);
                    foreach (var x in Lookahead().Where(x => x.Op == 0x8E && !usedRandomKeys.Contains(x.Index)))
                    {
                        if (KeyedResource(x.A) is not { } wanted) continue;
                        int at = handKeys[discardSide].IndexOf(x.A >> 8);
                        if (at < 0 || at >= hand.Count || hand[at].Id != wanted)
                            at = Enumerable.Range(0, hand.Count).FirstOrDefault(i => hand[i].Id == wanted, -1);
                        if (at < 0) continue;
                        usedRandomKeys.Add(x.Index);
                        if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   end-phase discard -> hand index {at} (resource {wanted}, record #{x.Index})");
                        if (handKeys[discardSide].IndexOf(x.A >> 8) is >= 0 and var removeAt) handKeys[discardSide].RemoveAt(removeAt);
                        var discarded = session.Execute($"discard-end {at}");
                        if (!discarded.Success) { stop = $"End Phase discard rejected: {discarded.Message}"; return false; }
                        goto discardDone;
                    }
                    stop = "End Phase requires a discard and no 08E record names a card in hand.";
                    return false;
                discardDone:
                    continue;
                }
                if (session.HasPendingChoice)
                {
                    if (session.PendingChoicePrompt.Contains("select-flip", StringComparison.Ordinal))
                    {
                        // A target on the field. With a single legal option the pick is forced; with several, the replay's
                        // own target record is not decoded yet, so the run stops.
                        var options = session.Execute("choices").Message.Split('\n').Skip(1)
                            .Select(l => l.Split(':', 2)[0].Trim()).Where(l => l.Length > 0).ToArray();
                        if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   field options: {string.Join(" | ", options)}");
                        if (options.Length > 1)
                        {
                            // 079 records the card removed from the field: raw side, then slot (0-4 monster, 5-9 Spell/Trap, 10 field).
                            // 083 records a control change: source as slot*256 + native side (Change of Heart).
                            var removed = Lookahead().Where(x => !usedPickRecords.Contains(x.Index)).Select(x => (x.Index, Pick: x.Op switch
                            {
                                0x95 when x.A < 5 => $"{x.Side ^ first} {x.A}", // 095: the Tribute offered
                                0x79 => $"{x.Side ^ first} " + (x.A < 5 ? $"{x.A}" : x.A < 10 ? $"st {x.A - 5}" : "field"),
                                0x83 when x.A >> 8 < 5 && (x.A & 0xFF) < 2 => $"{(x.A & 0xFF) ^ first} {x.A >> 8}",
                                // 008 (side, slot*256 + kind): the card a FLIP or effect picked (kind 0 monster zone, 5 Spell/Trap zone, 10 field)
                                0x08 when x.A < 2 && (x.B & 0xFF) is 0 or 5 or 10 && x.B >> 8 < 5 =>
                                    $"{x.A ^ first} " + ((x.B & 0xFF) == 0 ? $"{x.B >> 8}" : (x.B & 0xFF) == 5 ? $"st {x.B >> 8}" : "field"),
                                _ => null
                            })).Where(o => o.Pick is not null).ToArray(); // in record order: the first the replay names, not the first option
                            var match = removed.Where(o => options.Contains(o.Pick)).Take(1).ToArray(); // the first removal the replay names, not the first option
                            if (match.Length >= 1) { options = [match[0].Pick!]; usedPickRecords.Add(match[0].Index); }
                        }
                        if (options.Length != 1)
                        { stop = $"Engine offers {options.Length} field targets and the replay's target record is not decoded: " + string.Join(" | ", options); return false; }
                        if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   field choice -> select-flip {options[0]} (only option)");
                        lastPickSourceId = duel.PendingCardChoice?.Source.Id;
                        var forced = session.Execute($"select-flip {options[0]}");
                        if (!forced.Success) { stop = $"Field choice rejected: {forced.Message}"; return false; }
                        answeredSelections++;
                        inEffect = true;
                        continue;
                    }
                    // A deck/hand/graveyard pick: the replay names the chosen card id in a following record (E6 = card moved).
                    var listing = session.Execute("choices").Message.Split('\n').Skip(1)
                        .Select(l => l.Split(':', 2)).Where(p => p.Length == 2 && int.TryParse(p[0], out _) && int.TryParse(p[1], out _))
                        .Select(p => (Index: int.Parse(p[0]), Id: int.Parse(p[1]))).ToArray();
                    // E6/DF carry the card id. 8E carries a card key in its high byte: ordinal*2+owner, ordinal being the card's position
                    // in the serialized main deck before the shuffle (see reconstruct_joey_replay_opening.py), so its id is read from there.
                    // A DF (card moved from a pile) belongs to the chooser's own side (The Shallow Grave: each player picks one).
                    int? chooserSide = System.Text.RegularExpressions.Regex.Match(session.Execute("choices").Message, @"Chooser \d+: side (\d)") is { Success: true } sideMatch ? int.Parse(sideMatch.Groups[1].Value) : null;
                    var named = Lookahead().Where(x => x.Op != 0xDF || chooserSide is null || (x.Side ^ first) == chooserSide).SelectMany(x => x.Op is 0xE6 or 0xDF ? new[] { (int)x.A }
                        : x.Op == 0x8E && KeyedResource(x.A) is { } keyed ? new[] { keyed } : []).ToArray();
                    var pick = listing.Where(c => named.Contains(c.Id)).Select(c => ((int Index, int Id)?)c).FirstOrDefault();
                    // Fallback: a card the replay shows (075) soon after names a search pick that no 0E6/0DF/08E does (Sangan, perdi-por-cartas 375-378).
                    if (pick is null)
                    {
                        var shown = Lookahead(100).Where(x => x.Op == 0x75).Select(x => (int)x.A).ToArray();
                        pick = listing.Where(c => shown.Contains(c.Id)).Select(c => ((int Index, int Id)?)c).FirstOrDefault();
                    }
                    // Two copies of one card: the 8E key says which one, when the mirrored hand order is still in step.
                    var header = System.Text.RegularExpressions.Regex.Match(session.Execute("choices").Message, @"Chooser \d+: side (\d) (\w+)");
                    int? handSide = header.Success && header.Groups[2].Value == "Hand" ? int.Parse(header.Groups[1].Value) : null;
                    if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   keys: counts k-hand {handKeys[0].Count}/{handKeys[1].Count} k-deck {deckKeys[0].Count}/{deckKeys[1].Count} engine hand {duel.HandFor(0).Count}/{duel.HandFor(1).Count} deck {duel.DeckCount(0)}/{duel.DeckCount(1)} handSide={handSide} synced={(handSide is { } q ? KeysSynced(q) : false)} hand={(handSide is { } q2 ? string.Join(',', handKeys[q2]) : "")} wanted={string.Join(',', Lookahead().Where(x => x.Op == 0x8E).Select(x => x.A >> 8))} listing={string.Join(',', listing.Select(c => c.Index + ":" + c.Id))}");
                    if (handSide is { } hs)
                        foreach (var x in Lookahead().Where(x => x.Op == 0x8E))
                        {
                            int at = handKeys[hs].IndexOf(x.A >> 8);
                            if (at >= 0 && listing.FirstOrDefault(c => c.Index == at) is { Id: > 0 } exact && KeyedResource((ushort)(x.A)) == exact.Id) { pick = exact; break; }
                        }
                    // A choice of several cards (Graceful Charity discards two): the next 08E keys name them.
                    var multi = System.Text.RegularExpressions.Regex.Match(session.Execute("choices").Message, @"takes (\d+) distinct indices");
                    if (multi.Success && handSide is { } multiSide)
                    {
                        int need = int.Parse(multi.Groups[1].Value);
                        var indices = new List<int>();
                        foreach (var x in Lookahead().Where(x => x.Op == 0x8E))
                        {
                            // The mirrored hand may not hold the cards just drawn by this effect: name them by resource id instead.
                            int at = handKeys[multiSide].IndexOf(x.A >> 8);
                            if (!(at >= 0 && !indices.Contains(at) && listing.Any(c => c.Index == at && c.Id == KeyedResource((ushort)x.A))))
                                at = KeyedResource((ushort)x.A) is { } wantedId ? listing.Where(c => c.Id == wantedId && !indices.Contains(c.Index)).Select(c => c.Index).DefaultIfEmpty(-1).First() : -1;
                            if (at >= 0) indices.Add(at);
                            if (indices.Count == need) break;
                        }
                        if (indices.Count == need)
                        {
                            if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   selection -> select-hand {string.Join(' ', indices)}");
                            var many = session.Execute("select-hand " + string.Join(' ', indices));
                            if (!many.Success) { stop = $"Selection answer rejected: {many.Message}"; return false; }
                            foreach (int removeIndex in indices.OrderByDescending(i => i)) if (removeIndex < handKeys[multiSide].Count) handKeys[multiSide].RemoveAt(removeIndex);
                            answeredSelections++;
                            inEffect = true;
                            continue;
                        }
                    }
                    if (listing.Length == 0 || pick is null)
                    { stop = "Engine waits for a selection the replay does not answer: " + session.PendingChoicePrompt + " " + session.Execute("choices").Message.Replace("\n", " | "); return false; }
                    if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   selection -> select-hand {pick.Value.Index} (resource {pick.Value.Id})");
                    // 0x70 records the position of a special summon: argument 3 is 1 for face-up Attack, 0x100 for Defense.
                    // The console only offers `set` (face-down Defense) when the card lets the player choose.
                    // The 0x70 of this pick shares its second argument with the DF record that names the same card (DF 1345,18 / 70 0,18,1).
                    var picked = pick.Value.Id;
                    var linkKey = Lookahead().Where(x => x.Op == 0xDF && x.A == picked).Select(x => (int?)x.B).FirstOrDefault();
                    var position = Lookahead().Where(x => x.Op == 0x70 && !usedPositions.Contains(x.Index) && (linkKey is null || x.B == linkKey))
                        .Cast<YdrRecord?>().FirstOrDefault();
                    if (position is { } pos) usedPositions.Add(pos.Index);
                    var chosen = session.Execute($"select-hand {pick.Value.Index}" + (position is { C: 0x100 } ? " set" : ""));
                    if (!chosen.Success && position is { C: 0x100 }) chosen = session.Execute($"select-hand {pick.Value.Index}");
                    if (!chosen.Success) { stop = $"Selection answer rejected: {chosen.Message}"; return false; }
                    if (handSide is { } removedSide && pick.Value.Index < handKeys[removedSide].Count && KeyedResource((ushort)(handKeys[removedSide][pick.Value.Index] << 8)) == pick.Value.Id) handKeys[removedSide].RemoveAt(pick.Value.Index);
                    answeredSelections++;
                    inEffect = true;
                    continue;
                }
                break;
            }
            if (session.Queue.PendingDecision is not null || session.HasPendingChoice) { stop = "Engine kept asking questions after 24 answers."; return false; }
            randomArmed = false;
            if (session.Queue.IsBusy) { stop = "Queue did not drain."; return false; }
            var trace = session.Queue.Trace;
            var rows = ActionTraceProjection.ReadExecuted(trace.Skip(traceCursor).Where(t => t.Stage == ActionTraceStage.Executed)
                .Select(t => t));
            traceCursor = trace.Count;
            foreach (var row in rows)
                if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   engine: {row.Command} {row.Outcome} {row.Mapping} {(row.Args is { } a ? Fmt(a) : "-")} {row.Detail} {(row.BattleCalculation is { } bc ? bc.ToString() : "")}");
            foreach (var row in rows)
                if (row.Mapping == "mapped" && row.Args is { } drawn && (drawn[0] & 0xFFF) == 0x61 && deckKeys[drawn[0] >> 15].Count > 0)
                {
                    handKeys[drawn[0] >> 15].Add(deckKeys[drawn[0] >> 15][0]);
                    deckKeys[drawn[0] >> 15].RemoveAt(0);
                }
            foreach (var row in rows)
                if (row.Mapping == "mapped" && row.Args is { } words)
                {
                    ushort[] nativeWords = first == 0 ? words : [(ushort)(words[0] ^ 0x8000), words[1], words[2], (words[0] & 0xFFF) == 0x33 ? (ushort)(3 - words[3]) : words[3]]; // 033's last word is the defend
                    actual.Add(nativeWords);
                    host?.OnMappedRow?.Invoke(row.Sequence, nativeWords);
                }
            return true;
        }

        // Compares everything the native side recorded since the last decision with what the engine produced.
        bool Settle(int boundary, bool partial = false)
        {
            int n = Math.Min(expected.Count, actual.Count);
            for (int i = 0; i < n; i++)
            {
                if (expected[i].Words.SequenceEqual(actual[i])) continue;
                divergence = new(expected[i].Record.Index, "row", Fmt(expected[i].Words), Fmt(actual[i]));
                cursor = expected[i].Record.Index;
                return false;
            }
            if (!partial && expected.Count != actual.Count)
            {
                var rec = expected.Count > n ? expected[n].Record : r[Math.Min(boundary, r.Count - 1)];
                divergence = new(rec.Index, expected.Count > n ? "missing-in-engine" : "extra-in-engine",
                    expected.Count > n ? Fmt(expected[n].Words) : "(none)", actual.Count > n ? Fmt(actual[n]) : "(none)");
                cursor = rec.Index;
                return false;
            }
            compared += n;
            expected.Clear(); actual.Clear();
            return true;
        }

        // Settles the previous segment first, then expects the decision's own record (when comparable) from this one.
        bool Issue(YdrRecord rec, string line, bool own = false, bool settle = true)
        {
            if (settle && !Settle(rec.Index)) return false;
            if (own) expected.Add((rec, [rec.Raw, rec.A, rec.B, rec.C]));
            decisions++;
            if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"#{rec.Index} {rec} -> {line}  [hand k/e {handKeys[0].Count}/{duel.HandFor(0).Count} {handKeys[1].Count}/{duel.HandFor(1).Count}, deck k/e {deckKeys[0].Count}/{duel.DeckCount(0)} {deckKeys[1].Count}/{duel.DeckCount(1)}] turn {duel.Turn} f0=[{string.Join(",", Enumerable.Range(0,5).Select(z => duel.Monsters[0,z]?.Id.ToString() ?? "-"))}] f1=[{string.Join(",", Enumerable.Range(0,5).Select(z => duel.Monsters[1,z]?.Id.ToString() ?? "-"))}] spells0=[{string.Join(",", Enumerable.Range(0,5).Select(z => duel.Spells[0,z]?.Id.ToString() ?? "-"))}] spells1=[{string.Join(",", Enumerable.Range(0,5).Select(z => duel.Spells[1,z]?.Id.ToString() ?? "-"))}]");
            if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1" && line.StartsWith("attack", StringComparison.Ordinal))
                Console.Error.WriteLine($"   field before attack: s0=[{string.Join(",", Enumerable.Range(0,5).Select(z => duel.Monsters[0,z] is { } a0 ? a0.Id + (duel.MonsterFaceDown[0,z] ? "f" : "") + (duel.DefensePosition[0,z] ? "d" : "a") : "-"))}] s1=[{string.Join(",", Enumerable.Range(0,5).Select(z => duel.Monsters[1,z] is { } a1 ? a1.Id + (duel.MonsterFaceDown[1,z] ? "f" : "") + (duel.DefensePosition[1,z] ? "d" : "a") : "-"))}]");
            var result = session.Execute(line);
            if (!result.Success)
            {
                divergence = new(rec.Index, "decision-rejected", rec.ToString(), $"`{line}`: {result.Message} [{(duel.Hand.Count > 0 && int.TryParse(line.Split(' ').ElementAtOrDefault(1), out int hi) && hi < duel.Hand.Count ? duel.Hand[hi].Name + " lvl-class " + duel.Hand[hi].Properties : "")}] hand=[{string.Join(",", duel.Hand.Select(c => c.Id))}] grave0=[{string.Join(",", duel.Graveyard(0).Select(c => c.Id))}] grave1=[{string.Join(",", duel.Graveyard(1).Select(c => c.Id))}] spells0=[{string.Join(",", Enumerable.Range(0,5).Select(z => duel.Spells[0,z]?.Id.ToString() ?? "-"))}] spells1=[{string.Join(",", Enumerable.Range(0,5).Select(z => duel.Spells[1,z]?.Id.ToString() ?? "-"))}] field0=[{string.Join(",", Enumerable.Range(0,5).Select(z => duel.Monsters[0,z] is { } m0 ? m0.Id + (duel.MonsterFaceDown[0,z] ? "f" : "") + (duel.DefensePosition[0,z] ? "d" : "a") : "-"))}] field1=[{string.Join(",", Enumerable.Range(0,5).Select(z => duel.Monsters[1,z] is { } m1 ? m1.Id + (duel.MonsterFaceDown[1,z] ? "f" : "") + (duel.DefensePosition[1,z] ? "d" : "a") : "-"))}]");
                cursor = rec.Index;
                return false;
            }
            return Drain();
        }

        for (; cursor < r.Count && cursor < maxRecords; cursor++)
        {
            var rec = r[cursor];
            if (rec.Flags != 0) { stop = $"Record {rec} carries unexplained flag bits."; break; }
            int op = rec.Op;
            if (Ignored.ContainsKey(op) && !(op == 0xE6 && rec.B == 0 && rec.C is 3 or 5 && duel.Phase == DuelPhase.Main)) continue;
            switch (op)
            {
                case 0x01: // turn start: the engine's Draw Phase action is the turn draw.
                    inEffect = false;
                    if ((rec.Side ^ first) != duel.ActivePlayer) { divergence = new(rec.Index, "turn-owner", $"side {rec.Side}", $"side {duel.ActivePlayer ^ first}"); goto done; }
                    if (!Issue(rec, "turn draw")) goto done;
                    continue;
                case 0xCF when rec.C == 1 && rec.B >> 8 is >= 5 and <= 10:
                {
                    // Face-up Spell/Trap from hand: an activation. The hand identity is verified like any placement.
                    if (!Placement(rec, duel, first, out string act, out string? actWhy, activation: true))
                    {
                        if (actWhy is not null && reshuffledAt[rec.Side ^ first] is { } activationShuffle && actWhy.StartsWith("hand[", StringComparison.Ordinal))
                            stop = $"Hand differs after the engine reshuffled that Deck for the effect at record {activationShuffle} (the original's shuffle result is not available): {actWhy}";
                        else if (actWhy is not null) divergence = new(rec.Index, "placement", rec.ToString(), actWhy);
                        else stop = $"Activation {rec} is outside the mapped scope.";
                        goto done;
                    }
                    int activatedSide = rec.Side ^ first, activatedAt = rec.B & 0xFF;
                    bool activatedKeyed = KeysSynced(activatedSide);
                    if (Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   sync side {activatedSide}: keys hand {handKeys[activatedSide].Count}/deck {deckKeys[activatedSide].Count} vs engine hand {duel.HandFor(activatedSide).Count}/deck {duel.DeckCount(activatedSide)}");
                    if (activatedKeyed && activatedAt < handKeys[activatedSide].Count) handKeys[activatedSide].RemoveAt(activatedAt); // the engine moves the card out before it resolves
                    randomArmed = true;
                    // Spiritualism and Remove Trap still take their target on the command line: 008 (side, zone 5-9) follows the 072.
                    string targetArgs = "";
                    // An Equip Spell takes its monster with `equip hand INDEX SIDE SLOT`: 008 (side, slot*256) after the 072 names it.
                    if (byId.TryGetValue(rec.A, out var equipCandidate) && equipCandidate.Description.Contains("equip", StringComparison.OrdinalIgnoreCase) &&
                        Lookahead(4).Where(x => x.Op == 0x08 && x.A < 2 && (x.B & 0xFF) == 0 && x.B >> 8 < 5).Cast<YdrRecord?>().FirstOrDefault() is { } equipAim)
                    {
                        randomArmed = false;
                        inEffect = true;
                        if (!Issue(rec, $"equip hand {rec.B & 0xFF} {equipAim.A ^ first} {equipAim.B >> 8}")) goto done;
                        continue;
                    }
                    if (rec.A is 1539 or 1004 && Lookahead(8).Where(x => x.Op == 0x08 && x.A < 2 && x.B is >= 5 and < 10).Cast<YdrRecord?>().FirstOrDefault() is { } aim)
                        targetArgs = $" {aim.A ^ first} spell {aim.B - 5}";
                    bool activated = Issue(rec, $"activate hand {rec.B & 0xFF}{targetArgs}");
                    randomArmed = false;
                    if (!activated) goto done;
                    inEffect = true;
                    continue;
                }
                case 0xCE or 0xCF:
                {
                    inEffect = false;
                    if (duel.Phase == DuelPhase.Battle && !Issue(rec, "battle end", settle: true)) goto done; // Main Phase 2
                    if (!Placement(rec, duel, first, out string line, out string? why))
                    {
                        if (why is not null && reshuffledAt[rec.Side ^ first] is { } shuffleRecord && why.StartsWith("hand[", StringComparison.Ordinal))
                            stop = $"Hand differs after the engine reshuffled that Deck for the effect at record {shuffleRecord} (the original's shuffle result is not available): {why}";
                        else if (why is not null) { divergence = new(rec.Index, "placement", rec.ToString(), why + $"; mirrored keys [{string.Join(",", handKeys[rec.Side ^ first])}]"); } else stop = $"Placement {rec} is outside the mapped scope."; goto done; }
                    if (op == 0xCE && pendingTributes.Count > 0) { line += " " + string.Join(' ', pendingTributes); pendingTributes.Clear(); }
                    int placedSide = rec.Side ^ first, placedAt = rec.B & 0xFF;
                    bool keyed = KeysSynced(placedSide);
                    if (keyed && placedAt < handKeys[placedSide].Count) handKeys[placedSide].RemoveAt(placedAt);
                    if (!Issue(rec, line, own: true)) goto done;
                    continue;
                }
                case 0x33 when rec.C == 2 - rec.Side && rec.A < 5 && rec.B < 5:
                    inEffect = true;
                    if (!Issue(rec, $"attack {rec.A} {rec.B}", own: true)) goto done;
                    continue;
                // E6 with argument 3 is the Flip Summon (the card id, then the slot-less type: 0 normal, 3 flip, 4 special);
                // in some replays an AD (card,0,0) follows it. Either one flips the face-down monster, the second finds it face-up.
                case 0xE6 or 0xAD when (op == 0xE6 ? rec.B == 0 && rec.C == 3 : rec.B == 0 && rec.C == 0) && duel.Phase == DuelPhase.Main:
                {
                    int flipSide = rec.Side ^ first;
                    int flipSlot = Enumerable.Range(0, 5).FirstOrDefault(z => duel.Monsters[flipSide, z]?.Id == rec.A && duel.MonsterFaceDown[flipSide, z], -1);
                    if (flipSlot < 0 && op == 0xAD) continue; // already flipped by the E6 just before
                    if (flipSide != duel.ActivePlayer || flipSlot < 0)
                    { divergence = new(rec.Index, "flip-summon", rec.ToString(), $"no face-down {rec.A} on side {flipSide}'s field (active side {duel.ActivePlayer})"); goto done; }
                    inEffect = true;
                    if (!Issue(rec, $"flip {flipSlot}")) goto done;
                    continue;
                }
                case 0x34 when rec.B == 1 && rec.C == 0 && rec.A < 5:
                    inEffect = true;
                    if (!Issue(rec, $"attack {rec.A} direct", own: true)) goto done;
                    continue;
                case 0x32 when rec.A == 1 && rec.B == 0 && rec.C == 0: // Battle Phase entered (53 follows as its marker)
                    if (!Issue(rec, "battle begin")) goto done;
                    inEffect = true;
                    continue;
                case 0xE6 when rec.B == 0 && rec.C == 5 && duel.Phase == DuelPhase.Main:
                {
                    // Special Summon from the hand by banishing Graveyard cards (Soul of Purity and Light): the two 08E records before it
                    // name the banished cards, 070 after it gives the slot (A>>8) and position.
                    int sbSide = rec.Side ^ first;
                    var banished = Enumerable.Range(Math.Max(0, cursor - 4), Math.Min(4, cursor)).Select(i => r[i])
                        .Where(x => x.Op == 0x8E && KeyedResource(x.A) is not null).Select(x => KeyedResource(x.A)!.Value).ToList();
                    var pos = Lookahead().Where(x => x.Op == 0x70).Cast<YdrRecord?>().FirstOrDefault();
                    int handAt = Enumerable.Range(0, duel.HandFor(sbSide).Count).FirstOrDefault(i => duel.HandFor(sbSide)[i].Id == rec.A, -1);
                    var graveyard = duel.Graveyard(sbSide);
                    var used = new HashSet<int>();
                    var graveIdx = new List<int>();
                    foreach (var id in banished)
                    {
                        int gi = Enumerable.Range(0, graveyard.Count).FirstOrDefault(i => graveyard[i].Id == id && !used.Contains(i), -1);
                        if (gi >= 0) { used.Add(gi); graveIdx.Add(gi); }
                    }
                    // No banish at all: a hand monster that waives its Tribute (The Fiend Megacyber) is logged as an inherent Special Summon.
                    if (banished.Count == 0 && handAt >= 0 && pos is { } waivedPos)
                    {
                        usedPositions.Add(waivedPos.Index);
                        inEffect = true;
                        if (!Issue(rec, $"summon {handAt} {waivedPos.A >> 8}")) goto done;
                        continue;
                    }
                    if (handAt < 0 || pos is not { } p70 || graveIdx.Count == 0 || graveIdx.Count != banished.Count)
                    { stop = $"Special Summon by banishing ({rec}) is outside the mapped scope (hand {handAt}, banished {banished.Count}, found {graveIdx.Count})."; goto done; }
                    usedPositions.Add(p70.Index);
                    inEffect = true;
                    if (!Issue(rec, $"summon-banish {handAt} {p70.A >> 8} {(p70.C == 0x100 ? "defense" : "attack")} {string.Join(' ', graveIdx)}")) goto done;
                    continue;
                }
                // 091 + 0E (yes) + 072 that no engine question asked for: the player activates a Set card of their own in the Main Phase
                // (Crush Card after a Special Summon). The engine's own command is `activate set SLOT`.
                case 0x72 when !usedActivations.Contains(rec.Index) && cursor >= 3 && Enumerable.Range(2, Math.Min(3, cursor - 1)).Any(k => r[cursor - k].Op == 0x91) && Enumerable.Range(1, Math.Min(3, cursor)).Any(k => r[cursor - k].Op == 0x0E) && duel.Phase == DuelPhase.Main:
                {
                    int actSide = rec.Side ^ first;
                    int actSlot = Enumerable.Range(0, 5).FirstOrDefault(z => duel.Spells[actSide, z]?.Id == rec.A && duel.SpellFaceDown[actSide, z], -1);
                    if (actSide != duel.ActivePlayer || actSlot < 0) { if (inEffect) continue; stop = $"Activation {rec} of a Set card: no face-down {rec.A} on side {actSide}'s field."; goto done; }
                    inEffect = true;
                    // A Set Equip Spell (Magical Labyrinth, perdi-por-cartas 559-561): 008 names the monster it goes on.
                    if (byId.TryGetValue(rec.A, out var setEquip) && setEquip.Description.Contains("equip", StringComparison.OrdinalIgnoreCase) &&
                        Lookahead(4).Where(x => x.Op == 0x08 && x.A < 2 && (x.B & 0xFF) == 0 && x.B >> 8 < 5).Cast<YdrRecord?>().FirstOrDefault() is { } setAim)
                    {
                        if (!Issue(rec, $"equip set {actSlot} {setAim.A ^ first} {setAim.B >> 8}")) goto done;
                        continue;
                    }
                    if (!Issue(rec, $"activate set {actSlot}")) goto done;
                    continue;
                }
                case 0x11 when rec.A == 0 && rec.B == 0 && rec.C == 0 && cursor > 0 && r[cursor - 1].Op == 0x79: continue; // follows the replaced Field Spell's removal
                case 0x05 when rec.Index == r[^1].Index - 1 && rec.A == 0 && rec.B == 0 && rec.C == 0:
                    // Exodia victory announced for the raw side of the record, just before the final 004.
                    if (duel.Winner != (rec.Side ^ first)) { divergence = new(rec.Index, "exodia-win", rec.ToString(), $"engine winner {duel.Winner?.ToString() ?? "none"}"); goto done; }
                    continue;
                case 0x04 when rec.Index == r[^1].Index && rec.A <= 1 && rec.B == 0 && rec.C == 0:
                    // The last record: the duel is over (the side bit names the loser or the winner; not decoded yet).
                    if (!duel.GameOver) { divergence = new(rec.Index, "duel-end", rec.ToString(), $"the engine's duel goes on (LP {duel.Life[0]}/{duel.Life[1]}, decks {duel.DeckCount(0)}/{duel.DeckCount(1)})"); goto done; }
                    continue;
                case 0x79 when rec.A is >= 5 and < 10 && rec.B == 1 && rec.C == 2 && cursor > 0 && r[cursor - 1].Op is 0x95 or 0x79: continue; // an Equip Card linked to a Tribute is destroyed with it; the engine does it itself
                case 0x79 when rec.A == 10 && rec.B == 1 && rec.C == 2: continue; // the Field Spell zone (10) replaced by a new Field Spell: the engine sends the old one itself
                case 0x79 when cursor > 0 && r[cursor - 1].Op == 0x1F: continue; // a checked card of the hand destroyed (Crush Card): zone code 11
                case 0x72 when (rec.B & 0xFF) == 0x1F && rec.C == 0: inEffect = true; continue; // a drawn card acts (Parasite Paracide: 072, 04D, 079); the engine ran it with the draw
                case 0x72 when rec.B < 100 && rec.C == 0: continue; // a continuous monster effect announced on arrival (Jinzo): not an activation
                case 0x72 when cursor > 0 && r[cursor - 1].Op == 0x88: continue; // the automatic payout of a face-up card; the engine runs its own
                case 0x8E when usedRandomKeys.Contains(rec.Index): continue; // the card an answer above already used
                case 0x57 when rec.B == 0 && rec.C == 0 && rec.A < 5: pendingTributes.Add(rec.A); continue;
                // 07F (slot, 0, 1) is a manual position change of the monster in that slot (the owner's, Main Phase): it toggles
                // Attack and Defense. Confirmed by playback screenshots: chainlink 297 rotates the Alpha at slot 0 to Attack,
                // 308 rotates side 1's Morphing Jar at slot 1 to Defense. (07F with 1 as second word follows a Flip Summon.)
                case 0x7F when rec.B == 0 && rec.C == 1 && rec.A < 5:
                {
                    int posSide = rec.Side ^ first;
                    if (posSide != duel.ActivePlayer || duel.Phase != DuelPhase.Main || duel.Monsters[posSide, rec.A] is null ||
                        duel.MonsterFaceDown[posSide, rec.A]) continue;
                    if (!Issue(rec, $"position {rec.A} {(duel.DefensePosition[posSide, rec.A] ? "attack" : "defense")}")) goto done;
                    continue;
                }
                case 0x53 when inEffect: continue; // Battle Phase marker after 32
                case 0x54: inEffect = false; if (!Issue(rec, "battle end")) goto done; continue;
                case 0x55:
                    inEffect = false;
                    if (duel.Phase == DuelPhase.Battle && !Issue(rec, "battle end")) goto done;
                    if (!Issue(rec, "turn end")) goto done;
                    inEffect = true; // End Phase effects (a timed Spell destroyed after its last turn: 08B notice + 079) follow
                    if (duel.Phase == DuelPhase.End && !Issue(rec, "turn end", settle: false)) goto done; // second call advances the turn
                    continue;
                // Results: never fed in, only compared.
                case 0x03 when rec.A == 0 && rec.B == 0 && rec.C == 0:
                    expected.Add((rec, [rec.Raw, 0, 0, 0])); continue;
                case 0x61 when rec.C == 0 && rec.A == 1 && rec.B == 1:
                    expected.Add((rec, [rec.Raw, 1, 1, 0])); continue;
                case 0x42 or 0x43 when rec.A > 0 && rec.B == 0 && rec.C is 0 or 1:
                case 0x3C when rec.A < 5 && rec.B < 2 && rec.C == 0:
                case 0x7C when rec.A < 5 && rec.B == 0 && rec.C == 1:
                    expected.Add((rec, [rec.Raw, rec.A, rec.B, rec.C])); continue;
                default:
                    string key = $"0x{op:X2}";
                    if (inEffect && op == 0x72 && Environment.GetEnvironmentVariable("YDR_TRACE") == "1") Console.Error.WriteLine($"   native effect #{rec.Index}: {(byId.TryGetValue(rec.A, out var en) ? en.Name : rec.A.ToString())}");
                    if (inEffect) { skippedInEffects[key] = skippedInEffects.GetValueOrDefault(key) + 1; continue; }
                    unmapped[key] = unmapped.GetValueOrDefault(key) + 1;
                    stop = $"Opcode {rec} is not mapped yet. [engine side {duel.ActivePlayer} hand {string.Join(",", duel.Hand.Select(c => c.Id))}] " + (rec.A > 0 && byId.TryGetValue(rec.A, out var named) ? $" (argument 1 is {named.Name})" : "");
                    goto done;
            }
        }
    done:
        if (divergence is null && stop is null && cursor >= r.Count && !Settle(r.Count)) { }
        else if (divergence is null && stop is not null) Settle(Math.Min(cursor, r.Count), partial: true); // compare only the prefix both sides reached
        YdrReplayStatus status = divergence is not null ? YdrReplayStatus.Mismatch
            : stop is not null || cursor < r.Count ? YdrReplayStatus.Inconclusive : YdrReplayStatus.Match;
        if (divergence is null && stop is null && cursor < r.Count) stop = $"Stopped at the requested limit of {maxRecords} records.";
        return Finish(status);
    }

    private static string Fmt(ushort[] w) => $"{w[0]:X4}({w[1]},{w[2]},{w[3]})";

    /// <summary>Console line for a hand placement. Returns false with <paramref name="why"/> set when the replay and the
    /// engine disagree about the card in hand, or with it null when the record is outside the mapped scope.</summary>
    private static bool Placement(YdrRecord rec, Duel duel, int first, out string line, out string? why, bool activation = false)
    {
        line = ""; why = null;
        int index = rec.B & 0xFF, native = rec.B >> 8;
        bool monster = rec.Op == 0xCE;
        // The card identity is checked first, so even a placement outside the mapped scope verifies the opening order.
        if ((rec.Side ^ first) != duel.ActivePlayer) { why = $"placement by native side {rec.Side} during native side {duel.ActivePlayer ^ first}'s turn"; return false; }
        if (index >= duel.Hand.Count) { why = $"hand index {index} but the engine hand has {duel.Hand.Count} cards"; return false; }
        if (duel.Hand[index].Id != rec.A)
        { why = $"hand[{index}] is resource {duel.Hand[index].Id} in the engine, replay places {rec.A}; engine hand [{string.Join(",", duel.Hand.Select(c => c.Id))}]"; return false; }
        if (activation) return true;
        if (monster ? !(native < 5 && rec.C is 1 or 0x100) : !(native is >= 5 and < 10 && rec.C == 0)) return false;
        line = monster ? $"{(rec.C == 1 ? "summon" : "set")} {index} {native}" : $"set {index}"; // the engine picks the Spell/Trap zone; the recorded zone is compared as part of the row
        return true;
    }

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        string? replay = null, dat = null, json = null; int max = int.MaxValue;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--dat" && i + 1 < args.Length) dat = args[++i];
            else if (args[i] == "--json" && i + 1 < args.Length) json = args[++i];
            else if (args[i] == "--max-records" && i + 1 < args.Length)
            { if (!int.TryParse(args[++i], out max) || max < 0) { error.WriteLine("--max-records expects a non-negative integer"); return 2; } }
            else if (replay is null && !args[i].StartsWith("--")) replay = args[i];
            else { error.WriteLine($"Unknown or incomplete option: {args[i]}"); return 2; }
        }
        if (replay is null || dat is null)
        { error.WriteLine("Usage: ydr-replay replay.ydr --dat data.dat [--json report.json] [--max-records N]"); return 2; }
        try
        {
            var file = YdrFile.Read(replay);
            using var archive = new Archive(dat);
            var catalog = Catalog.Load(archive).ToArray();
            var report = Run(file, catalog, max);
            string text = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } });
            if (json is not null) File.WriteAllText(json, text);
            output.WriteLine($"{report.Status}: records {report.NextRecord}/{report.RecordCount}, decisions {report.Decisions}, rows compared {report.ComparedRows}, records skipped inside effect/battle blocks {report.SkippedInEffects.Values.Sum()}, questions answered from the replay {report.AnsweredDecisions + report.AnsweredSelections}, decisions inferred {report.InferredDecisions}" +
                (report.FirstDivergence is { } d ? $"; first divergence #{d.Record} {d.Kind}: expected {d.Expected}, got {d.Actual}" : "") +
                (report.StopReason is { } s ? $"; stop: {s}" : ""));
            return report.Status switch { YdrReplayStatus.Match => 0, YdrReplayStatus.Mismatch => 1, _ => 3 };
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { error.WriteLine("Invalid replay or catalogue: " + ex.Message); return 2; }
    }
}

/// <summary>Random source that returns the results a replay recorded, and the engine's own stream otherwise.</summary>
internal sealed class ScriptedRandom(int seed) : Random(seed)
{
    public Func<int, int?>? Provider { get; set; }
    public Func<int?>? SeedProvider { get; set; }
    // Random.Shuffle swaps element 0 with Next(0, n) first, so scripting that call fixes the first pick.
    public override int Next(int minValue, int maxValue) => minValue == 0 && maxValue > 1 && Provider?.Invoke(maxValue) is { } scripted ? scripted : base.Next(minValue, maxValue);
    public override int Next(int maxValue) => maxValue == 0x8000 && SeedProvider?.Invoke() is { } seed ? seed : maxValue > 0 && Provider?.Invoke(maxValue) is { } scripted ? scripted : base.Next(maxValue);
}
