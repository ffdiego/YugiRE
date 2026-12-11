using Joey.Cards;

namespace Joey.Core;

/// <summary>Special Summon one token card (a DAT token, 0x780-0x783) to a free Monster Zone for an effect.</summary>
internal sealed record TokenSummonCommand(int Side, ushort Token, int Slot, bool Defense) : DuelCommand(Side);

/// <summary>The side cannot summon for the rest of the turn (Scapegoat 0058E670 state 0x7C sets bits
/// 0x14/0x15 of A56430[side] through 00579930).</summary>
internal sealed record LockSummonsCommand(int Side) : DuelCommand(Side);
internal sealed record LockSpellTrapsCommand(int Side) : DuelCommand(Side);

/// <summary>
/// Summon locks. Native: Scapegoat's availability (005821A0) needs bit 0x10 of A56430[side] clear,
/// which the end of a summon sets (5AD8C0/5AD905), and Special Summons allowed (00570B40); after its
/// tokens it sets the Normal (0x14) and Special (0x15, read by 00570AF0) locks until the turn ends.
/// Here one lock covers Normal Summon/Set, Flip Summon and Special Summon (the card texts say
/// "including Flip Summon and Special Summon"); whether the native Set check reads bit 0x14 is inferred.
/// </summary>
public sealed partial class Duel
{
    private readonly int[] summonLockTurn = [-1, -1];
    private readonly int[] summonedTurn = [-1, -1];

    /// <summary>The side cannot summon now: a lock this turn, or a face-up card's rule other than
    /// <paramref name="exceptSource"/>'s own (Jam Breeding Machine still summons its tokens). A face-up card's rule
    /// does not stop a monster Set (a Set is not a Summon; the jam replay Sets a monster under Jam Breeding Machine).</summary>
    internal bool SummonsLocked(int side, Card? exceptSource = null, bool forSet = false) =>
        summonLockTurn[side] == Turn || !forSet && ActiveFieldRules().Any(rule => rule.Rule == FieldRule.CannotSummon &&
            !ReferenceEquals(rule.Card, exceptSource) && rule.Affects switch
            {
                RuleScope.Controller => side == rule.Owner,
                RuleScope.Opponent => side != rule.Owner,
                _ => true,
            });

    /// <summary>The side cannot Special Summon now: every summon lock, or a face-up card's CannotSpecialSummon rule.</summary>
    internal bool SpecialSummonsLocked(int side, Card? exceptSource = null) =>
        SummonsLocked(side, exceptSource) || FieldRuleActive(FieldRule.CannotSpecialSummon, side);

    /// <summary>No monster of the side can be offered as a Tribute (a face-up card's CannotTribute rule).</summary>
    internal bool TributesForbidden(int side) => FieldRuleActive(FieldRule.CannotTribute, side);

    /// <summary>Light of Intervention: the side's monsters cannot be placed or turned face-down.</summary>
    internal bool FaceDownForbidden(int side) => FieldRuleActive(FieldRule.MonstersCannotBeFaceDown, side);

    /// <summary>The side Normal, Flip or Special Summoned a monster this turn.</summary>
    internal bool SummonedThisTurn(int side) => summonedTurn[side] == Turn;

    private void RecordSummon(int side) => summonedTurn[side] = Turn;

    /// <summary>The monster in the side's zone may be offered as a Tribute for a Tribute Summon.</summary>
    public bool CanTributeForSummon(int side, int slot) =>
        slot is >= 0 and < 5 && Monsters[side, slot] is Card card && !TributesForbidden(side) &&
        !(CardEffects.Behavior(card) is MonsterCard { CannotBeTributedForSummon: true });

    private int spellTrapLockUntilTurn = -1;

    /// <summary>Spells taken from the opponent's Graveyard for the turn (Graverobber): the card, who holds it, the turn.</summary>
    internal readonly List<(Card Card, int Borrower, int Turn)> borrowedCards = [];

    /// <summary>The borrower takes 2000 damage once the borrowed Spell has been used (Graverobber, relinquished 801-804).</summary>
    internal IEnumerable<DuelCommand> BorrowedSpellDamage(Card used)
    {
        int at = borrowedCards.FindIndex(b => ReferenceEquals(b.Card, used));
        if (at < 0) yield break;
        int borrower = borrowedCards[at].Borrower;
        borrowedCards.RemoveAt(at);
        yield return new DamageCommand(borrower, 2000);
    }

    /// <summary>At the end of the turn an unused borrowed Spell goes back to its owner's Graveyard.</summary>
    private void ReturnBorrowedSpells()
    {
        foreach (var (card, borrower, _) in borrowedCards.ToList())
        {
            int at = hands[borrower].FindIndex(held => ReferenceEquals(held, card));
            if (at >= 0)
            {
                hands[borrower].RemoveAt(at);
                graves[OwnerOr(card, 1 - borrower)].Add(card);
            }
        }
        borrowedCards.Clear();
    }

    /// <summary>Neither player can Set or activate Spell/Trap Cards (Cold Wave): from its activation until its controller's next Draw Phase.</summary>
    internal bool SpellTrapsLocked => Turn < spellTrapLockUntilTurn;

    private CommandResult LockSpellTraps(LockSpellTrapsCommand command)
    {
        spellTrapLockUntilTurn = Turn + 2; // the controller's next turn, whose Draw Phase lifts it
        return new(CommandOutcome.Applied);
    }

    // Reverse Trap: the turn in which every ATK/DEF change applies reversed (native flag 0x100000).
    private int statChangesReversedTurn = -1;

    private bool StatChangesReversed => statChangesReversedTurn == Turn;

