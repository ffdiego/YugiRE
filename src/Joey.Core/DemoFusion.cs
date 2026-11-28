namespace Joey.Core;

public sealed partial class DemoDuel
{
    private readonly List<Card>[] fusionDecks = [[], []];
    private readonly List<Card>[] banished = [[], []];
    public PendingFusionSummon? PendingFusionSummon { get; private set; }

    public IReadOnlyList<Card> FusionDeck(int player) => player is 0 or 1
        ? fusionDecks[player].AsReadOnly() : throw new ArgumentOutOfRangeException(nameof(player));
    public IReadOnlyList<Card> Banished(int player) => player is 0 or 1
        ? banished[player].AsReadOnly() : throw new ArgumentOutOfRangeException(nameof(player));

    private bool IsActiveFusionGate(int owner) => owner is 0 or 1 && !FieldSpellFaceDown[owner] &&
        FieldSpells[owner] is { Id: FusionRules.FusionGate, ClassCode: 22 };

    public bool CanUseFusionGate(int owner) =>
        !ActionsBlocked && Phase == DemoPhase.Main && IsActiveFusionGate(owner) &&
        HasFusionCombination();

    internal bool HasFusionCombination() => FusionOptions(ActivePlayer).Any();

    public bool BeginFusionGate(int owner, out string message)
    {
        message = "A face-up Fusion Gate can be used during Main Phase.";
        return !ActionsBlocked && Phase == DemoPhase.Main && IsActiveFusionGate(owner) &&
            BeginFusionSummon(FieldSpells[owner]!, -1, false, out message, fieldOwner: owner);
    }

    // Opening a choice reserves no cards and applies no effect. Only the
    // typed fusion producer can commit the selection in the queued duel.
    public bool CanBeginQueuedFusionSelection(DuelZone zone, int index) =>
        primitiveActionQueue is { IsBusy: false } && !ActionsBlocked &&
        Phase == DemoPhase.Main && zone is DuelZone.Hand or DuelZone.SpellTrap &&
        TryCaptureCardTarget(ActivePlayer, zone, index, out var target) &&
        TryResolveCardTarget(target, out _, out var card) && FusionRules.Supports(card) &&
        (zone == DuelZone.Hand ? FirstFreeSpellZone() >= 0 : SpellFaceDown[ActivePlayer, index]) &&
        HasFusionCombination();

    public bool TryBeginQueuedFusionSelection(DuelZone zone, int index, out string message)
    {
        message = "Choose a supported Fusion spell in Main Phase.";
        if (!CanBeginQueuedFusionSelection(zone, index)) return false;
        bool fromSet = zone == DuelZone.SpellTrap;
        return BeginFusionSummon(fromSet ? Spells[ActivePlayer, index]! : Hand[index],
            index, fromSet, out message);
    }

    private void LoadFusionDeck(int player, IReadOnlyList<Card>? cards)
    {
        if (cards is null) return;
        if (cards.Count > FusionRules.FusionDeckLimit || cards.Any(card => !FusionRules.IsFusionMonster(card)))
            throw new ArgumentException("A Fusion Deck must contain at most 15 Fusion Monsters.", nameof(cards));
        fusionDecks[player].AddRange(cards.Select(card => NewOccurrence(card, player)));
    }

    private IEnumerable<FusionSummonOption> FusionOptions(int owner)
    {
        bool full = FirstFreeMonsterZone() < 0;
        var hand = hands[owner].Select((card, index) => new FusionMaterial(FusionMaterialZone.Hand, index, card))
            .Where(material => material.Card.IsMonster);
        var field = Enumerable.Range(0, 5)
            .Where(zone => Monsters[owner, zone] is Card card && card.IsMonster)
            .Select(zone => new FusionMaterial(FusionMaterialZone.Field, zone, Monsters[owner, zone]!));
        // If the board is full, choosing field occurrences first maximizes
        // the chance of freeing a zone without changing the material quotas.
        var candidates = (full ? field.Concat(hand) : hand.Concat(field)).ToArray();

        for (int index = 0; index < fusionDecks[owner].Count; index++)
        {
            Card result = fusionDecks[owner][index];
            if (FusionRules.Recipe(result) is not { } recipe) continue;
            var eligible = candidates.Where(material => FusionRules.MaySupply(recipe, material)).ToArray();
            if (FusionRules.Complete(recipe, eligible, [], full) is { } suggested)
                yield return new(index, result, recipe, Array.AsReadOnly(eligible), Array.AsReadOnly(suggested));
        }
    }

    private bool BeginFusionSummon(Card spell, int source, bool fromSet, out string message, int? fieldOwner = null)
    {
        var options = FusionOptions(ActivePlayer).ToArray();
        if (options.Length == 0)
        {
            message = "No Fusion Monster has matching materials and a legal destination.";
            return false;
        }
        PendingFusionSummon = new(ActivePlayer, spell, source, fromSet, Array.AsReadOnly(options), fieldOwner);
        message = $"{spell.Name}: choose a Fusion Monster and its materials.";
        return true;
    }

    public bool CancelFusionSummon(out string message)
    {
        message = "No Fusion Summon is pending.";
        if (primitiveActionQueue?.IsBusy == true) return false;
        if (PendingFusionSummon is null) return false;
        PendingFusionSummon = null;
        message = "Fusion selection canceled.";
        return true;
    }

