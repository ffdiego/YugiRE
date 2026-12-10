namespace Joey.Core;

public sealed record QueuedRitualMaterial(CardTarget Target, int Index, int Level);

public sealed record QueuedRitualSelection(CardTarget Monster, int RemainingLevel,
    int? Destination, IReadOnlyList<QueuedRitualMaterial> Choices);

public sealed partial class Duel
{
    /// <summary>Admits an explicit Ritual choice from the active player's hand and field.</summary>
    public bool TryQueueRitualSummon(CardTarget spell, CardTarget monster, int slot,
        IReadOnlyList<CardTarget> materials, bool defense, out string message,
        ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose a matching Ritual monster, eligible tributes and a usable destination.";
        if (primitiveActionQueue is not { IsBusy: false } queue || ActionsBlocked || materials is null)
            return false;
        var prepare = new PrepareRitualSummonCommand(spell.Side, spell, monster, slot, defense,
            Array.AsReadOnly(materials.ToArray()));
        if (!CanPrepareRitualSummon(prepare)) return false;
        queue.Enqueue(prepare, origin);
        message = "Ritual Summon admitted.";
        return true;
    }

    /// <summary>Admits the native Ritual order: tributes are picked one at a time after the spell is spent.</summary>
    private bool TryQueueBeginRitualSummon(CardTarget spell, out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose a Ritual spell whose monster and tributes are available.";
        if (primitiveActionQueue is not { IsBusy: false } queue || ActionsBlocked ||
            !CanStartRitualSelection(spell) || !TryReadRitualSelectionSource(spell, null, out _, out var monster))
            return false;
        queue.Enqueue(new BeginRitualSummonCommand(spell.Side, spell, monster), origin);
        message = "Ritual Summon admitted.";
        return true;
    }

    /// <summary>
    /// 005995E0 → 00599140: the cards the player may offer now. A card is legal when it matches the stars left
    /// without a superfluous monster (level ≥ left and level &lt; smallest offered + left), or when the stars left
    /// after it can still be matched by the other cards (00599570). Without a free Monster Zone the hand is refused
    /// until a field monster frees one. The Ritual monster itself is never offered.
    /// </summary>
    internal IReadOnlyList<QueuedRitualMaterial> RitualPickChoices(CardTarget monster, int remaining, int smallest)
    {
        var materials = GetRitualMaterials().Where(item => item.Target != monster).ToArray();
        bool freeZone = FirstFreeMonsterZone() >= 0;
        return materials.Where(item => (freeZone || item.Target.Zone == DuelZone.Monster) &&
                RitualPickLegal(item.Level, remaining, smallest,
                    materials.Where(other => other != item).Select(other => other.Level).ToArray()))
            .ToArray();
    }

    /// <summary>The "smallest level offered" before any offer (00599850 and 005999D0 store 0xFF).</summary>
    internal const int RitualNoOffer = 0xFF;

    internal static bool RitualPickLegal(int level, int remaining, int smallest, int[] others) =>
        level >= remaining ? level < smallest + remaining
            : RitualCanComplete(others, others.Length - 1, remaining - level, Math.Min(smallest, level));

    /// <summary>00599570: some of levels[0..index] reach target without a superfluous card.</summary>
    internal static bool RitualCanComplete(int[] levels, int index, int target, int smallest)
    {
        for (int i = index; i >= 0; i--)
        {
            int level = levels[i];
            if (level < target)
            {
                if (i != 0 && RitualCanComplete(levels, i - 1, target - level, Math.Min(smallest, level))) return true;
            }
            else if (level < target + smallest) return true;
        }
        return false;
    }

