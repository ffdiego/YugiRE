using System.Text.Json;
using System.Text.Json.Serialization;

namespace Joey.Core;

/// <summary>A physical card: its per-duel occurrence and resource ID (0 occurrence: unregistered card object).</summary>
public sealed record SnapshotCard(long Occurrence, ushort Id);

public sealed record SnapshotMonster(SnapshotCard Card, bool FaceDown, bool Defense, bool WasFlipped, int SummonTurn,
    int Attack, int DefenseValue);

public sealed record SnapshotSpellTrap(SnapshotCard Card, bool FaceDown);

public sealed record SnapshotSide(int Life, IReadOnlyList<SnapshotCard> Hand, IReadOnlyList<SnapshotCard> Deck,
    IReadOnlyList<SnapshotCard> Graveyard, IReadOnlyList<SnapshotCard> Banished, IReadOnlyList<SnapshotCard> FusionDeck,
    IReadOnlyList<SnapshotMonster?> Monsters, IReadOnlyList<SnapshotSpellTrap?> SpellTraps, SnapshotSpellTrap? FieldSpell);

public sealed record SnapshotEquipment(SnapshotCard Card, int Owner, int SourceZone, int TargetPlayer, int TargetZone,
    SnapshotCard Target, bool LinkOnly, int Turn, int StandbyPhases);

public enum SnapshotPromptKind { EffectDecision, CardChoice, CardSelection, FusionSummon, EndTurnDiscard }

/// <summary>A question the duel is waiting on, and the side that must answer it.</summary>
public sealed record SnapshotPrompt(SnapshotPromptKind Kind, int Owner, long? Id = null, string? Detail = null);

/// <summary>
/// The whole observable duel state, as the online server sends it (O01). It is built from the public state of
/// <see cref="Duel"/> and is not a save format: rebuilding a duel from it is a later slice (O05).
/// Nothing is hidden yet: <see cref="ProjectFor"/> returns the full state to either side.
/// </summary>
public sealed record DuelSnapshot(int Turn, DuelPhase Phase, int ActivePlayer, bool MainPhase2,
    int? Winner, bool IsDraw, int? ExodiaWinner, int? DestinyBoardWinner,
    IReadOnlyList<SnapshotSide> Sides, IReadOnlyList<SnapshotEquipment> Equipment, IReadOnlyList<SnapshotPrompt> Prompts)
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public static DuelSnapshot Capture(Duel duel)
    {
        SnapshotCard Ref(Card card) => new(duel.OccurrenceOf(card) ?? 0, card.Id);
        IReadOnlyList<SnapshotCard> Refs(IEnumerable<Card> cards) => [.. cards.Select(Ref)];

        SnapshotSide Side(int p) => new(
            duel.Life[p],
            Refs(duel.HandFor(p)),
            Refs(duel.DeckSnapshot(p)),
            Refs(duel.Graveyard(p)),
            Refs(duel.Banished(p)),
            Refs(duel.FusionDeck(p)),
            [.. Enumerable.Range(0, 5).Select(z => duel.Monsters[p, z] is { } m
                ? new SnapshotMonster(Ref(m), duel.MonsterFaceDown[p, z], duel.DefensePosition[p, z],
                    duel.MonsterWasFlipped[p, z], duel.MonsterSummonTurn[p, z], duel.AttackValue(p, z), duel.DefenseValue(p, z))
                : null)],
            [.. Enumerable.Range(0, 5).Select(z => duel.Spells[p, z] is { } s
                ? new SnapshotSpellTrap(Ref(s), duel.SpellFaceDown[p, z]) : null)],
            duel.FieldSpells[p] is { } f ? new SnapshotSpellTrap(Ref(f), duel.FieldSpellFaceDown[p]) : null);

        var equipment = duel.EquipmentCards.Select(e => new SnapshotEquipment(Ref(e.Card), e.Owner, e.SourceZone,
            e.TargetPlayer, e.TargetZone, Ref(e.TargetCard), e.LinkOnly, e.Turn, e.StandbyPhases)).ToArray();

        return new(duel.Turn, duel.Phase, duel.ActivePlayer, duel.IsMainPhase2,
            duel.Winner, duel.IsDraw, duel.ExodiaWinner, duel.DestinyBoardWinner,
            [Side(0), Side(1)], equipment, PromptsOf(duel));
    }

    /// <summary>Every question the duel waits on, in a fixed order.</summary>
    public static IReadOnlyList<SnapshotPrompt> PromptsOf(Duel duel)
    {
        var prompts = new List<SnapshotPrompt>();
        if (duel.InspectActions.PendingDecision is { } decision)
            prompts.Add(new(SnapshotPromptKind.EffectDecision, decision.Owner, decision.Id, decision.Kind.ToString()));
        if (duel.PendingCardChoice is { } choice)
            prompts.Add(new(SnapshotPromptKind.CardChoice, choice.Owner, choice.Id));
        if (duel.PendingCardSelection is { } selection)
            prompts.Add(new(SnapshotPromptKind.CardSelection, selection.Owner, null, selection.Source.ToString()));
        if (duel.PendingFusionSummon is { } fusion)
            prompts.Add(new(SnapshotPromptKind.FusionSummon, fusion.Owner));
        if (duel.PendingEndDiscards > 0)
            prompts.Add(new(SnapshotPromptKind.EndTurnDiscard, duel.ActivePlayer, null, duel.PendingEndDiscards.ToString()));
        return prompts;
    }

    /// <summary>The state the given side may see. Nothing is hidden yet (maintainer, 04/12/2026).</summary>
    public DuelSnapshot ProjectFor(int side) => side is 0 or 1 ? this : throw new ArgumentOutOfRangeException(nameof(side));

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static DuelSnapshot FromJson(string json) =>
        JsonSerializer.Deserialize<DuelSnapshot>(json, JsonOptions) ?? throw new InvalidDataException("Empty snapshot");
}