    public bool CanCompleteFusionSelection(FusionSummonOption option, IReadOnlyList<FusionMaterial> selected) =>
        PendingFusionSummon is { } pending && pending.Options.Contains(option) &&
        selected.All(option.Materials.Contains) &&
        FusionRules.Complete(option.Recipe, option.Materials, selected, FirstFreeMonsterZone() < 0) is not null;

    internal bool ResolveFusionSummon(int deckIndex, IReadOnlyList<FusionMaterial> materials, out string message,
        bool defense = false)
    {
        message = "Choose separate occurrences that match the recipe.";
        if (primitiveActionQueue?.IsBusy == true || PendingFusionSummon is not { } pending ||
            !TryValidateFusionChoice(pending, deckIndex, materials, out var choice, out int destination, out message))
            return false;
        int owner = pending.Owner, source = pending.SourceIndex;

        // Commit only after the source, result, materials and destination are validated.
        // Finalize movement and placement before offering any material's Graveyard effect.
        deferringFieldRemovalTriggers = true;
        try
        {
            PendingFusionSummon = null;
            if (pending.FromSet) ClearSpellTrapSlot(owner, source);
            var spentHandSlots = materials.Where(material => material.Zone == FusionMaterialZone.Hand)
                .Select(material => material.Index);
            if (!pending.FromSet && pending.FieldOwner is null) spentHandSlots = spentHandSlots.Append(source);
            foreach (int index in spentHandSlots.OrderDescending())
                hands[owner].RemoveAt(index);
            if (pending.FieldOwner is null) graves[owner].Add(pending.Spell);
            foreach (var material in materials)
            {
                if (pending.FieldOwner is not null)
                {
                    banished[OwnerOr(material.Card, owner)].Add(material.Card);
                    if (material.Zone == FusionMaterialZone.Field) ClearMonsterSlot(owner, material.Index);
                }
                else if (material.Zone == FusionMaterialZone.Hand) graves[owner].Add(material.Card);
                else RemoveMonster(owner, material.Index, isFusionMaterial: true);
            }
            fusionDecks[owner].RemoveAt(deckIndex);
            PlaceSelectedMonster(owner, destination, choice.Result, false, faceUpDefense: defense,
                fusionMaterials: Array.AsReadOnly(materials.Select(m => m.Card).ToArray()));
        }
        finally { deferringFieldRemovalTriggers = false; }

        BeginNextQueuedDeckSearch();
        message = pending.FieldOwner is null ? $"Fusion Summoned {choice.Result.Name}."
            : $"Fusion Gate: Fusion Summoned {choice.Result.Name} and banished {materials.Count} materials.";
        return true;
    }

    // Shared by the legacy comparator and the queued producer. The latter
    // additionally captures numeric occurrence IDs and plans linked removals.
    private bool TryValidateFusionChoice(PendingFusionSummon pending, int deckIndex,
        IReadOnlyList<FusionMaterial> materials, out FusionSummonOption choice,
        out int destination, out string message)
    {
        choice = null!;
        destination = -1;
        message = "Choose separate occurrences that match the recipe.";
        if (GameOver || Phase != DemoPhase.Main || !ReferenceEquals(PendingFusionSummon, pending) ||
            pending.Owner != ActivePlayer ||
            pending.Options.FirstOrDefault(option => option.DeckIndex == deckIndex) is not { } selected ||
            materials.Count != selected.Recipe.Count ||
            FusionRules.Complete(selected.Recipe, [], materials, needsField: false) is null)
            return false;

        int owner = pending.Owner;
        if (deckIndex < 0 || deckIndex >= fusionDecks[owner].Count || !ReferenceEquals(fusionDecks[owner][deckIndex], selected.Result) ||
            materials.Any(material => !selected.Materials.Contains(material) ||
                !ReferenceEquals(material.Card, FusionMaterialAt(owner, material))))
        {
            message = "A selected card is no longer in its original position.";
            return false;
        }

        int source = pending.SourceIndex;
        bool sourceAvailable = pending.FieldOwner is int fieldOwner
            ? IsActiveFusionGate(fieldOwner) && ReferenceEquals(FieldSpells[fieldOwner], pending.Spell)
            : pending.FromSet
                ? SpellFaceDown[owner, source] && ReferenceEquals(Spells[owner, source], pending.Spell)
                : source < Hand.Count && ReferenceEquals(Hand[source], pending.Spell) && FirstFreeSpellZone() >= 0;
        if (!sourceAvailable)
        {
            message = "The activating Spell is no longer available.";
            return false;
        }

        var fieldSlots = materials.Where(material => material.Zone == FusionMaterialZone.Field)
            .Select(material => material.Index).ToArray();
        destination = FirstFreeMonsterZone(fieldSlots);
        if (destination < 0)
        {
            message = "Choose a material from the field to free a Monster Zone.";
            return false;
        }

        choice = selected;
        return true;
    }

    private Card? FusionMaterialAt(int owner, FusionMaterial material) => material.Zone switch
    {
        FusionMaterialZone.Hand when material.Index >= 0 && material.Index < Hand.Count => Hand[material.Index],
        FusionMaterialZone.Field when material.Index is >= 0 and < 5 => Monsters[owner, material.Index],
        _ => null
    };
}