    private bool CanPrepareRitualSummon(PrepareRitualSummonCommand prepare)
    {
        var (side, spell, monster, slot, _, materials) = prepare;
        if (side != ActivePlayer || LegacyActionsBlocked || PendingEndDiscards != 0 ||
            Phase != DuelPhase.Main || slot is < 0 or >= 5 ||
            monster.Side != side ||
            monster.Zone != DuelZone.Hand || materials.Count == 0 ||
            materials.Distinct().Count() != materials.Count ||
            (FirstFreeMonsterZone() < 0 && materials[0].Zone != DuelZone.Monster) ||
            !TryGetQueuedRitualBinding(spell, out var binding) ||
            !TryResolveCardTarget(monster, out _, out var monsterCard) ||
            !monsterCard.IsMonster || monsterCard.Id != binding.MonsterId)
            return false;
        int level = 0;
        int minimum = int.MaxValue;
        bool releasesDestination = false;
        foreach (var target in materials)
        {
            if (target == monster || target.Side != side || target.Zone is not (DuelZone.Hand or DuelZone.Monster) ||
                !TryResolveCardTarget(target, out int index, out var card) || !card.IsMonster || card.Level == 0)
                return false;
            level += card.Level;
            minimum = Math.Min(minimum, card.Level);
            releasesDestination |= target.Zone == DuelZone.Monster && index == slot;
        }

        return level >= binding.RequiredLevel && level - minimum < binding.RequiredLevel &&
            ((Monsters[side, slot] is null && !ZoneBlocked(side, slot)) || releasesDestination);
    }

    private bool TryGetQueuedRitualBinding(CardTarget spell, out RitualSearchRules.Binding binding)
    {
        binding = default;
        if (spell.Side != ActivePlayer || spell.Zone is not (DuelZone.Hand or DuelZone.SpellTrap) ||
            !TryResolveCardTarget(spell, out int index, out var card) ||
            !RitualSearchRules.TryGetBinding(card, out binding)) return false;
        return spell.Zone == DuelZone.Hand ? HandSpellZone() >= 0 :
            SpellFaceDown[spell.Side, index] && SetSpellReady(spell.Side, index) && !equipment.Any(e => e.Owner == spell.Side && e.SourceZone == index);
    }

    internal PrepareRitualSummonCommand? SuggestQueuedRitualSummon()
    {
        if (primitiveActionQueue is not { IsBusy: false } || ActionsBlocked || Phase != DuelPhase.Main)
            return null;

        int side = ActivePlayer;
        int freeSlot = FirstFreeMonsterZone();
        QueuedRitualMaterial[]? monstersInHand = null;
        QueuedRitualMaterial[]? materials = null;
        foreach (var zone in new[] { DuelZone.Hand, DuelZone.SpellTrap })
        {
            int count = zone == DuelZone.Hand ? Hand.Count : 5;
            for (int index = 0; index < count; index++)
            {
                var card = zone == DuelZone.Hand ? Hand[index] : Spells[side, index];
                if (card is null || !RitualSearchRules.IsRitualSpell(card) ||
                    !TryCaptureCardTarget(side, zone, index, out var spell) ||
                    !TryGetQueuedRitualBinding(spell, out var binding)) continue;

                monstersInHand ??= RitualMaterials(DuelZone.Hand).ToArray();
                foreach (var monster in monstersInHand.Where(material => Hand[material.Index].Id == binding.MonsterId))
                {
                    materials ??= monstersInHand.Concat(RitualMaterials(DuelZone.Monster))
                        .OrderByDescending(material => material.Level).ToArray();
                    var plan = SuggestRitualMaterials(spell, monster.Target, materials, binding.RequiredLevel, freeSlot);
                    if (plan is not null) return plan;
                }
            }
        }
        return null;
    }

    public bool CanStartRitualSelection(CardTarget spell)
    {
        if (SpecialSummonsLocked(spell.Side) || TributesForbidden(spell.Side) || !TryReadRitualSelectionSource(spell, null, out var binding, out var monster)) return false;
        return SuggestRitualMaterials(spell, monster, GetRitualMaterials(),
            binding.RequiredLevel, FirstFreeMonsterZone()) is not null;
    }