    private CommandResult ReverseStatChanges()
    {
        statChangesReversedTurn = Turn;
        return new(CommandOutcome.Applied);
    }

    // P171 (Armored Glass, World Suppression, Mystic Probe, Metal Detector): the turn each kind of card is negated.
    private Dictionary<NegatedCardKind, int>? kindNegatedTurn;

    private CommandResult NegateCardsThisTurn(NegatedCardKind kind)
    {
        (kindNegatedTurn ??= [])[kind] = Turn;
        return new(CommandOutcome.Applied);
    }

    // Native 0058B5E0 stage 0x80: Equip Spells and monsters used as Equip Cards, Field Spells, Continuous Spells or
    // Continuous Traps.
    internal bool NegatedThisTurn(Card card) => kindNegatedTurn is { Count: > 0 } && Enum.GetValues<NegatedCardKind>().Any(kind =>
        kindNegatedTurn.TryGetValue(kind, out int turn) && turn == Turn && kind switch
        {
            NegatedCardKind.EquipCards => card.IsMonster || card.ClassCode == 22 && card.SpellSubtype == 3,
            NegatedCardKind.FieldSpells => card.ClassCode == 22 && card.SpellSubtype == 2,
            NegatedCardKind.ContinuousSpells => card.ClassCode == 22 && card.SpellSubtype == 4,
            _ => card.ClassCode == 21 && card.SpellSubtype == 4,
        });

    // Makiu: the rest of the turn plays as Main Phase 2 (the Battle Phase is no longer reachable).
    private CommandResult SkipBattlePhase(SkipBattlePhaseCommand command)
    {
        if (command.Side != ActivePlayer || Phase != DuelPhase.Main || battlePhaseEndedThisTurn)
            return new(CommandOutcome.Skipped, "Not in the side's Main Phase 1.");
        battlePhaseEndedThisTurn = true;
        return new(CommandOutcome.Applied);
    }

    // The Unhappy Maiden: the turn's Battle Phase ends at once (Main Phase 2 follows).
    private CommandResult EndBattlePhase(EndBattlePhaseCommand command, IActionCommandSink followups)
    {
        if (GameOver || Phase != DuelPhase.Battle) return new(CommandOutcome.Skipped, "Not in the Battle Phase.");
        followups.Enqueue(new ChangeBattlePhaseCommand(ActivePlayer, Turn, EnterBattle: false));
        return new(CommandOutcome.Applied);
    }

    private readonly int[] positionLockThroughTurn = [-1, -1];

    /// <summary>The side cannot change its monsters' battle positions (Mesmeric Control).</summary>
    internal bool PositionsLocked(int side) => positionLockThroughTurn[side] >= Turn;

    // Played in its owner's turn, so the opponent's next turn is the following one.
    private CommandResult LockPositions(LockPositionsCommand command)
    {
        positionLockThroughTurn[command.Side] = Turn + 1;
        return new(CommandOutcome.Applied);
    }

    private readonly int[] noBattleDamageTurn = [-1, -1];

    /// <summary>The side takes no Battle Damage this turn (Waboku): every Battle Damage it would take comes
    /// from an opposing monster.</summary>
    internal bool BattleDamagePrevented(int side) => noBattleDamageTurn[side] == Turn ||
        Enumerable.Range(0, 5).Any(slot => Spells[side, slot] is { } card && !SpellFaceDown[side, slot] &&
            !CardEffectsNegated(card, side) && Overrides(card, nameof(CardBehavior.PreventsBattleDamageToController)) &&
            TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var at) &&
            CardRegistry.For(card.Id).PreventsBattleDamageToController(ActivationContext(card, side, at)));

    private CommandResult PreventBattleDamage(PreventBattleDamageCommand command)
    {
        noBattleDamageTurn[command.Side] = Turn;
        return new(CommandOutcome.Applied);
    }

    private CommandResult AdvanceEquipStandby(AdvanceEquipStandbyCommand command)
    {
        if (!TryResolveCardTarget(command.Equip, out _, out var card) ||
            equipment.FirstOrDefault(link => ReferenceEquals(link.Card, card)) is not { } link)
            return new(CommandOutcome.Skipped, "The Equip Card is no longer linked.");
        link.StandbyPhases++;
        return new(CommandOutcome.Applied);
    }

    private CommandResult LockSummons(LockSummonsCommand command)
    {
        summonLockTurn[command.Side] = Turn;
        return new(CommandOutcome.Applied);
    }

    private IEnumerable<DuelCommand> TokenSummons(Card source, SummonTokens step)
    {
        if (Catalog.Find(step.Token) is null || SpecialSummonsLocked(step.Side, source)) yield break;
        int count = step.Count ?? 5;
        for (int slot = 0; slot < 5 && count > 0; slot++)
            if (ZoneFree(step.Side, slot))
            {
                count--;
                yield return new TokenSummonCommand(step.Side, step.Token, slot, step.Defense);
            }
    }

    private CommandResult SummonToken(TokenSummonCommand command)
    {
        if (Catalog.Find(command.Token) is not { } token)
            return new(CommandOutcome.Skipped, "Unknown token card.");
        if (command.Slot is < 0 or >= 5 || Monsters[command.Side, command.Slot] is not null || ZoneBlocked(command.Side, command.Slot))
            return new(CommandOutcome.Skipped, "The token's Monster Zone is no longer free.");
        PlaceSelectedMonster(command.Side, command.Slot, NewOccurrence(token, command.Side),
            faceDownDefense: false, faceUpDefense: command.Defense);
        return new(CommandOutcome.Applied);
    }
}