    // The board keeps its partial input locally. Evaluate exact occurrences
    // against the same cost/destination model that the CPU uses.
    public QueuedRitualSelection? GetRitualSelection(CardTarget spell, CardTarget? expectedMonster,
        IReadOnlyList<CardTarget> selected)
    {
        if (!TryReadRitualSelectionSource(spell, expectedMonster, out var binding, out var monster)) return null;
        var materials = GetRitualMaterials();
        var picks = new List<QueuedRitualMaterial>();
        foreach (var target in selected)
        {
            var material = materials.FirstOrDefault(item => item.Target == target && item.Target != monster);
            if (material is null || picks.Contains(material)) return null;
            picks.Add(material);
        }

        int freeSlot = FirstFreeMonsterZone();
        if (freeSlot < 0 && picks.Count > 0 && picks[0].Target.Zone != DuelZone.Monster)
            return null;
        int remaining = binding.RequiredLevel - picks.Sum(item => item.Level);
        if (remaining <= 0)
        {
            var paid = BuildRitualPlan(spell, monster, picks, freeSlot);
            return paid is null ? null : new(monster, 0, paid.Slot, []);
        }

        var choices = materials.Where(item => item.Target != monster && !picks.Contains(item) &&
                (freeSlot >= 0 || picks.Count > 0 || item.Target.Zone == DuelZone.Monster))
            .Where(item => SuggestRitualMaterials(spell, monster, materials, binding.RequiredLevel,
                freeSlot, [.. picks, item]) is not null)
            .ToArray();
        return choices.Length == 0 ? null : new(monster, remaining, null, Array.AsReadOnly(choices));
    }

    private bool TryReadRitualSelectionSource(CardTarget spell, CardTarget? expectedMonster,
        out RitualSearchRules.Binding binding, out CardTarget monster)
    {
        binding = default;
        monster = default;
        if (primitiveActionQueue is not { IsBusy: false } || ActionsBlocked || Phase != DuelPhase.Main ||
            !TryGetQueuedRitualBinding(spell, out binding)) return false;
        if (expectedMonster is { } preserved)
        {
            if (preserved.Side != ActivePlayer || preserved.Zone != DuelZone.Hand ||
                !TryResolveCardTarget(preserved, out _, out var card) || !card.IsMonster ||
                card.Id != binding.MonsterId) return false;
            monster = preserved;
            return true;
        }
        for (int index = 0; index < Hand.Count; index++)
            if (Hand[index].IsMonster && Hand[index].Id == binding.MonsterId &&
                TryCaptureCardTarget(ActivePlayer, DuelZone.Hand, index, out monster)) return true;
        return false;
    }

    private QueuedRitualMaterial[] GetRitualMaterials() =>
        RitualMaterials(DuelZone.Hand).Concat(RitualMaterials(DuelZone.Monster))
            .OrderByDescending(item => item.Level).ToArray();

    private IEnumerable<QueuedRitualMaterial> RitualMaterials(DuelZone zone)
    {
        int count = zone == DuelZone.Hand ? Hand.Count : 5;
        for (int index = 0; index < count; index++)
        {
            var card = zone == DuelZone.Hand ? Hand[index] : Monsters[ActivePlayer, index];
            if (card is not { IsMonster: true, Level: > 0 } ||
                !TryCaptureCardTarget(ActivePlayer, zone, index, out var target) ||
                zone == DuelZone.Monster && !TryPlanRemovalLinks(ActivePlayer, index, out _)) continue;
            yield return new(target, index, card.Level);
        }
    }

    private PrepareRitualSummonCommand? SuggestRitualMaterials(CardTarget spell, CardTarget monster,
        IReadOnlyList<QueuedRitualMaterial> materials, int requiredLevel, int freeSlot,
        QueuedRitualMaterial[]? prefix = null)
    {
        prefix ??= [];
        int paidLevel = prefix.Sum(item => item.Level);
        if (paidLevel >= requiredLevel) return BuildRitualPlan(spell, monster, prefix, freeSlot);
        int paidMinimum = prefix.Length == 0 ? int.MaxValue : prefix.Min(item => item.Level);
        // Retain one unfinished selection per subtotal and field presence.
        // Materials arrive largest first, so the one reaching the threshold
        // is the smallest and its absence proves the selection is minimal.
        var partial = new QueuedRitualMaterial[requiredLevel, 2][];
        partial[paidLevel, prefix.Any(item => item.Target.Zone == DuelZone.Monster) ? 1 : 0] = prefix;
        foreach (var material in materials)
        {
            if (material.Target == monster || prefix.Contains(material)) continue;
            bool fromField = material.Target.Zone == DuelZone.Monster;
            for (int subtotal = requiredLevel - 1; subtotal >= 0; subtotal--)
            for (int hasField = 0; hasField < 2; hasField++)
            {
                if (partial[subtotal, hasField] is not { } chosen) continue;
                int level = subtotal + material.Level;
                int nextHasField = fromField ? 1 : hasField;
                if (level < requiredLevel)
                {
                    partial[level, nextHasField] ??= [.. chosen, material];
                    continue;
                }
                if (level - Math.Min(paidMinimum, material.Level) >= requiredLevel ||
                    freeSlot < 0 && nextHasField == 0) continue;
                var plan = BuildRitualPlan(spell, monster, [.. chosen, material], freeSlot);
                if (plan is not null) return plan;
            }
        }
        return null;
    }

    private PrepareRitualSummonCommand? BuildRitualPlan(CardTarget spell, CardTarget monster,
        IReadOnlyList<QueuedRitualMaterial> cost, int slot)
    {
        if (slot < 0)
        {
            var first = cost.FirstOrDefault(item => item.Target.Zone == DuelZone.Monster);
            if (first is null) return null;
            slot = first.Index;
            cost = [first, .. cost.Where(item => item != first)];
        }
        var plan = new PrepareRitualSummonCommand(spell.Side, spell, monster, slot, false,
            Array.AsReadOnly(cost.Select(item => item.Target).ToArray()));
        return CanPrepareRitualSummon(plan) ? plan : null;
    }

    private sealed partial class PrimitiveActionExecutor
    {
        private PrepareRitualSummonCommand? ritualSummon;
        private bool ritualSpellSpent;

        private CommandResult PrepareRitualSummon(PrepareRitualSummonCommand prepare, IActionCommandSink followups)
        {
            if (ritualSummon is not null || placement is not null || finishScheduled ||
                followups is not IActionBatchSink { PendingCount: 0 } queue ||
                !duel.CanPrepareRitualSummon(prepare))
                return new(CommandOutcome.Rejected, "Ritual source, materials or destination changed.");

            var batch = new List<DuelCommand> { new SendToGraveyardCommand(prepare.Side, prepare.Spell) };
            var plans = new Dictionary<CardTarget, DuelCommand[]>();
            foreach (var material in prepare.Materials)
            {
                batch.Add(new TributeCommand(prepare.Side, material) { Cause = RemovalCause.RitualMaterial });
                if (material.Zone != DuelZone.Monster) continue;
                if (!duel.TryResolveCardTarget(material, out int slot, out _) ||
                    !duel.TryPlanRemovalLinks(prepare.Side, slot, out var links))
                    return new(CommandOutcome.Rejected, "Ritual tribute is no longer eligible.");
                plans.Add(material, links);
                batch.AddRange(links);
            }
            batch.Add(new SpecialSummonCommand(prepare.Side, prepare.Monster, prepare.Slot, FaceUpDefense: prepare.Defense));
            queue.EnqueueBatch(batch);
            foreach (var pair in plans) plannedLinks.Add(pair.Key, pair.Value);
            ritualSummon = prepare;
            ritualSpellSpent = false;
            paidTributes.Clear();
            queue.ScheduleContinuation(_ => new([new FinishRitualSummonCommand(prepare.Side)]));
            return new(CommandOutcome.Applied);
        }

        private CommandResult BeginRitualSummon(BeginRitualSummonCommand begin, IActionCommandSink followups)
        {
            if (ritualSummon is not null || placement is not null || finishScheduled ||
                followups is not IActionBatchSink { PendingCount: 0 } queue ||
                !duel.TryGetQueuedRitualBinding(begin.Spell, out var binding) ||
                !duel.TryResolveCardTarget(begin.Monster, out _, out var monsterCard) ||
                !monsterCard.IsMonster || monsterCard.Id != binding.MonsterId)
                return new(CommandOutcome.Rejected, "Ritual source or monster changed.");

            ritualSummon = new PrepareRitualSummonCommand(begin.Side, begin.Spell, begin.Monster, -1, false, []);
            ritualSpellSpent = false;
            paidTributes.Clear();
            queue.EnqueueBatch([new SendToGraveyardCommand(begin.Side, begin.Spell)]);
            queue.ScheduleContinuation(_ => NextRitualPick(binding.RequiredLevel, binding.RequiredLevel,
                RitualNoOffer));
            return new(CommandOutcome.Applied);
        }

        // 005999D0 state 0x80 → window type 9 (005995E0 pays each pick at once); state 100/99 → 005ADB10.
        private ActionContinuationStep NextRitualPick(int required, int remaining, int smallest)
        {
            var ritual = ritualSummon!;
            if (!ritualSpellSpent || !duel.TryResolveCardTarget(ritual.Monster, out _, out var monsterCard))
                return new([new FinishRitualSummonCommand(ritual.Side)]);
            if (remaining <= 0) return AskRitualPosition(monsterCard);
            var choices = duel.RitualPickChoices(ritual.Monster, remaining, smallest);
            // A cost that can no longer be completed (the board changed in between) ends without a summon.
            if (choices.Count == 0) return new([new FinishRitualSummonCommand(ritual.Side)]);
            var ask = new PendingEffectDecision(++duel.nextEffectDecisionId, ritual.Side, monsterCard,
                EffectDecisionKind.RitualTribute, 0, duel.Turn,
                Array.AsReadOnly(choices.Select(item => item.Target).ToArray()))
            {
                RitualRequiredLevel = required,
                RitualRemainingLevel = remaining
            };
            return new([], answer =>
            {
                // No cancel in the original (005995E0 reads no right click): any answer pays a choice.
                var chosen = duel.Actions.DecisionChoice ?? ask.Choices![0];
                var material = choices.First(item => item.Target == chosen);
                duel.effectDecisionHistory.Add(new(ask.Id, ritual.Side, ask.Kind, EffectDecisionAnswer.Accept,
                    duel.Turn, duel.Life[ritual.Side], duel.Life[ritual.Side]));
                var commands = new List<DuelCommand>
                    { new TributeCommand(ritual.Side, chosen) { Cause = RemovalCause.RitualMaterial } };
                if (chosen.Zone == DuelZone.Monster)
                {
                    if (!duel.TryPlanRemovalLinks(ritual.Side, material.Index, out var links))
                        return new([new FinishRitualSummonCommand(ritual.Side)]);
                    plannedLinks[chosen] = links;
                    commands.AddRange(links);
                }
                ritualSummon = ritualSummon! with { Materials = [.. ritualSummon.Materials, chosen] };
                return new(commands, _ => NextRitualPick(required, remaining - material.Level,
                    Math.Min(smallest, material.Level)));
            }, ask);
        }

        private ActionContinuationStep AskRitualPosition(Card monsterCard)
        {
            var ritual = ritualSummon!;
            var ask = new PendingEffectDecision(++duel.nextEffectDecisionId, ritual.Side, monsterCard,
                EffectDecisionKind.SummonPosition, 0, duel.Turn);
            return new([], answer =>
            {
                var chosen = answer ?? EffectDecisionAnswer.Accept;
                duel.effectDecisionHistory.Add(new(ask.Id, ritual.Side, ask.Kind, chosen, duel.Turn,
                    duel.Life[ritual.Side], duel.Life[ritual.Side]));
                int slot = duel.FirstFreeMonsterZone();
                if (slot < 0) return new([new FinishRitualSummonCommand(ritual.Side)]);
                bool defense = chosen == EffectDecisionAnswer.Decline;
                ritualSummon = ritualSummon! with { Slot = slot, Defense = defense };
                return new([new SpecialSummonCommand(ritual.Side, ritual.Monster, slot, FaceUpDefense: defense)],
                    _ => new([new FinishRitualSummonCommand(ritual.Side)]));
            }, ask);
        }

        private bool IsPaidRitualSummon(SpecialSummonCommand summon) =>
            ritualSummon is { } ritual && ritualSpellSpent && ritual.Monster == summon.Source &&
            ritual.Slot == summon.Slot && ritual.Defense == summon.FaceUpDefense && paidTributes.SetEquals(ritual.Materials);

        private CommandResult FinishRitualSummon(FinishRitualSummonCommand finish)
        {
            if (ritualSummon is not { } ritual || ritual.Side != finish.Side)
                return new(CommandOutcome.Rejected, "No matching Ritual Summon to finalize.");
            foreach (var material in ritual.Materials) plannedLinks.Remove(material);
            ritualSummon = null;
            ritualSpellSpent = false;
            paidTributes.Clear();
            return new(CommandOutcome.Applied);
        }
    }
}
