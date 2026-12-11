using Joey.Cards;

namespace Joey.Core;

/// <summary>Activate a card through its class (A10): pay by sending it to the Graveyard, then run its steps.</summary>
internal sealed record ActivateCardCommand(int Side, CardTarget Source) : DuelCommand(Side);

/// <summary>
/// A closed chain of two or more links shows its link numbers (native opcode 0A per
/// link from 005BA230, numbered from 1). Presentation only.
/// </summary>
public sealed record ShowChainLinksCommand(int Side, IReadOnlyList<CardTarget> Links) : DuelCommand(Side);

/// <summary>Before link <see cref="Number"/> resolves its indicator is released (opcode 0B). Presentation only.</summary>
public sealed record ReleaseChainLinkCommand(int Side, CardTarget Link, int Number) : DuelCommand(Side);

/// <summary>The given player skips the Draw Phase of their next turn.</summary>
internal sealed record SkipNextDrawPhaseCommand(int Side) : DuelCommand(Side);
internal sealed record SkipNextTurnCommand(int Side) : DuelCommand(Side);
internal sealed record SkipNextStandbyPhaseCommand(int Side) : DuelCommand(Side);
internal sealed record SkipBattlePhaseCommand(int Side) : DuelCommand(Side);
internal sealed record ReverseStatChangesCommand(int Side) : DuelCommand(Side);
internal sealed record NegateCardsThisTurnCommand(int Side, NegatedCardKind Kind) : DuelCommand(Side);
internal sealed record EndBattlePhaseCommand(int Side) : DuelCommand(Side);
internal sealed record LockPositionsCommand(int Side) : DuelCommand(Side);
internal sealed record PreventBattleDamageCommand(int Side) : DuelCommand(Side);
/// <summary>Counts one more Standby Phase on an Equip Card's link (Germ Infection, Stim-Pack).</summary>
internal sealed record AdvanceEquipStandbyCommand(int Side, CardTarget Equip) : DuelCommand(Side);
/// <summary>Closes a draw of one or more cards: raises a single "cards drawn" event (no visible change).</summary>
internal sealed record CardsDrawnCommand(int Side, int Count) : DuelCommand(Side);
/// <summary>Roll the die of a card effect; the region is the source's S/T zone + 5 (native 0058CAF1 → 005B9170).</summary>
internal sealed record RollDieCommand(int Side, int Region, RollDie Step) : DuelCommand(Side);
/// <summary>Heads is call 0 (the first button, dlg 0x12C).</summary>
internal sealed record TossCoinCommand(int Side, int Region, int Call, CallCoinToss Step) : DuelCommand(Side);
internal sealed record TossCoinsCommand(int Side, int Region, TossCoins Step) : DuelCommand(Side);
internal sealed record ScheduleEndPhaseDestructionCommand(int Side, CardTarget Target, int TurnsLater = 0) : DuelCommand(Side);
internal sealed record BarAttackNextTurnCommand(int Side, CardTarget Target) : DuelCommand(Side);
internal sealed record AddCounterCommand(int Side, CardTarget Target) : DuelCommand(Side);
internal sealed record EndPhaseDestroyCommand(int Side, CardTarget Target, int ExpectedTurn) : DuelCommand(Side);
internal sealed record EndPhaseTokenCommand(int Side, CardTarget Source, int ExpectedTurn) : DuelCommand(Side);
internal sealed record ScheduleStandbyRevivalCommand(int Side, CardTarget Source) : DuelCommand(Side);
internal sealed record ApplyHalvedAttackCommand(int Side, CardTarget Source, CardTarget Target) : DuelCommand(Side);
internal sealed record ApplyCannotAttackCommand(int Side, CardTarget Source, CardTarget Target, ModifierLifetime Lifetime) : DuelCommand(Side);

/// <summary>
/// Before a phase change, ask the other player about their activatable Normal Traps
/// (native dlg 0xFB "Your opponent is about to end his turn.", 0x110 "Your opponent's
/// Battle Phase will soon end."); <see cref="Then"/> is the phase change itself.
/// </summary>
internal sealed record OfferPhaseTrapsCommand(int Side, DuelCommand Then) : DuelCommand(Side);

/// <summary>Turn a face-down monster face-up without its FLIP effect, in Attack Position or in place.</summary>
internal sealed record RevealFaceUpAttackCommand(int Side, CardTarget Target, bool ToAttack = true,
    bool ActivateFlip = false) : DuelCommand(Side)
{
    /// <summary>The monster must keep this position for the rest of the turn.</summary>
    public bool LocksForTurn { get; init; }
}

/// <summary>No state change: the presentation holds while the monster is shown.</summary>
internal sealed record ShowMonsterCommand(int Side, CardTarget Target) : DuelCommand(Side);

/// <summary>Turn a face-up monster face-down in its current position.</summary>
internal sealed record TurnFaceDownCommand(int Side, CardTarget Target) : DuelCommand(Side);

/// <summary>The face-up Spell/Trap stays linked to the monster like an Equip Card (no stat change).</summary>
internal sealed record LinkEquipmentCommand(int Side, CardTarget Source, CardTarget Target) : DuelCommand(Side);
/// <summary>A Graveyard or field monster card becomes an Equip Card in <see cref="Slot"/> of <see cref="DuelCommand.Side"/>
/// (EquipFromGraveyard, EquipFromField).</summary>
/// <summary>A linked Equip Card switches to another monster (Tailor of the Fickle, Collected Power).</summary>
internal sealed record MoveEquipmentCommand(int Side, CardTarget Source, CardTarget Target) : DuelCommand(Side);
internal sealed record BecomeEquipCardCommand(int Side, CardTarget Source, CardTarget Target, int Slot) : DuelCommand(Side);

public sealed partial class Duel
{
    /// <summary>A Set Trap whose effect is written as a card class.</summary>
    internal static bool HasCardActivation(Card card) =>
        card.ClassCode == 21 && CardRegistry.For(card.Id) is TrapCard ||
        card.ClassCode == 22 && CardRegistry.For(card.Id) is SpellCard;

    internal BoardView Board()
    {
        var monsters = new List<FieldMonster>();
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
            if (Monsters[side, slot] is Card monster)
                monsters.Add(Monster(side, slot, monster));
        IReadOnlyList<CardInfo>[] graveyards = [graves[0].Select(CardEffects.Info).ToArray(), graves[1].Select(CardEffects.Info).ToArray()];
        var spellTraps = SpellTrapViews();
        return new(monsters, [decks[0].Count, decks[1].Count], graveyards)
        {
            SpellTraps = spellTraps, BlockedMonsterZones = BlockedMonsterZones, LifePoints = [Life[0], Life[1]], HandCounts = [hands[0].Count, hands[1].Count],
            ActivePlayer = ActivePlayer, Turn = Turn, IsMainPhase1 = Phase == DuelPhase.Main && !battlePhaseEndedThisTurn, IsBattlePhase = Phase == DuelPhase.Battle,
            SummonedThisTurn = [SummonedThisTurn(0), SummonedThisTurn(1)], SummonsLocked = [SpecialSummonsLocked(0), SpecialSummonsLocked(1)], GraveyardBanishes = GraveyardBanishes,
            GraveyardBanishLocked = [GraveyardBanishLocked(0), GraveyardBanishLocked(1)],
            DestroyedInBattleThisTurn = [DestroyedInBattleThisTurnCount(0), DestroyedInBattleThisTurnCount(1)],
            SpellsSentByOpponentEffectThisTurn = [SpellsSentByOpponentEffectThisTurnCount(0), SpellsSentByOpponentEffectThisTurnCount(1)],
            FusionMaterialsInGraveyard = [FusionMaterialsInGraveyardCount(0), FusionMaterialsInGraveyardCount(1)],
            TributesForbidden = [TributesForbidden(0), TributesForbidden(1)],
            DeckHas = (side, filter) => decks[side].Any(card => filter(CardEffects.Info(card))),
            HandHas = (side, filter) => hands[side].Any(card => filter(CardEffects.Info(card))),
            EquipFits = (equip, monster) => EquipmentFits(equip.Side, equip.Slot, monster.Side, monster.Slot),
            Banished = [banished[0].Select(CardEffects.Info).ToArray(), banished[1].Select(CardEffects.Info).ToArray()],
            FusionDecks = [fusionDecks[0].Select(CardEffects.Info).ToArray(), fusionDecks[1].Select(CardEffects.Info).ToArray()],
        };
    }

    // The Spell/Trap Zones and Field Spell Zones of both players, as card code sees them.
    private List<FieldSpellTrap> SpellTrapViews()
    {
        var spellTraps = new List<FieldSpellTrap>();
        for (int side = 0; side < 2; side++)
        {
            for (int slot = 0; slot < 5; slot++)
                if (Spells[side, slot] is Card spell)
                    spellTraps.Add(new(side, slot, CardEffects.Info(spell), SpellFaceDown[side, slot])
                    {
                        Negated = CardEffectsNegated(spell, side),
                        EquippedTo = equipment.FirstOrDefault(e => ReferenceEquals(e.Card, spell) && e.Owner == side &&
                            e.SourceZone == slot) is { } link ? (link.TargetPlayer, link.TargetZone) : null,
                        EquippedTurn = equipment.FirstOrDefault(e => ReferenceEquals(e.Card, spell))?.Turn ?? 0,
                    });
            if (FieldSpells[side] is Card field)
                spellTraps.Add(new(side, 5, CardEffects.Info(field), FieldSpellFaceDown[side], IsFieldSpell: true)
                    { Negated = CardEffectsNegated(field, side) });
        }
        return spellTraps;
    }

    // A face-up monster that Spell Cards do not affect now (The Legendary Fisherman with Umi).
    internal bool UnaffectedBySpells(int side, int slot) =>
        Monsters[side, slot] is { } monster && !MonsterFaceDown[side, slot] &&
        CardEffects.Behavior(monster) is MonsterCard behavior && Overrides(monster, nameof(MonsterCard.UnaffectedBySpells)) &&
        behavior.UnaffectedBySpells(SpellTrapViews());

    // A face-up monster the opponent's monsters cannot attack now (The Legendary Fisherman with Umi).
    internal bool CannotBeAttacked(int side, int slot) =>
        Monsters[side, slot] is { } monster && !MonsterFaceDown[side, slot] &&
        CardEffects.Behavior(monster) is MonsterCard behavior && Overrides(monster, nameof(MonsterCard.CannotBeAttacked)) &&
        behavior.CannotBeAttacked(SpellTrapViews());

    // The monster a step acts on, for steps a Spell Card cannot apply to an unaffected monster (a Tribute is a cost).
    private static FieldMonster? AffectedMonster(EffectStep step) => step switch
    {
        Joey.Cards.Destroy s => s.Monster, ChangeStats s => s.Monster, Joey.Cards.ChangePosition s => s.Monster,
        FlipFaceUpAttack s => s.Monster, RevealFaceUp s => s.Monster, TurnFaceDown s => s.Monster,
        Joey.Cards.ReturnToHand s => s.Monster, Joey.Cards.ReturnToDeck s => s.Monster, TakeControlUntilEndOfTurn s => s.Monster,
        GiveControl s => s.Monster, Joey.Cards.DestroyAtEndOfTurn s => s.Monster, PreventAttack s => s.Target,
        HalveAttack s => s.Target, EquipSelf s => s.Monster, BarAttackNextTurn s => s.Monster,
        _ => null,
    };

    private FieldMonster Monster(int side, int slot, Card monster) =>
        new(side, slot, MonsterFaceDown[side, slot] ? CardEffects.Info(monster) : CardEffects.Info(monster) with { MonsterType = EffectiveMonsterType(side, monster) },
            MonsterFaceDown[side, slot], DefensePosition[side, slot],
            AttackValue(side, slot), DefenseValue(side, slot))
        {
            Shielded = TargetShielded(side, slot),
            UnaffectedBySpells = UnaffectedBySpells(side, slot),
            SummonedTurn = MonsterSummonTurn[side, slot],
            SummonedThisTurn = MonsterSummonTurn[side, slot] == Turn,
            Counters = Counters(monster),
            WasFlipped = MonsterWasFlipped[side, slot],
            SpecialSummoned = Modifier<SpecialSummonedModifier>(monster) is not null,
            Owner = OwnerOr(monster, side),
            IsToken = IsToken(monster),
        };

    /// <summary>Context of a monster's own effect while it is on the field (FLIP, summon).</summary>
    internal Joey.Cards.EffectContext FieldContext(Card card, int side, int slot) =>
        new(CardEffects.Info(card), side, CardZone.Field, DestroyedByBattle: false)
            { Board = Board(), SelfOnField = Monster(side, slot, card) };

    internal Joey.Cards.EffectContext ActivationContext(Card card, int owner, CardTarget? at = null) =>
        new(CardEffects.Info(card), owner, CardZone.Field, DestroyedByBattle: false)
        {
            Board = Board(), SelfInGraveyard = graves[owner].Any(paid => ReferenceEquals(paid, card)),
            SelfSpellTrap = at is { Zone: DuelZone.SpellTrap } spot && TryResolveCardTarget(spot, out int slot, out _)
                ? new(spot.Side, slot, CardEffects.Info(card), SpellFaceDown[spot.Side, slot]) : null,
            SelfOnField = at is { Zone: DuelZone.Monster } place && TryResolveCardTarget(place, out int zone, out var self)
                ? Monster(place.Side, zone, self) : null,
            PreviousLink = openChain?.PreviousLink(at) is { } previous ? openChain.WithOtherTargets(this, previous) : null,
            LinkedMonster = LinkedMonsterOf(card),
            LinkedSpellTrap = Modifier<SpellTrapLinkModifier>(card) is { } spellLink
                ? SpellTrapViews().FirstOrDefault(view => ReferenceEquals(SpellTrapCardAt(view.Side, view.IsFieldSpell ? SpellTrapTargetRules.FieldZone : view.Slot), spellLink.Target))
                : null,
            SelfFaceUpSinceTurn = FaceUpSince(card, at),
            ActivatedWhileFaceUp = at is { } again && reactivatedLinks.Contains(again),
        };

    // The turn a face-up Spell/Trap was first seen on the field (recorded the first time its context is built).
    private int FaceUpSince(Card card, CardTarget? at)
    {
        if (at is not { Zone: DuelZone.SpellTrap } spot || !TryResolveCardTarget(spot, out int slot, out _) ||
            SpellFaceDown[spot.Side, slot]) return 0;
        if (Modifier<FaceUpSinceModifier>(card) is { } known) return known.Turn;
        SetModifier(card, new FaceUpSinceModifier(Turn));
        return Turn;
    }

    // The monster an Equip Card on the field is linked to, when it is still there.
    private FieldMonster? LinkedMonsterOf(Card card)
    {
        foreach (var link in equipment)
            if (ReferenceEquals(link.Card, card))
                for (int side = 0; side < 2; side++)
                for (int slot = 0; slot < 5; slot++)
                    if (ReferenceEquals(Monsters[side, slot], link.TargetCard)) return Monster(side, slot, link.TargetCard);
        return null;
    }

    private bool CanActivateCard(CardTarget source) =>
        TryResolveCardTarget(source, out int slot, out var card) &&
        (source.Zone == DuelZone.Monster ? CanIgniteMonster(source, slot, card) :
            source.Zone == DuelZone.Hand && card.IsMonster ? CanActivateFromHand(source, card) :
            HasCardActivation(card) &&
            (card.ClassCode == 21 ? CanActivateOwnMainTrap(source, slot) : CanActivateOwnSpell(source, slot))) &&
        CardRegistry.For(card.Id).CanActivate(ActivationContext(card, source.Side, source)) &&
        FirstTargetAvailable(card, ActivationContext(card, source.Side, source));

    /// <summary>
    /// The native availability checks build the target list (the candidate callbacks): a card whose first
    /// activation-time monster choice is mandatory but has no candidate (all shielded, e.g. by Lord of D.)
    /// cannot be activated. Steps are pure, so peeking at the leading ones changes nothing.
    /// </summary>
    private bool FirstTargetAvailable(Card card, Joey.Cards.EffectContext ctx)
    {
        foreach (var step in CardRegistry.For(card.Id).OnActivate(ctx))
        {
            if (!step.AtActivation) return true;
            if (step is ChooseMonster choose) return choose.Optional || ChoiceOptions(choose, card).Count > 0;
        }
        return true;
    }

    // A face-up monster's own effect, in its controller's Main Phase: 005A0530 offers
    // the activate action (bit 8) for a face-up monster when 005A0800 allows it.
    private bool CanIgniteMonster(CardTarget source, int slot, Card card) =>
        source.Side == ActivePlayer && Phase == DuelPhase.Main && slot is >= 0 and < 5 &&
        !MonsterFaceDown[source.Side, slot] && CardRegistry.For(card.Id) is EffectMonster monster &&
        !(monster.OncePerTurn && Modifier<MonsterEffectUsedModifier>(card)?.Turn == Turn);

    // A monster whose effect is activated from the hand (Thunder Dragon: 0057F930 only asks that it is in the hand),
    // in its controller's Main Phase.
    private bool CanActivateFromHand(CardTarget source, Card card) =>
        source.Side == ActivePlayer && Phase == DuelPhase.Main && PendingEndDiscards == 0 &&
        CardRegistry.For(card.Id) is EffectMonster { ActivatesFromHand: true };

    /// <summary>Whether the active player's hand monster can activate its effect from the hand now.</summary>
    public bool CanQueueHandMonsterEffect(int index) =>
        primitiveActionQueue is { IsBusy: false } && !ActionsBlocked &&
        TryCaptureCardTarget(ActivePlayer, DuelZone.Hand, index, out var source) &&
        TryResolveCardTarget(source, out _, out var card) && card.IsMonster && CanActivateCard(source);

    /// <summary>Activate the effect of a hand monster (discarding it as the cost).</summary>
    public bool TryQueueHandMonsterEffect(int index, out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = "This monster's effect cannot be activated now.";
        return CanQueueHandMonsterEffect(index) &&
               TryCaptureCardTarget(ActivePlayer, DuelZone.Hand, index, out var source) &&
               TryQueueCardActivation(source, out message, origin);
    }

    /// <summary>CPU hint for the effect of a monster in its hand.</summary>
    internal bool CpuWantsHandMonsterEffect(int index) =>
        TryCaptureCardTarget(ActivePlayer, DuelZone.Hand, index, out var source) &&
        TryResolveCardTarget(source, out _, out var card) &&
        CardRegistry.For(card.Id).CpuWantsToActivate(ActivationContext(card, ActivePlayer, source));

    /// <summary>Whether the active player's face-up monster can start its own effect now.</summary>
    public bool CanQueueMonsterEffect(int slot) =>
        primitiveActionQueue is { IsBusy: false } && !ActionsBlocked &&
        TryCaptureCardTarget(ActivePlayer, DuelZone.Monster, slot, out var source) && CanActivateCard(source);

    /// <summary>Start the effect of the active player's face-up monster (an ignition effect).</summary>
    public bool TryQueueMonsterEffect(int slot, out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = "This monster's effect cannot be activated now.";
        return TryCaptureCardTarget(ActivePlayer, DuelZone.Monster, slot, out var source) &&
               TryQueueCardActivation(source, out message, origin);
    }

    /// <summary>CPU hint for the effect of its own face-up monster.</summary>
    internal bool CpuWantsMonsterEffect(int slot) =>
        TryCaptureCardTarget(ActivePlayer, DuelZone.Monster, slot, out var source) &&
        TryResolveCardTarget(source, out _, out var card) &&
        CardRegistry.For(card.Id).CpuWantsToActivate(ActivationContext(card, ActivePlayer, source));

    // A Normal Spell: its owner's Main Phase, from the hand (a free zone shows it) or Set.
    // A Set Quick-Play Spell only from the turn after it was Set.
    private bool CanActivateOwnSpell(CardTarget source, int slot) =>
        source.Side == ActivePlayer && Phase == DuelPhase.Main &&
        (source.Zone == DuelZone.Hand && HandSpellZone() >= 0 ||
         source.Zone == DuelZone.SpellTrap && slot is >= 0 and < 5 && SpellFaceDown[source.Side, slot] && SetSpellReady(source.Side, slot) &&
         !(Spells[source.Side, slot] is { IsQuickPlay: true } && spellSetTurn[source.Side, slot] >= Turn) ||
         source.Zone == DuelZone.SpellTrap && slot is >= 0 and < 5 && !SpellFaceDown[source.Side, slot] &&
         Spells[source.Side, slot] is { } faceUp && CardRegistry.For(faceUp.Id) is SpellCard { ActivatesAgainWhileFaceUp: true } &&
         !CardEffectsNegated(faceUp, source.Side));

    /// <summary>CPU hint of a card class (false for cards without one); an event response also weighs the event.</summary>
    internal bool CpuWantsToActivate(Card card, int owner, DuelEventView? answered = null) =>
        HasCardActivation(card) && (answered is not null && CardRegistry.For(card.Id) is IEventResponse response
            ? response.CpuWantsToRespond(ActivationContext(card, owner), answered)
            : CardRegistry.For(card.Id).CpuWantsToActivate(ActivationContext(card, owner)));

    /// <summary>CPU hint for the card at a hand index or Set zone (it knows where it is).</summary>
    internal bool CpuWantsToActivate(Card card, int owner, DuelZone zone, int index) =>
        HasCardActivation(card) && TryCaptureCardTarget(owner, zone, index, out var source) &&
        CardRegistry.For(card.Id).CpuWantsToActivate(ActivationContext(card, owner, source));

    // Links of face-up Equip Spells activated again, whose cost may remove them before they resolve.
    private readonly HashSet<CardTarget> reactivatedLinks = [];

    private bool TryQueueCardActivation(CardTarget source, out string message, ActionOrigin origin)
    {
        message = "This card cannot be activated now.";
        if (primitiveActionQueue is not { IsBusy: false } queue || ActionsBlocked || !CanActivateCard(source))
            return false;
        queue.Enqueue(new ActivateCardCommand(source.Side, source), origin);
        message = "Card activation admitted.";
        return true;
    }

    private CommandResult ActivateCard(ActivateCardCommand command, IActionCommandSink followups)
    {
        if (followups is not IActionBatchSink { PendingCount: 0 } queue)
            return new(CommandOutcome.Rejected, "Card activation requires an isolated action.");
        if (!CanActivateCard(command.Source) || !TryResolveCardTarget(command.Source, out _, out var card))
            return new(CommandOutcome.Skipped, "The card can no longer be activated.");
        // A monster's effect from the hand: discarding it is the cost, then its effect shows on the Graveyard pile and
        // resolves (not opened to a chain here; the native chain window for it was not observed).
        if (command.Source.Zone == DuelZone.Hand && card.IsMonster)
        {
            int side = command.Source.Side;
            queue.Enqueue(new DiscardCommand(side, command.Source));
            queue.ScheduleContinuation(_ => StartMonsterEffect(card, side,
                CardRegistry.For(card.Id).OnActivate(ActivationContext(card, side)).GetEnumerator()));
            return new(CommandOutcome.Applied);
        }
        // The activated card is the first chain link (005BAFD0): face-up on the field,
        // the other player and then its controller may chain, and it goes to the
        // Graveyard after it resolves.
        // A face-up Equip Spell activated again (Magical Labyrinth) may lose itself to its own cost.
        bool again = command.Source.Zone == DuelZone.SpellTrap && TryResolveCardTarget(command.Source, out int at, out _) &&
            at is >= 0 and < 5 && !SpellFaceDown[command.Source.Side, at];
        var revealed = RevealChainLink(command.Source);
        if (revealed.Outcome != CommandOutcome.Applied || revealedLink is not { } link) return revealed;
        revealedLink = null;
        if (again) reactivatedLinks.Add(link);
        if (command.Source.Zone == DuelZone.Monster) SetModifier(card, new MonsterEffectUsedModifier(Turn));
        queue.ScheduleContinuation(start => new Chain(ChainableCards,
            (linked, at) => CardRegistry.For(linked.Id).OnActivate(ActivationContext(linked, at.Side, at)), null, null)
            .Begin(this, link, card));
        return new(CommandOutcome.Applied);
    }

    // An activated Field Spell as link 1 of a chain: it has no steps of its own and stays in the Field Zone.
    internal ActionContinuationStep BeginFieldSpellChain(CardTarget field, Card card) =>
        new Chain(ChainableCards, (linked, at) => at.Zone == DuelZone.FieldSpell ? []
            : CardRegistry.For(linked.Id).OnActivate(ActivationContext(linked, at.Side, at)), null, null).Begin(this, field, card);

    /// <summary>
    /// Run a card's steps as queued commands, one visible event per command. A
    /// choice pauses the effect (the enumerator keeps its place) until it is
    /// answered; a destruction runs on its own so its linked cards follow it.
    /// <paramref name="after"/> continues once the whole effect is done.
    /// </summary>
    /// <summary>
    /// Run a monster effect that starts by itself (a trigger): when it does
    /// something, its activation is shown first (on its face-up monster, or on the
    /// Graveyard pile once it has arrived there, as Sangan and Witch do), so the
    /// queue plays the activation and then each of its events.
    /// </summary>
    internal ActionContinuationStep StartMonsterEffect(Card source, int side, IEnumerator<EffectStep> steps)
    {
        if (GameOver || !steps.MoveNext()) return new([]);
        steps = Prepend(steps.Current, steps);
        return CardEffectShown(source, side) is { } show
            ? new([show], shown => RunSteps(source, steps))
            : RunSteps(source, steps);
    }

    /// <summary>The activation of a card on the field (face-up) or in a Graveyard, if any.</summary>
    internal ShowCardEffectCommand? CardEffectShown(Card source, int side)
    {
        int slot = Enumerable.Range(0, 5).FirstOrDefault(z => ReferenceEquals(Monsters[side, z], source), -1);
        if (slot >= 0)
            return !MonsterFaceDown[side, slot] && TryCaptureCardTarget(side, DuelZone.Monster, slot, out var monster)
                ? new(side, monster) : null;
        foreach (int owner in new[] { side, 1 - side })
        {
            int index = graves[owner].FindIndex(card => ReferenceEquals(card, source));
            if (index >= 0 && TryCaptureCardTarget(owner, DuelZone.Graveyard, index, out var grave))
                return new(owner, grave);
        }
        return null;
    }

    internal ActionContinuationStep RunSteps(Card source, IEnumerator<EffectStep> steps,
        Func<ActionContinuationStep>? after = null)
    {
        var step = RunStepsCore(source, steps, after);
        if (step.Commands.Count == 0 || ControllerOf(source) is not int side) return step;
        return step with { Commands = [.. step.Commands.Select(command => command with { EffectOfSide = side })] };
    }

    // The side that controls a card on the field (or, failing that, holds it in hand or Graveyard).
    private int? ControllerOf(Card card)
    {
        for (int side = 0; side < 2; side++)
        {
            for (int slot = 0; slot < 5; slot++)
                if (ReferenceEquals(Monsters[side, slot], card) || ReferenceEquals(Spells[side, slot], card)) return side;
            if (ReferenceEquals(FieldSpells[side], card) || hands[side].Any(held => ReferenceEquals(held, card)) ||
                graves[side].Any(held => ReferenceEquals(held, card))) return side;
        }
        return null;
    }

    private ActionContinuationStep RunStepsCore(Card source, IEnumerator<EffectStep> steps,
        Func<ActionContinuationStep>? after = null)
    {
        var commands = new List<DuelCommand>();
        ActionContinuation? Resume() => resumed => RunSteps(source, steps, after);
        while (!GameOver && steps.MoveNext())
        {
            // A Spell Card's step does nothing to a monster that Spells do not affect (The Legendary Fisherman with Umi).
            if (source.ClassCode == 22 && AffectedMonster(steps.Current) is { } affected && UnaffectedBySpells(affected.Side, affected.Slot))
                continue;
            switch (steps.Current)
            {
                case ChooseFromZone fromZone:
                    // Index-based picks: earlier commands must not shift the zone first.
                    if (commands.Count > 0)
                    {
                        var pending = commands;
                        return new(pending, flushed => OpenZoneChoice(source, fromZone, steps, after) ?? RunSteps(source, steps, after));
                    }
                    if (OpenZoneChoice(source, fromZone, steps, after) is { } opened) return opened;
                    continue;
                case SpellShield shield:
                {
                    if (commands.Count > 0) return new(commands, flushed => RunSteps(source, Prepend(shield, steps), after));
                    var (shieldSide, shieldSlot) = (shield.Monster.Side, shield.Monster.Slot);
                    shield.Cancelled = Monsters[shieldSide, shieldSlot] is { } shielding && shielding.Id == shield.Monster.Card.Id &&
                        MonsterFaceDown[shieldSide, shieldSlot] && CardRegistry.For(shielding.Id).CancelsDesignatingSpells &&
                        !CardEffectsNegated(shielding, shieldSide);
                    if (shield.Cancelled && TryCaptureCardTarget(shieldSide, DuelZone.Monster, shieldSlot, out var revealed))
                        commands.Add(new RevealFaceUpAttackCommand(shieldSide, revealed, ToAttack: false, ActivateFlip: false));
                    continue;
                }
                case RedirectPreviousLink redirect:
                    openChain?.Redirect(this, source, redirect.NewTarget);
                    continue;
                case RollDie roll:
                    // The die only rolls: later steps run after it has landed (one visible change per command).
                    var dieCommand = new RollDieCommand(roll.Side, DieRegion(source), roll);
                    if (commands.Count > 0) return new(commands, flushed => new([dieCommand], Resume()));
                    return new([dieCommand], Resume());
                case RedirectAttack redirect when commands.Count > 0:
                {
                    // The new target may move first (Magic-Arm Shield takes it): aim at the same card where it ends up.
                    if (!TryCaptureCardTarget(redirect.Target.Side, DuelZone.Monster, redirect.Target.Slot, out var aimed)) continue;
                    return new(commands, flushed =>
                    {
                        if (CardOfOccurrence(aimed.Occurrence) is { } aimedCard)
                            for (int side = 0; side < 2; side++)
                            for (int zone = 0; zone < 5; zone++)
                                if (ReferenceEquals(Monsters[side, zone], aimedCard) &&
                                    TryCaptureCardTarget(side, DuelZone.Monster, zone, out var now))
                                    return new([new RedirectAttackCommand(ActivePlayer, now)], Resume());
                        return RunSteps(source, steps, after);
                    });
                }
                case PickAtRandom random:
                    random.Index = random.Count > 0 ? effectRandom.Next(random.Count) : 0;
                    continue;
                case CallCoinToss coin:
                    var call = new PendingEffectDecision(++nextEffectDecisionId, coin.Side, source,
                        EffectDecisionKind.CoinCall, 0, Turn);
                    return new(commands, flushed => new([], answer =>
                    {
                        var called = answer ?? EffectDecisionAnswer.Accept;
                        effectDecisionHistory.Add(new(call.Id, coin.Side, call.Kind, called, Turn, Life[coin.Side], Life[coin.Side]));
                        // The coin only lands: later steps run after it (one visible change per command).
                        return new([new TossCoinCommand(coin.Side, CoinRegion(source),
                            called == EffectDecisionAnswer.Accept ? 0 : 1, coin)], Resume());
                    }, call));
                case TossCoins coins:
                    var coinsCommand = new TossCoinsCommand(coins.Side, CoinRegion(source), coins);
                    if (commands.Count > 0) return new(commands, flushed => new([coinsCommand], Resume()));
                    return new([coinsCommand], Resume());
                case ChooseMonster choose:
                    var options = ChoiceOptions(choose, source);
                    if (options.Count == 0) { choose.Chosen = null; continue; }
                    return new(commands, opened => OpenCardChoice(source, choose.Chooser, options,
                        option => choose.CpuPreference(option.Monster!), choose.Optional,
                        picked => choose.Chosen = picked?.Monster, steps, after, choose.Prompt));
                case BlockFreeMonsterZones blockFree when FindOnField(source) is { } blocker:
                {
                    var zones = Enumerable.Range(0, 5).Where(z => ZoneFree(blockFree.Side, z)).Take(blockFree.Count)
                        .Select(z => (blockFree.Side, Slot: z)).ToArray();
                    if (zones.Length > 0) commands.Add(new BlockZonesCommand(blocker.Side, blocker, zones));
                    continue;
                }
                case DestroyHandMonsters destroyHand:
                {
                    // Every card of the hand is shown (075/01F), and each monster with enough ATK is destroyed right after it.
                    var captured = new List<(CardTarget Target, bool Doomed)>();
                    for (int i = 0; i < hands[destroyHand.Side].Count; i++)
                        if (TryCaptureCardTarget(destroyHand.Side, DuelZone.Hand, i, out var handTarget))
                            captured.Add((handTarget, hands[destroyHand.Side][i] is { IsMonster: true } c && CardEffects.Info(c).Attack >= destroyHand.MinAttack));
                    foreach (var (checkedTarget, isDoomed) in captured)
                    {
                        commands.Add(new RevealHandCardCommand(destroyHand.Side, checkedTarget));
                        if (isDoomed) commands.Add(new DiscardCommand(destroyHand.Side, checkedTarget));
                    }
                    continue;
                }
                case WatchDraws watch:
                {
                    int first = Turn + 1;
                    if ((first - 1) % 2 != watch.Side) first++;
                    drawWatches.Add((watch.Side, first, first + 2 * (watch.Turns - 1), watch.MinAttack));
                    continue;
                }
                case ChooseFieldMonsterType chooseType:
                    SetModifier(source, new ChosenTypeModifier(ChooseMonsterType(chooseType)));
                    continue;
                case SummonSameNameFromDeck sameName:
                {
                    int copyAt = decks[sameName.Side].Select((card, i) => (card, i)).FirstOrDefault(pair => pair.card.Id == sameName.ResourceId, (null!, -1)).Item2;
                    int freeAt = Enumerable.Range(0, 5).FirstOrDefault(z => ZoneFree(sameName.Side, z), -1);
                    sameName.Available = copyAt >= 0 && freeAt >= 0 && !SpecialSummonsLocked(sameName.Side, source);
                    sameName.Summoned = false;
                    if (sameName.ProbeOnly || !sameName.Available) continue;
                    if (commands.Count > 0) return new(commands, flushed => RunSteps(source, Prepend(sameName, steps), after));
                    if (!TryCaptureCardTarget(sameName.Side, DuelZone.Deck, copyAt, out var copyTarget)) continue;
                    sameName.Summoned = true;
                    return new([new SpecialSummonCommand(sameName.Side, copyTarget, freeAt, FaceDownDefense: sameName.FaceDownDefense) { ByCardEffect = true }], Resume());
                }
                case ChooseSpellTrap chooseSpell:
                    var spellOptions = ChoiceOptions(chooseSpell);
                    if (spellOptions.Count == 0) { chooseSpell.Chosen = null; continue; }
                    return new(commands, opened => OpenCardChoice(source, chooseSpell.Chooser, spellOptions,
                        option => chooseSpell.CpuPreference(option.SpellTrap!), chooseSpell.Optional,
                        picked => chooseSpell.Chosen = picked?.SpellTrap, steps, after, chooseSpell.Prompt));
                case Joey.Cards.SpecialSummon summon:
                    // One at a time, so each summon takes the first zone still free.
                    if (commands.Count > 0) return new(commands, flushed => RunSteps(source, Prepend(summon, steps), after));
                    int owner = summon.ToSide ?? summon.Card.Side;
                    if (SpecialSummonsLocked(owner, source)) continue;
                    int slot = Enumerable.Range(0, 5).FirstOrDefault(z => ZoneFree(owner, z), -1);
                    if (slot < 0 || !CaptureZoneCard(summon.Card, out var recruit))
                        continue;
                    if (summon.AsksPosition && TryResolveCardTarget(recruit, out _, out var placed))
                    {
                        var position = new PendingEffectDecision(++nextEffectDecisionId, owner, placed,
                            EffectDecisionKind.SummonPosition, 0, Turn) { DefenseFaceDown = summon.DefenseFaceDown };
                        return new([], answer =>
                        {
                            bool defense = answer == EffectDecisionAnswer.Decline;
                            effectDecisionHistory.Add(new(position.Id, owner, position.Kind,
                                answer ?? EffectDecisionAnswer.Accept, Turn, Life[owner], Life[owner]));
                            var chosen = summon with
                            {
                                AsksPosition = false,
                                FaceDownDefense = defense && summon.DefenseFaceDown,
                                FaceUpDefense = defense && !summon.DefenseFaceDown
                            };
                            summonCopies.AddOrUpdate(chosen, summon);
                            return RunSteps(source, Prepend(chosen, steps), after);
                        }, position);
                    }
                    return new([new SpecialSummonCommand(owner, recruit, slot, FaceDownDefense: summon.FaceDownDefense,
                        FaceUpDefense: summon.FaceUpDefense) { ByCardEffect = true }], summoned =>
                    {
                        // The summoned monster, for the steps that follow (Premature Burial links to it).
                        if (Monsters[owner, slot] is { } placedMonster &&
                            TryCaptureCardTarget(owner, DuelZone.Monster, slot, out var arrived) && arrived.Occurrence == recruit.Occurrence)
                        {
                            var view = Monster(owner, slot, placedMonster);
                            summon.Summoned = view;
                            if (summonCopies.TryGetValue(summon, out var original)) original.Summoned = view;
                        }
                        return RunSteps(source, steps, after);
                    });
                case SummonTokens tokens:
                    // The free zones are counted after the earlier commands (Multiply's Tribute) ran.
                    if (commands.Count > 0) return new(commands, flushed => RunSteps(source, Prepend(tokens, steps), after));
                    var tokenSummons = TokenSummons(source, tokens).ToList();
                    if (tokenSummons.Count > 0) return new(tokenSummons, Resume());
                    continue;
                case OfferToPayLifePoints offer:
                    if (Life[offer.Side] <= offer.Amount) { offer.Accepted = false; continue; }
                    var ask = new PendingEffectDecision(++nextEffectDecisionId, offer.Side, source,
                        EffectDecisionKind.PayLifePointsForRevival, offer.Amount, Turn);
                    return new(commands, flushed => new([], answer =>
                    {
                        offer.Accepted = answer == EffectDecisionAnswer.Accept && Life[offer.Side] > offer.Amount;
                        int before = Life[offer.Side];
                        effectDecisionHistory.Add(new(ask.Id, offer.Side, ask.Kind, answer ?? EffectDecisionAnswer.Decline,
                            Turn, before, before));
                        return RunSteps(source, steps, after);
                    }, ask));
                case Confirm confirm:
                    var question = new PendingEffectDecision(++nextEffectDecisionId, confirm.Side, source,
                        EffectDecisionKind.OptionalEffect, 0, Turn)
                    {
                        Text = confirm.Question,
                        CpuAnswer = confirm.CpuAccepts ? null : EffectDecisionAnswer.Decline,
                    };
                    return new(commands, flushed => new([], answer =>
                    {
                        confirm.Accepted = answer == EffectDecisionAnswer.Accept;
                        effectDecisionHistory.Add(new(question.Id, confirm.Side, question.Kind,
                            answer ?? EffectDecisionAnswer.Decline, Turn, Life[confirm.Side], Life[confirm.Side]));
                        return RunSteps(source, steps, after);
                    }, question));
                case ChooseOption chooseOption:
                {
                    if (chooseOption.Count <= 0) { chooseOption.Chosen = 0; continue; }
                    var optionQuestion = new PendingEffectDecision(++nextEffectDecisionId, chooseOption.Chooser, source,
                        EffectDecisionKind.ChooseOption, 0, Turn)
                    {
                        Text = chooseOption.Text,
                        OptionCount = chooseOption.Count,
                        DefaultOption = Math.Clamp(chooseOption.CpuOption, 0, chooseOption.Count - 1),
                        CancelOption = chooseOption.CancelOption is int cancel ? Math.Clamp(cancel, 0, chooseOption.Count - 1) : null,
                    };
                    return new(commands, flushed => new([], answer =>
                    {
                        chooseOption.Chosen = Actions.DecisionOption ?? optionQuestion.DefaultOption;
                        if (chooseOption.Remember) SetModifier(source, new ChosenOptionModifier(chooseOption.Chosen));
                        effectDecisionHistory.Add(new(optionQuestion.Id, chooseOption.Chooser, optionQuestion.Kind,
                            answer ?? EffectDecisionAnswer.Accept, Turn, Life[chooseOption.Chooser], Life[chooseOption.Chooser]));
                        return RunSteps(source, steps, after);
                    }, optionQuestion));
                }
                case Announce announce:
                    var notice = new PendingEffectDecision(++nextEffectDecisionId, announce.Side, source,
                        EffectDecisionKind.Notice, 0, Turn) { Text = announce.Text };
                    return new(commands, flushed => new([], _ => RunSteps(source, steps, after), notice));
                case ReviveAtNextStandby revive:
                    // Declared now; the payment and the schedule happen when the declaration resolves, after the response window
                    // (a Time Machine that returns the monster first makes it fizzle: chainlink 377-393 vs 414-416).
                    declaredRevivals.Add((revive.Side, source, revive.Cost));
                    break;
                case DiscardHand or ReturnHandToDeck or ReturnGraveyardToDeck or MillDeck or BanishTopOfDeck or BanishRandomFromHand or DiscardRandomFromHand or SetAsideRandomFromHand or DrawAndDiscard
                    or ExcavateUntilMonsters or PickUpTopCard or ReturnToDeck:
                    // Index-based plans: earlier commands must change the zones first.
                    if (commands.Count > 0) return new(commands, flushed => RunSteps(source, Prepend(steps.Current, steps), after));
                    if (PlanZoneStep(steps.Current, Resume()) is { } zoneStep) return zoneStep;
                    continue;
                case PreventAttack prevent:
                    if (TryCaptureCardTarget(prevent.Target.Side, DuelZone.Monster, prevent.Target.Slot, out var restricted) &&
                        FindOnField(source) is { Zone: DuelZone.Monster } sourceTarget)
                        commands.Add(new ApplyCannotAttackCommand(sourceTarget.Side, sourceTarget, restricted,
                            prevent.WhileSourceFaceUp ? ModifierLifetime.WhileSourceFaceUp : ModifierLifetime.WhileSourceOnField));
                    break;
                case HalveAttack halve:
                    if (TryCaptureCardTarget(halve.Target.Side, DuelZone.Monster, halve.Target.Slot, out var halved) &&
                        FindOnField(source) is { } halving)
                        commands.Add(new ApplyHalvedAttackCommand(halving.Side, halving, halved));
                    break;
                case Joey.Cards.Tribute tribute:
                    if (TributesForbidden(tribute.Monster.Side) || !TryCaptureCardTarget(tribute.Monster.Side, DuelZone.Monster, tribute.Monster.Slot, out var offered))
                        continue;
                    effectTributes.Add(offered);
                    if (commands.Count > 0) return new(commands, flushed =>
                        new([new TributeCommand(offered.Side, offered)], Resume()));
                    return new([new TributeCommand(offered.Side, offered)], Resume());
                case BanishUntilNextStandby held:
                    if (!TryCaptureCardTarget(held.Monster.Side, DuelZone.Monster, held.Monster.Slot, out var removed))
                        continue;
                    var holdCommand = new BanishUntilStandbyCommand(removed.Side, removed);
                    if (commands.Count > 0) return new(commands, flushed => new([holdCommand], Resume()));
                    return new([holdCommand], Resume());
                case Joey.Cards.Destroy destroy:
                    if (!TryCaptureCardTarget(destroy.Monster.Side, DuelZone.Monster, destroy.Monster.Slot, out var doomed))
                        continue;
                    var destroyCommand = new DestroyCommand(doomed.Side, doomed) { Banish = destroy.Banish };
                    if (commands.Count > 0) return new(commands, flushed => new([destroyCommand], Resume()));
                    return new([destroyCommand], Resume());
                case LinkSelfToSpellTrap spellLink:
                    if (FaceUpSpellTrapTarget(source) is { } spellLinkSource &&
                        TryCaptureCardTarget(spellLink.Target.Side, spellLink.Target.IsFieldSpell ? DuelZone.FieldSpell : DuelZone.SpellTrap,
                            spellLink.Target.IsFieldSpell ? 0 : spellLink.Target.Slot, out var spellLinked))
                        commands.Add(new LinkSpellTrapCommand(spellLinkSource.Side, spellLinkSource, spellLinked));
                    break;
                case EquipSelf link:
                    if (FaceUpSpellTrapTarget(source) is { } linkSource &&
                        TryCaptureCardTarget(link.Monster.Side, DuelZone.Monster, link.Monster.Slot, out var linked))
                        commands.Add(new LinkEquipmentCommand(linkSource.Side, linkSource, linked));
                    break;
                default:
                    commands.AddRange(PlanStep(steps.Current));
                    break;
            }
        }
        if (HasDeferredTriggers && !TriggersWait)
            return new(commands, finished => FlushDeferredTriggers(after));
        return new(commands, after is null ? null : finished => after());
    }

    internal static IEnumerator<EffectStep> PrependStep(EffectStep first, IEnumerator<EffectStep> rest) => Prepend(first, rest);

    private static IEnumerator<EffectStep> Prepend(EffectStep first, IEnumerator<EffectStep> rest)
    {
        yield return first;
        while (rest.MoveNext()) yield return rest.Current;
    }

    // Native dice regions: S/T zones are 5-9 (0058CAF1).
    private int DieRegion(Card card)
    {
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
            if (ReferenceEquals(Spells[side, slot], card)) return slot + 5;
        throw new InvalidOperationException("A die is rolled only by a card in a Spell & Trap zone.");
    }

    // A coin lands over the source's field zone: Monster Zones 0-4, Spell & Trap Zones 5-9.
    private int CoinRegion(Card card)
    {
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
        {
            if (ReferenceEquals(Monsters[side, slot], card)) return slot;
            if (ReferenceEquals(Spells[side, slot], card)) return slot + 5;
        }
        throw new InvalidOperationException("A coin is tossed only by a card on the field.");
    }

    // Native 005835F0 state 0x7F: result = random(2), right when it equals the call; coin bank E0 with
    // count 1, bits = (result == 0), highlight = (call == 0).
    internal CommandResult TossEffectCoin(TossCoinCommand command)
    {
        int result = effectRandom.Next(2);
        command.Step.CalledRight = result == command.Call;
        CoinTossed?.Invoke(new(command.Side, command.Region, 1, result == 0 ? 1u : 0u, command.Call == 0 ? 1 : 0));
        return new(CommandOutcome.Applied, $"Coin {(result == 0 ? "heads" : "tails")}, called {(command.Call == 0 ? "heads" : "tails")}.");
    }

    // Native 005871A0: each coin is random(2); 0 counts as heads and a non-zero result sets the coin's bit
    // (bank E1, highlight 0).
    internal CommandResult TossEffectCoins(TossCoinsCommand command)
    {
        uint bits = 0;
        int heads = 0;
        for (int coin = 0; coin < command.Step.Count; coin++)
            if (effectRandom.Next(2) == 0) heads++;
            else bits |= 1u << coin;
        command.Step.Heads = heads;
        CoinTossed?.Invoke(new(command.Side, command.Region, command.Step.Count, bits, 0));
        return new(CommandOutcome.Applied, $"{heads} of {command.Step.Count} coins heads.");
    }

    internal CommandResult RollEffectDie(RollDieCommand command)
    {
        int face = effectRandom.Next(1, 7);
        command.Step.Face = face;
        DiceRolled?.Invoke(new(command.Side, command.Region, face));
        return new(CommandOutcome.Applied, $"Die rolled {face}.");
    }

    private CardTarget? FindOnField(Card card)
    {
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
        {
            if (ReferenceEquals(Monsters[side, slot], card) && TryCaptureCardTarget(side, DuelZone.Monster, slot, out var target))
                return target;
            if (ReferenceEquals(Spells[side, slot], card) && TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var spell))
                return spell;
        }
        return null;
    }

    private IEnumerable<CardTarget> Captured(int side, DuelZone zone, IEnumerable<int> indices)
    {
        foreach (int index in indices)
            if (TryCaptureCardTarget(side, zone, index, out var target)) yield return target;
    }

    // Steps whose plan reads the current order of a Deck or hand (planned right before they run).
    private ActionContinuationStep? PlanZoneStep(EffectStep step, ActionContinuation? resume)
    {
        switch (step)
        {
            case DiscardHand discard:
                return new([.. Captured(discard.Side, DuelZone.Hand, Enumerable.Range(0, hands[discard.Side].Count))
                    .Select(target => new DiscardCommand(discard.Side, target))], resume);
            case ReturnHandToDeck handBack:
                handBack.Count = hands[handBack.Side].Count;
                return new([.. Captured(handBack.Side, DuelZone.Hand, Enumerable.Range(0, hands[handBack.Side].Count))
                    .Select(target => new ReturnToDeckCommand(handBack.Side, target))], resume);
            case ReturnGraveyardToDeck graveBack:
                return new([.. Captured(graveBack.Side, DuelZone.Graveyard, Enumerable.Range(0, graves[graveBack.Side].Count))
                    .Select(target => new PutInDeckCommand(graveBack.Side, target, false))], resume);
            case MillDeck mill:
                return new([.. Captured(mill.Side, DuelZone.Deck, Enumerable.Range(0, Math.Min(mill.Count, decks[mill.Side].Count)))
                    .Select(target => new SendToGraveyardCommand(mill.Side, target))], resume);
            case BanishTopOfDeck top:
                return new([.. Captured(top.Side, DuelZone.Deck, Enumerable.Range(0, Math.Min(top.Count, decks[top.Side].Count)))
                    .Select(target => new BanishCommand(top.Side, target))], resume);
            case BanishRandomFromHand random:
                int[] indices = Enumerable.Range(0, hands[random.Side].Count).ToArray();
                effectRandom.Shuffle(indices);
                return new([.. Captured(random.Side, DuelZone.Hand, indices.Take(random.Count))
                    .Select(target => new BanishCommand(random.Side, target))], resume);
            case DiscardRandomFromHand randomDiscard:
                int[] picks = Enumerable.Range(0, hands[randomDiscard.Side].Count).ToArray();
                effectRandom.Shuffle(picks);
                return new([.. Captured(randomDiscard.Side, DuelZone.Hand, picks.Take(randomDiscard.Count))
                    .Select(target => new DiscardCommand(randomDiscard.Side, target))], resume);
            case SetAsideRandomFromHand setAside:
            {
                int[] chosen = Enumerable.Range(0, hands[setAside.Side].Count).ToArray();
                effectRandom.Shuffle(chosen);
                // The victim's own turns: the current one counts only if it is theirs; two turns pass between theirs.
                int firstTurn = ActivePlayer == setAside.Side ? Turn : Turn + 1;
                int due = firstTurn + 2 * (setAside.ReturnOnTurn - 1);
                return new([.. Captured(setAside.Side, DuelZone.Hand, chosen.Take(1))
                    .Select(target => new SetAsideFromHandCommand(setAside.Side, target, due))], resume);
            }
            case DrawAndDiscard draw:
                var drawn = decks[draw.Side].Take(draw.Count).ToArray();
                return new([.. drawn.Select(_ => (DuelCommand)new DrawCommand(draw.Side)),
                    .. drawn.Length > 0 ? [new CardsDrawnCommand(draw.Side, drawn.Length)] : Array.Empty<DuelCommand>()], afterDraw => new(
                    [.. drawn.Where(card => draw.DiscardIf(CardEffects.Info(card)))
                        .Select(card => hands[draw.Side].FindIndex(held => ReferenceEquals(held, card)))
                        .Where(index => index >= 0)
                        .SelectMany(index => Captured(draw.Side, DuelZone.Hand, [index]))
                        .Select(target => new DiscardCommand(draw.Side, target))], resume));
            case ReturnToDeck back:
                if (Monsters[back.Monster.Side, back.Monster.Slot] is not Card monster ||
                    !TryCaptureCardTarget(back.Monster.Side, DuelZone.Monster, back.Monster.Slot, out var returning) ||
                    !TryPlanRemovalLinks(back.Monster.Side, back.Monster.Slot, out var links, toGraveyard: false))
                    return null;
                back.Owner = back.ToOpponentDeck ? 1 - back.Monster.Side : OwnerOr(monster, back.Monster.Side);
                back.ToMainDeck = !FusionRules.IsFusionMonster(monster);
                return new([new ReturnToDeckCommand(back.Monster.Side, returning) { ToOpponentDeck = back.ToOpponentDeck }, .. links], resume);
            case PickUpTopCard pickUp:
            {
                if (decks[pickUp.Side].Count == 0) return new([], resume);
                var top = decks[pickUp.Side].Peek();
                bool hasFreeZone = Enumerable.Range(0, 5).Any(z => ZoneFree(pickUp.Side, z));
                if (hasFreeZone && pickUp.SummonIf(CardEffects.Info(top)))
                {
                    pickUp.Candidate = new ZoneCard(pickUp.Side, CardZone.Deck, 0, CardEffects.Info(top));
                    return new([], resume);
                }
                return new([new DrawCommand(pickUp.Side)], resume);
            }
            case ExcavateUntilMonsters excavate:
                var commands = new List<DuelCommand>();
                var free = new Queue<int>(Enumerable.Range(0, 5).Where(z => ZoneFree(excavate.Side, z)));
                var deck = decks[excavate.Side].ToArray();
                for (int i = 0, found = 0; i < deck.Length && found < excavate.Monsters; i++)
                {
                    if (!TryCaptureCardTarget(excavate.Side, DuelZone.Deck, i, out var picked)) continue;
                    // The picking goes on until that many monsters that can be summoned were found: a monster that cannot (a high Level)
                    // is discarded and does not count (relinquished 878-923: 730, 1049, 1123 shown, two summoned).
                    if (excavate.SummonIf(CardEffects.Info(deck[i])) && free.TryDequeue(out int slot))
                    {
                        found++;
                        commands.Add(new SpecialSummonCommand(excavate.Side, picked, slot, FaceDownDefense: true));
                    }
                    else commands.Add(new SendToGraveyardCommand(excavate.Side, picked));
                }
                return new(commands, resume);
        }
        return null;
    }

    private CardTarget? SpellTrapTarget(FieldSpellTrap card) =>
        TryCaptureCardTarget(card.Side, card.IsFieldSpell ? DuelZone.FieldSpell : DuelZone.SpellTrap,
            card.IsFieldSpell ? 0 : card.Slot, out var target) ? target : null;

    private IReadOnlyList<DuelCommand> PlanStep(EffectStep step)
    {
        var plan = new CommandPlan();
        switch (step)
        {
            case Joey.Cards.Draw draw:
                plan.Draw(draw.Side, draw.Count);
                return plan.Commands;
            case GainLifePoints gain:
                plan.ChangeLifePoints(gain.Side, gain.Amount);
                return plan.Commands;
            case RedirectAttack redirect:
                return TryCaptureCardTarget(redirect.Target.Side, DuelZone.Monster, redirect.Target.Slot, out var redirected)
                    ? [new RedirectAttackCommand(ActivePlayer, redirected)] : [];
            case ReplaceAttacker replace:
                return TryCaptureCardTarget(replace.NewAttacker.Side, DuelZone.Monster, replace.NewAttacker.Slot, out var replacing)
                    ? [new ReplaceAttackerCommand(ActivePlayer, replacing)] : [];
            case NegateCurrentAttack negate:
                return [new NegateAttackCommand(ActivePlayer, negate.EndBattlePhase)];
            case Joey.Cards.Damage damage:
                plan.ChangeLifePoints(damage.Side, -damage.Amount, unlogged: damage.Unlogged);
                return plan.Commands;
            case SimultaneousDamage both:
                plan.ChangeLifePoints(both.FirstSide, -both.FirstAmount, deferDuelResult: true);
                plan.ChangeLifePoints(both.SecondSide, -both.SecondAmount, deferDuelResult: true);
                return [.. plan.Commands, new FinishJointDamageCommand(both.FirstSide)];
            case LoseLifePoints loss:
                plan.ChangeLifePoints(loss.Side, -loss.Amount, paid: true);
                return plan.Commands;
            case DestroySpellTrap destroySpell:
                return SpellTrapTarget(destroySpell.Card) is { } doomedSpell
                    ? [new DestroyCommand(destroySpell.Card.Side, doomedSpell) { Banish = destroySpell.Banish }] : [];
            case BanishFromDecks fromDecks:
                return PlanDeckBanishment(fromDecks);
            case ReturnSpellTrapToHand bounceSpell:
                return SpellTrapTarget(bounceSpell.Card) is { } bouncedSpell ? [new ReturnToHandCommand(bounceSpell.Card.Side, bouncedSpell)] : [];
            case ReturnToHand bounce:
                return TryCaptureCardTarget(bounce.Monster.Side, DuelZone.Monster, bounce.Monster.Slot, out var bounced)
                    ? [new ReturnToHandCommand(bounce.Monster.Side, bounced)] : [];
            case ShuffleFaceDownMonsters shuffleField:
                return [new ShuffleFieldCommand(shuffleField.Side)];
            case ShuffleHand shuffleHand:
                return [new ShuffleHandCommand(shuffleHand.Side)];
            case SkipNextDrawPhase skip:
                return [new SkipNextDrawPhaseCommand(skip.Side)];
            case SkipNextTurn skipTurn:
                return [new SkipNextTurnCommand(skipTurn.Side)];
            case LockSpellTrapsUntilNextDrawPhase lockSpellTraps:
                return [new LockSpellTrapsCommand(lockSpellTraps.Side)];
            case LockSummonsThisTurn lockSummons:
                return [new LockSummonsCommand(lockSummons.Side)];
            case SkipNextStandbyPhase skipStandby:
                return [new SkipNextStandbyPhaseCommand(skipStandby.Side)];
            case AllowTributeOf allow:
                return allow.Monster.Side != allow.Side &&
                    TryCaptureCardTarget(allow.Monster.Side, DuelZone.Monster, allow.Monster.Slot, out var lentMonster)
                    ? [new AllowTributeCommand(allow.Side, lentMonster)] : [];
            case SkipBattlePhase skipBattle:
                return [new SkipBattlePhaseCommand(skipBattle.Side)];
            case ReverseStatChangesThisTurn reverse:
                return [new ReverseStatChangesCommand(reverse.Side)];
            case NegateCardsThisTurn negate:
                return [new NegateCardsThisTurnCommand(negate.Side, negate.Kind)];
            case EndBattlePhase endBattle:
                return [new EndBattlePhaseCommand(endBattle.Side)];
            case LockPositionsThroughNextTurn lockPositions:
                return [new LockPositionsCommand(lockPositions.Side)];
            case PreventBattleDamageThisTurn noDamage:
                return [new PreventBattleDamageCommand(noDamage.Side)];
            case AdvanceEquipStandby advance:
                return TryCaptureCardTarget(advance.Equip.Side, DuelZone.SpellTrap, advance.Equip.Slot, out var ticking)
                    ? [new AdvanceEquipStandbyCommand(advance.Equip.Side, ticking)] : [];
            case NegateActivation negate:
                return openChain?.Negate(this, negate.Link) ?? [];
            case Joey.Cards.Discard discard:
                return PlanDiscard(discard.Card);
            case SendFromDeckToGraveyard sent:
                return sent.Card.Zone == CardZone.Deck && CaptureZoneCard(sent.Card, out var sentCard)
                    ? [new SendToGraveyardCommand(sent.Card.Side, sentCard)] : [];
            case PutInDeck putInDeck:
                return PlanPutInDeck(putInDeck);
            case ReturnHandCardToDeck back:
                return back.Card.Zone == CardZone.Hand &&
                    CaptureZoneCard(back.Card, out var handCard)
                    ? [new ReturnToDeckCommand(back.Card.Side, handCard)] : [];
            case ChangeStats stats:
                return TryCaptureCardTarget(stats.Monster.Side, DuelZone.Monster, stats.Monster.Slot, out var statTarget)
                    ? [new ApplyStatChangeCommand(stats.Monster.Side, statTarget, stats.Attack, stats.Defense, stats.UntilEndOfTurn,
                        stats.UntilEndOfOpponentNextTurn ? Turn + 1 : null)]
                    : [];
            case FlipFaceUpAttack reveal:
                return TryCaptureCardTarget(reveal.Monster.Side, DuelZone.Monster, reveal.Monster.Slot, out var hidden)
                    ? [new RevealFaceUpAttackCommand(reveal.Monster.Side, hidden, ActivateFlip: reveal.ActivateFlip)
                        { LocksForTurn = reveal.LocksForTurn }] : [];
            case RevealFaceUp inPlace:
                return TryCaptureCardTarget(inPlace.Monster.Side, DuelZone.Monster, inPlace.Monster.Slot, out var faceDown)
                    ? [new RevealFaceUpAttackCommand(inPlace.Monster.Side, faceDown, ToAttack: false, ActivateFlip: inPlace.ActivateFlip)] : [];
            case ShowMonster show:
                return TryCaptureCardTarget(show.Monster.Side, DuelZone.Monster, show.Monster.Slot, out var shown)
                    ? [new ShowMonsterCommand(show.Monster.Side, shown)] : [];
            case TurnFaceDown hide:
                return TryCaptureCardTarget(hide.Monster.Side, DuelZone.Monster, hide.Monster.Slot, out var faceUp)
                    ? [new TurnFaceDownCommand(hide.Monster.Side, faceUp)] : [];
            case Joey.Cards.ShuffleDeck shuffle:
                return [new ShuffleDeckCommand(shuffle.Side)];
            case AddToHand toHand:
                return PlanZoneCardStep(toHand.Card, banish: false);
            case AddFirstFromDeck first:
            {
                var deck = decks[first.Side].ToArray();
                int index = Array.FindIndex(deck, card => first.Filter(CardEffects.Info(card)));
                first.Added = index >= 0;
                first.Remaining = deck.Count(card => first.Filter(CardEffects.Info(card))) - (first.Added ? 1 : 0);
                return first.Added && TryCaptureCardTarget(first.Side, DuelZone.Deck, index, out var top)
                    ? [new MoveToHandCommand(first.Side, top)] : [];
            }
            case Joey.Cards.Banish banish:
                return PlanZoneCardStep(banish.Card, banish: true);
            case ReturnBanishedToGraveyard back:
                return CaptureZoneCard(back.Card, out var banishedCard) ? [new SendToGraveyardCommand(back.Card.Side, banishedCard)] : [];
            case BorrowSpell borrow:
                return CaptureZoneCard(borrow.Card, out var lent) ? [new BorrowFromGraveyardCommand(borrow.Card.Side, lent, borrow.Borrower)] : [];
            case DestroyInHandAndDeck wipe:
                return PlanHandAndDeckDestruction(wipe);
            case Joey.Cards.ChangePosition change:
                return TryCaptureCardTarget(change.Monster.Side, DuelZone.Monster, change.Monster.Slot, out var target)
                    ? [new ChangePositionByFlipCommand(change.Monster.Side, target, !change.Monster.InDefensePosition,
                        FromPositionSpell: true) { LocksForTurn = change.LocksForTurn }]
                    : [];
            case TakeControlUntilEndOfTurn control:
                return control.Monster.Side != control.Side &&
                    TryCaptureCardTarget(control.Monster.Side, DuelZone.Monster, control.Monster.Slot, out var taken)
                    ? [new TransferMonsterControlCommand(control.Side, taken, control.Side, Turn)] : [];
            case DestroyAtEndOfTurn doomed:
                return TryCaptureCardTarget(doomed.Monster.Side, DuelZone.Monster, doomed.Monster.Slot, out var marked)
                    ? [new ScheduleEndPhaseDestructionCommand(doomed.Monster.Side, marked, doomed.TurnsLater)] : [];
            case AddCounter counter:
                return TryCaptureCardTarget(counter.Monster.Side, DuelZone.Monster, counter.Monster.Slot, out var counted)
                    ? [new AddCounterCommand(counter.Monster.Side, counted)] : [];
            case BarAttackNextTurn barred:
                return TryCaptureCardTarget(barred.Monster.Side, DuelZone.Monster, barred.Monster.Slot, out var barredTarget)
                    ? [new BarAttackNextTurnCommand(barred.Monster.Side, barredTarget)] : [];
            case SetFromHand set:
                if (set.Card.Zone != CardZone.Hand || !CaptureZoneCard(set.Card, out var setSource) ||
                    !TryResolveCardTarget(setSource, out _, out var setCard)) return [];
                if (FieldSpellRules.Supports(setCard.Id))
                    return FieldSpells[set.Card.Side] is null
                        ? [new SetCommand(set.Card.Side, setSource, DuelZone.FieldSpell, 0) { ByCardEffect = true }] : [];
                int setSlot = Enumerable.Range(0, 5).FirstOrDefault(z => Spells[set.Card.Side, z] is null, -1);
                return setSlot < 0 ? [] : [new SetCommand(set.Card.Side, setSource, DuelZone.SpellTrap, setSlot) { ByCardEffect = true }];
            case EquipFromGraveyard fromGrave:
                if (fromGrave.Card.Zone != CardZone.Graveyard || !CaptureZoneCard(fromGrave.Card, out var equipSource) ||
                    !TryCaptureCardTarget(fromGrave.Monster.Side, DuelZone.Monster, fromGrave.Monster.Slot, out var equipTarget))
                    return [];
                int equipSlot = Enumerable.Range(0, 5).FirstOrDefault(z => Spells[fromGrave.Controller, z] is null, -1);
                return equipSlot < 0 ? [] : [new BecomeEquipCardCommand(fromGrave.Controller, equipSource, equipTarget, equipSlot)];
            case MoveEquipment move:
                return TryCaptureCardTarget(move.Equip.Side, DuelZone.SpellTrap, move.Equip.Slot, out var moved) &&
                    TryCaptureCardTarget(move.Monster.Side, DuelZone.Monster, move.Monster.Slot, out var movedTo)
                    ? [new MoveEquipmentCommand(move.Equip.Side, moved, movedTo)] : [];
            case EquipFromField fromField:
                if (!TryCaptureCardTarget(fromField.Card.Side, DuelZone.Monster, fromField.Card.Slot, out var fieldSource) ||
                    !TryCaptureCardTarget(fromField.Monster.Side, DuelZone.Monster, fromField.Monster.Slot, out var fieldTarget))
                    return [];
                int fieldSlot = Enumerable.Range(0, 5).FirstOrDefault(z => Spells[fromField.Controller, z] is null, -1);
                return fieldSlot < 0 ? [new DestroyCommand(fieldSource.Side, fieldSource)]
                    : [new BecomeEquipCardCommand(fromField.Controller, fieldSource, fieldTarget, fieldSlot)];
            case GiveControl give:
                return give.Monster.Side != give.Side &&
                    TryCaptureCardTarget(give.Monster.Side, DuelZone.Monster, give.Monster.Slot, out var given)
                    ? [new TransferMonsterControlCommand(give.Monster.Side, given, give.Side)] : [];
            default:
                throw new NotSupportedException($"Effect step {step.GetType().Name} is not supported yet.");
        }
    }

    // The Set Trap currently paying for an event response; SpendSetActivation accepts it.
    // Set cards activated as chain links: face-up on the field until they resolve.
    private readonly HashSet<CardTarget> chainLinks = [];

    internal bool IsRespondingCard(CardTarget target) => chainLinks.Contains(target);

    // The chain open now (one at a time); card contexts read their previous link from it.
    private Chain? openChain;

    // Spell Speed (0057E0C0): a monster's quick effect is 2, other monster effects 1.
    private static int SpeedOf(Card card) =>
        card.IsMonster ? CardRegistry.For(card.Id) is EffectMonster { QuickEffect: true } ? 2 : 1 : card.ChainSpeed;

    // Cards that answer the last chain link besides a window's own: Set Counter Traps,
    // and face-up monsters with a quick effect (Maryokutai).
    private IEnumerable<CardTarget> LinkResponders()
    {
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
        {
            if (Spells[side, slot] is { ClassCode: 21, SpellSubtype: 1 } counter && !TrapsCannotBeActivated(side) &&
                SpellFaceDown[side, slot] && spellSetTurn[side, slot] < Turn &&
                TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var set) &&
                CardRegistry.For(counter.Id).CanActivate(ActivationContext(counter, side, set)))
                yield return set;
            if (Monsters[side, slot] is { } monster && !MonsterFaceDown[side, slot] &&
                CardRegistry.For(monster.Id) is EffectMonster { QuickEffect: true } quick &&
                TryCaptureCardTarget(side, DuelZone.Monster, slot, out var faceUp) &&
                quick.CanActivate(ActivationContext(monster, side, faceUp)))
                yield return faceUp;
        }
    }

    /// <summary>
    /// The picked Set card turns face-up as a chain link; a Quick-Play Spell from the
    /// hand is placed face-up in its owner's first free zone. It is paid after it resolves.
    /// </summary>
    private CommandResult RevealChainLink(CardTarget source)
    {
        revealedLink = null;
        if (!TryResolveCardTarget(source, out int index, out _))
            return new(CommandOutcome.Skipped, "The picked card is gone.");
        if (source.Zone == DuelZone.Hand)
        {
            int slot = Enumerable.Range(0, 5).FirstOrDefault(z => Spells[source.Side, z] is null, -1);
            if (slot < 0) return new(CommandOutcome.Skipped, "No free Spell & Trap Zone.");
            CommitContinuousSpellActivation(source.Side, slot, index);
            if (!TryCaptureCardTarget(source.Side, DuelZone.SpellTrap, slot, out var placed))
                return new(CommandOutcome.Rejected, "The placed link has no occurrence.");
            chainLinks.Add(placed);
            revealedLink = placed;
            return new(CommandOutcome.Applied);
        }
        if (source.Zone == DuelZone.Monster)
        {
            // A monster's effect: the monster stays where it is as the chain link.
            chainLinks.Add(source);
            revealedLink = source;
            return new(CommandOutcome.Applied);
        }
        if (source.Zone != DuelZone.SpellTrap) return new(CommandOutcome.Skipped, "The picked card is gone.");
        SpellFaceDown[source.Side, index] = false;
        chainLinks.Add(source);
        revealedLink = source;
        return new(CommandOutcome.Applied);
    }

    // Monsters an effect offers as a Tribute (TributeCommand pays them).
    private readonly HashSet<CardTarget> effectTributes = [];

    // The field occurrence of the last revealed link (a hand card gets a new one).
    private CardTarget? revealedLink;

    private IEnumerable<CardTarget> EventResponders(DuelEventView e)
    {
        for (int side = 0; side < 2; side++)
        {
            for (int slot = 0; slot < 5; slot++)
                if (Spells[side, slot] is { ClassCode: 21 } card && !TrapsCannotBeActivated(side) && SpellFaceDown[side, slot] &&
                    spellSetTurn[side, slot] < Turn && OffersOnEvent(card, side, e) &&
                    TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var target))
                    yield return target;
            foreach (var spell in QuickSpellResponders(side, e))
                yield return spell;
        }
    }

    // Quick-Play Spells answering the event: Set from an earlier turn, or in the hand
    // of the player whose turn it is with a free zone (gate 00597A00 / 0057E220).
    private IEnumerable<CardTarget> QuickSpellResponders(int side, DuelEventView e)
    {
        for (int slot = 0; slot < 5; slot++)
            if (Spells[side, slot] is { IsQuickPlay: true } card && SpellFaceDown[side, slot] &&
                spellSetTurn[side, slot] < Turn && RespondsAsQuickSpell(card, side, e) &&
                TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var target))
                yield return target;
        if (side != ActivePlayer || !HandPlayAffordable(side) || !Enumerable.Range(0, 5).Any(z => Spells[side, z] is null)) yield break;
        for (int index = 0; index < hands[side].Count; index++)
            if (hands[side][index] is { IsQuickPlay: true } card && RespondsAsQuickSpell(card, side, e) &&
                TryCaptureCardTarget(side, DuelZone.Hand, index, out var target))
                yield return target;
    }

    private bool RespondsAsQuickSpell(Card card, int side, DuelEventView e) =>
        CardRegistry.For(card.Id) is EventResponseSpell spell && spell.RespondsTo(ActivationContext(card, side), e);

    // Event-response Traps answer their own events. A plain Normal Trap is offered
    // at events in the opponent's turn; in its owner's turn only when they attack
    // (OfferAttackerTraps). Maintainer observation of the original, 29/11/2026.
    private bool OffersOnEvent(Card card, int side, DuelEventView e) => CardRegistry.For(card.Id) switch
    {
        EventResponseTrap trap => trap.RespondsTo(ActivationContext(card, side), e),
        AttackResponseTrap => false,
        // A draw outside the Draw Phase opens the window only for cards that answer it (Appropriate). The Draw Phase draw also lets
        // the other player activate a plain Set Trap (perdi-por-cartas 164-166: Royal Decree after the opponent's draw).
        TrapCard trap => (e.Kind != DuelEventKind.CardsDrawn || e.DuringDrawPhase) && side != ActivePlayer && trap.CanActivate(ActivationContext(card, side)),
        _ => false,
    };

    // A player's Set Normal Traps (no response class) that can be activated now, and
    // their Quick-Play Spells with a card class: Set from an earlier turn, or from the
    // hand in their own turn with a free zone (gate 00597A00 / 0057E220).
    private IEnumerable<CardTarget> PlainTrapOffers(int side)
    {
        for (int slot = 0; slot < 5; slot++)
            if (Spells[side, slot] is { ClassCode: 21 } card && !TrapsCannotBeActivated(side) &&
                (SpellFaceDown[side, slot] && spellSetTurn[side, slot] < Turn || ActivatesAgain(side, slot)) &&
                CardRegistry.For(card.Id) is TrapCard trap and not (EventResponseTrap or AttackResponseTrap) &&
                TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var target) &&
                trap.CanActivate(ActivationContext(card, side, target)))
                yield return target;
        for (int slot = 0; slot < 5; slot++)
            if (Spells[side, slot] is { IsQuickPlay: true } card && SpellFaceDown[side, slot] &&
                spellSetTurn[side, slot] < Turn && IsPlainQuickSpell(card) &&
                TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var target) &&
                CardRegistry.For(card.Id).CanActivate(ActivationContext(card, side, target)))
                yield return target;
        if (side != ActivePlayer || !HandPlayAffordable(side) || !Enumerable.Range(0, 5).Any(z => Spells[side, z] is null)) yield break;
        for (int index = 0; index < hands[side].Count; index++)
            if (hands[side][index] is { IsQuickPlay: true } card && IsPlainQuickSpell(card) &&
                TryCaptureCardTarget(side, DuelZone.Hand, index, out var target) &&
                CardRegistry.For(card.Id).CanActivate(ActivationContext(card, side, target)))
                yield return target;
    }

    private static bool IsPlainQuickSpell(Card card) =>
        CardRegistry.For(card.Id) is SpellCard and not EventResponseSpell;

    internal bool HasAttackerTrapOffers(int side) => PlainTrapOffers(side).Any();

    // Cards that may chain to an activation outside an event window: Set Normal Traps.
    private IEnumerable<CardTarget> ChainableCards() => PlainTrapOffers(0).Concat(PlainTrapOffers(1));

    /// <summary>The phase change, preceded by the other player's Trap offers when they have any.</summary>
    private DuelCommand WithPhaseTrapOffers(DuelCommand change) =>
        PlainTrapOffers(1 - ActivePlayer).Any() ? new OfferPhaseTrapsCommand(1 - ActivePlayer, change) : change;

    private CommandResult OfferPhaseTraps(OfferPhaseTrapsCommand command, IActionCommandSink followups)
    {
        var prompt = new ActivationPrompt(command.Then is EndTurnCommand
            ? ActivationPromptEvent.TurnEnding : ActivationPromptEvent.BattlePhaseEnding, ActivePlayer);
        followups.ScheduleContinuation(start => AskEach(() => PlainTrapOffers(command.Side),
            (card, at) => CardRegistry.For(card.Id).OnActivate(ActivationContext(card, at.Side, at)),
            () => new([command.Then]), [], prompt));
        return new(CommandOutcome.Applied);
    }

    private IEnumerable<EffectStep> EventSteps(Card card, CardTarget at, DuelEventView e) => CardRegistry.For(card.Id) switch
    {
        IEventResponse response => response.OnEvent(ActivationContext(card, at.Side, at), e),
        CardBehavior trap => trap.OnActivate(ActivationContext(card, at.Side, at)),
    };

    /// <summary>
    /// The native "activate a card?" window after an event: each eligible Set
    /// Trap's owner is asked in turn; on yes the card is paid and its steps run.
    /// </summary>
    internal void OfferEventResponses(DuelEventView e, IActionCommandSink followups, Func<ActionContinuationStep>? after = null)
    {
        // Hypothesis: a return to the hand during a chain's resolution (Major Riot's own mass return) opens no window; the
        // native event list is cleared when the chain ends.
        if (GameOver || e.Kind == DuelEventKind.MonsterReturnedToHand && openChain is not null || !EventResponders(e).Any())
        {
            if (after is not null) followups.ScheduleContinuation(_ => after());
            return;
        }
        followups.ScheduleContinuation(start => AskEach(() => EventResponders(e),
            (card, at) => EventSteps(card, at, e), after, [], PromptFor(e), answered: e));
    }

    private static ActivationPrompt PromptFor(DuelEventView e) => new(e.Kind switch
    {
        DuelEventKind.DamageTaken => e.ByBattle ? ActivationPromptEvent.BattleDamage : ActivationPromptEvent.Damage,
        DuelEventKind.MonsterSentToGraveyard => ActivationPromptEvent.SentToGraveyard,
        DuelEventKind.MonsterSummoned => e.SpecialSummon ? ActivationPromptEvent.SpecialSummoned
            : e.FlipSummon ? ActivationPromptEvent.FlipSummoned : ActivationPromptEvent.Summoned,
        DuelEventKind.MonsterSet => ActivationPromptEvent.MonsterSet,
        DuelEventKind.CardsDrawn => ActivationPromptEvent.CardsDrawn,
        DuelEventKind.MonsterReturnedToHand => ActivationPromptEvent.ReturnedToHand,
        _ => ActivationPromptEvent.PositionChanged,
    }, e.Side);

    /// <summary>
    /// The native window asks each player once ("activate a card?") with all of
    /// that player's candidates; on yes the player picks one (the decision's
    /// choice), which is paid and starts a chain. Declining passes all of that
    /// player's candidates. <paramref name="after"/> continues once the chain has
    /// resolved, or once nobody activated anything.
    /// <paramref name="onActivate"/> sees each picked card before it is paid.
    /// </summary>
    private ActionContinuationStep AskEach(Func<IEnumerable<CardTarget>> candidates,
        Func<Card, CardTarget, IEnumerable<EffectStep>> steps, Func<ActionContinuationStep>? after, HashSet<CardTarget> asked,
        ActivationPrompt? prompt, Action<Card>? onActivate = null, DuelEventView? answered = null)
    {
        ActionContinuationStep Next() => AskEach(candidates, steps, after, asked, prompt, onActivate, answered);
        var open = GameOver ? [] : candidates().Where(target => !asked.Contains(target)).ToList();
        if (open.Count == 0) return after?.Invoke() ?? new([]);
        int side = open[0].Side;
        var choices = open.Where(target => target.Side == side && TryResolveCardTarget(target, out _, out _)).ToList();
        if (choices.Count == 0 || !TryResolveCardTarget(choices[0], out _, out var first))
        {
            asked.UnionWith(open.Where(target => target.Side == side));
            return Next();
        }
        var request = new PendingEffectDecision(++nextEffectDecisionId, side, first,
            EffectDecisionKind.ActivateCard, 0, Turn, choices.AsReadOnly(), prompt) { Event = answered };
        return new([], answer =>
        {
            if (answer != EffectDecisionAnswer.Accept || Actions.DecisionChoice is not { } next)
            {
                asked.UnionWith(choices);
                return Next();
            }
            var chain = new Chain(candidates, steps, after, onActivate) { Answered = answered };
            return chain.Activate(this, next);
        }, request);
    }

    /// <summary>
    /// A chain (005BAFD0/005BAAB0): after each new link the opponent of its
    /// controller is asked "&lt;card&gt; is activated. Chain another card?" (dlg 8; dlg 7
    /// "&lt;card&gt;'s effect is activated" for a monster), then the controller. When
    /// both decline, or at 15 links, the links resolve last first. The gate
    /// (0057EF90) tests each card against the window's pending events, so the
    /// window's own candidates may chain. The event list is cleared when the
    /// chain ends, so nobody is asked again afterwards.
    /// </summary>
    private sealed class Chain(Func<IEnumerable<CardTarget>> candidates,
        Func<Card, CardTarget, IEnumerable<EffectStep>> steps, Func<ActionContinuationStep>? after, Action<Card>? onActivate)
    {
        private const int MaxLinks = 15;
        /// <summary>The event of the window that opened the chain: its candidates may still answer it at each link.</summary>
        public DuelEventView? Answered { get; init; }
        // Remaining: what is left to resolve of a card whose leading steps ran on activation.
        private readonly List<(CardTarget Target, Card Card, IEnumerator<EffectStep>? Remaining)> links = [];
        private readonly HashSet<int> released = [];
        private readonly HashSet<int> negated = [];
        private Chain? outer;
        // The monsters each link's activation picked (what "targets 1 monster" reads).
        private readonly Dictionary<int, IReadOnlyList<FieldMonster>> targets = [];
        // Redirected links. The step after a link's activation steps was already read (and may hold the old target,
        // also inside closures), so such a link runs its card's effect again from the start: its activation steps
        // take the answers given when it was activated, the redirected pick the new monster, and are not performed again.
        private readonly HashSet<int> redirected = [];
        private readonly Dictionary<int, IReadOnlyList<EffectStep>> activationAnswers = [];

        private static IEnumerator<EffectStep> Replayed(IEnumerable<EffectStep> effect, IReadOnlyList<EffectStep> answered,
            ChooseMonster pick, FieldMonster target)
        {
            int index = 0;
            foreach (var step in effect)
            {
                if (index < answered.Count && step.AtActivation && step.GetType() == answered[index].GetType())
                {
                    foreach (var property in step.GetType().GetProperties())
                        if (property.SetMethod is { IsPublic: false } && property.GetMethod is { IsPublic: true })
                            property.SetValue(step, property.GetValue(answered[index]));
                    if (ReferenceEquals(answered[index], pick)) ((ChooseMonster)step).Chosen = target;
                    index++;
                    continue;
                }
                index = answered.Count;
                yield return step;
            }
        }

        // A link's single target pick at activation (not a cost), which a redirect may change.
        private readonly Dictionary<int, ChooseMonster> targetPicks = [];

        /// <summary>A single-target Spell link that picked exactly 1 monster: the others its own pick would accept now (00582520).</summary>
        public ChainLinkView WithOtherTargets(Duel duel, ChainLinkView link)
        {
            int index = link.Number - 1;
            // The native single-target list (00567C90, Equip Spells through 00567B00), as declared by the card classes.
            if (index < 0 || index >= links.Count || links[index].Card is not { ClassCode: 22 } spell ||
                !(spell.SpellSubtype == 3 || CardRegistry.For(spell.Id) is SpellCard { TargetsOneMonster: true }) ||
                !targetPicks.TryGetValue(index, out var pick) || pick.Chosen is not { } current) return link;
            return link with
            {
                OtherTargets = [.. duel.ChoiceOptions(pick, links[index].Card).Select(option => option.Monster!)
                    .Where(monster => !(monster.Side == current.Side && monster.Slot == current.Slot))],
            };
        }

        /// <summary>The link below <paramref name="source"/>'s own now targets <paramref name="target"/> (00589C00).</summary>
        public bool Redirect(Duel duel, Card source, FieldMonster target)
        {
            int index = links.FindIndex(link => ReferenceEquals(link.Card, source)) - 1;
            if (index < 0 || !targetPicks.TryGetValue(index, out var pick)) return false;
            var now = WithOtherTargets(duel, View(index)).OtherTargets
                .FirstOrDefault(monster => monster.Side == target.Side && monster.Slot == target.Slot && monster.Card.Id == target.Card.Id);
            if (now is null) return false;
            redirected.Add(index);
            pick.Chosen = now;
            targets[index] = [now];
            return true;
        }

        private ChainLinkView View(int index) => new(index + 1, links[index].Target.Side,
            CardEffects.Info(links[index].Card), links[index].Target.Zone == DuelZone.Monster,
            targets.GetValueOrDefault(index) ?? []);

        /// <summary>The link a card answers: below its own link, or the last one before it joins.</summary>
        public ChainLinkView? PreviousLink(CardTarget? at)
        {
            int own = at is { } spot ? links.FindIndex(link => link.Target == spot) : -1;
            int index = own >= 0 ? own - 1 : links.Count - 1;
            return index >= 0 ? View(index) : null;
        }

        /// <summary>The link does not resolve; its card is destroyed when it is on the field.</summary>
        public IReadOnlyList<DuelCommand> Negate(Duel duel, ChainLinkView link)
        {
            int index = link.Number - 1;
            if (index < 0 || index >= links.Count || !negated.Add(index)) return [];
            var target = links[index].Target;
            return target.Zone != DuelZone.Hand && duel.TryResolveCardTarget(target, out _, out _)
                ? [new DestroyCommand(target.Side, target)] : [];
        }

        public ActionContinuationStep Activate(Duel duel, CardTarget picked)
        {
            if (!duel.TryResolveCardTarget(picked, out _, out var card)) return links.Count == 0
                ? after?.Invoke() ?? new([]) : Ask(duel, opponent: true);
            onActivate?.Invoke(card);
            // Chain Energy: a Quick-Play Spell from the hand pays before it is placed (0059FD60 → 005796C0).
            return new([.. duel.HandPlayCostBefore(picked), new RevealResponseActivationCommand(picked.Side, picked)], revealed =>
            {
                var link = duel.revealedLink;
                duel.revealedLink = null;
                if (link is { } placed && duel.IsRespondingCard(placed))
                    return Link(duel, placed, card, () => Ask(duel, opponent: true));
                return links.Count == 0 ? after?.Invoke() ?? new([]) : Ask(duel, opponent: true);
            });
        }

        /// <summary>
        /// Face-up cards that trigger together become links in turn; an optional effect its
        /// player declines on activation leaves the chain. Then the chain question is asked.
        /// </summary>
        public ActionContinuationStep BeginTriggers(Duel duel,
            IReadOnlyList<(CardTarget At, Card Card, Func<IEnumerable<EffectStep>> Steps)> triggers, int next = 0)
        {
            if (next < triggers.Count)
            {
                var (at, card, effect) = triggers[next];
                return Link(duel, at, card, () => BeginTriggers(duel, triggers, next + 1), effect);
            }
            return links.Count == 0 ? Resolve(duel, -1) : Ask(duel, opponent: true);
        }

        /// <summary>Start from a card already activated as the first link (Main Phase activation).</summary>
        public ActionContinuationStep Begin(Duel duel, CardTarget link, Card card) =>
            Link(duel, link, card, () => Ask(duel, opponent: true));

        // A new link performs its leading OnActivation steps (targets, costs) now, before
        // the chain question; the rest waits for its resolution. A card without them is
        // read only when it resolves, so it sees the field as it is then.
        // A link's own steps (a card triggered twice answers two events); default: the chain's.
        private readonly List<Func<IEnumerable<EffectStep>>?> linkSteps = [];

        private ActionContinuationStep Link(Duel duel, CardTarget link, Card card, Func<ActionContinuationStep> then,
            Func<IEnumerable<EffectStep>>? own = null)
        {
            int index = links.Count;
            links.Add((link, card, null));
            linkSteps.Add(own);
            // A chain opened while another resolves (an event during its effect) hands back to it.
            if (!ReferenceEquals(duel.openChain, this)) (outer, duel.openChain) = (duel.openChain, this);
            var effect = (own?.Invoke() ?? steps(card, link)).GetEnumerator();
            if (!effect.MoveNext() || !effect.Current.AtActivation) return Used(then);
            var activation = new ActivationSteps(effect);
            return duel.RunSteps(card, activation, () =>
            {
                if (activation.Ran.OfType<Confirm>().Any(confirm => !confirm.Accepted))
                {
                    links.RemoveAt(index); // "use the effect?" declined: it never became a link
                    linkSteps.RemoveAt(index);
                    return then();
                }
                links[index] = (link, card, activation.Rest);
                targets[index] = [.. activation.Ran.OfType<ChooseMonster>().Select(pick => pick.Chosen).OfType<FieldMonster>()];
                if (activation.Ran.OfType<ChooseMonster>().ToList() is [{ IgnoresShield: false, Chosen: not null } single])
                {
                    targetPicks[index] = single;
                    activationAnswers[index] = [.. activation.Ran];
                }
                return Used(then);
            });

            // A face-up card that triggers shows its effect being used (native 0x72, 00406B20: 20 updates) before
            // the chain opens (chainlink replay: 0x72 1429 x2, then 0x0A 5 1, 0x0A 8 2; 0x72 1141 before each payout).
            ActionContinuationStep Used(Func<ActionContinuationStep> next) =>
                own is not null && duel.TryResolveCardTarget(link, out _, out var still) && ReferenceEquals(still, card)
                    ? new([new ShowCardEffectCommand(link.Side, link)], shown => next())
                    : next();
        }

        private ActionContinuationStep Ask(Duel duel, bool opponent)
        {
            var (lastTarget, last, _) = links[^1];
            int controller = lastTarget.Side;
            int side = opponent ? 1 - controller : controller;
            ActionContinuationStep Pass() => opponent ? Ask(duel, opponent: false) : Close(duel);
            // 0057E880: a link needs Spell Speed 2 or more and at least that of the last link.
            int speed = Math.Max(2, SpeedOf(last));
            var choices = duel.GameOver || links.Count >= MaxLinks ? [] : candidates().Concat(duel.LinkResponders()).Distinct()
                .Where(target => target.Side == side && !links.Any(link => link.Target == target) &&
                    duel.TryResolveCardTarget(target, out _, out var card) && SpeedOf(card) >= speed).ToList();
            if (choices.Count == 0 || !duel.TryResolveCardTarget(choices[0], out _, out var first)) return Pass();
            var request = new PendingEffectDecision(++duel.nextEffectDecisionId, side, first,
                EffectDecisionKind.ActivateCard, 0, duel.Turn, choices.AsReadOnly(),
                new(ActivationPromptEvent.ChainLink, controller, last)) { Event = Answered };
            return new([], answer => answer == EffectDecisionAnswer.Accept && duel.Actions.DecisionChoice is { } next
                ? Activate(duel, next) : Pass(), request);
        }

        // A link resolves even if its card has left the field; then a Normal Trap
        // still there goes to the Graveyard (rule of the time; the native resolver
        // 005BB720 releases one link at a time, V23.2).
        // 005BAFD0 state 7: one link resolves without numbers; state 8 shows them all.
        private ActionContinuationStep Close(Duel duel) => links.Count < 2 ? Resolve(duel, links.Count - 1)
            : new([new ShowChainLinksCommand(links[0].Target.Side, [.. links.Select(link => link.Target)])],
                shown => Resolve(duel, links.Count - 1));

        private ActionContinuationStep Resolve(Duel duel, int index)
        {
            if (index < 0 || duel.GameOver)
            {
                foreach (var (target, _, _) in links) { duel.chainLinks.Remove(target); duel.reactivatedLinks.Remove(target); }
                if (ReferenceEquals(duel.openChain, this)) duel.openChain = outer;
                // Triggers that waited for this chain now form the next one.
                return duel.HasDeferredTriggers && !duel.TriggersWait
                    ? duel.FlushDeferredTriggers(after) : after?.Invoke() ?? new([]);
            }
            var (link, card, rest) = links[index];
            if (links.Count >= 2 && !released.Contains(index))
            {
                // 005BB720 case 1 releases the top link before resolving it.
                released.Add(index);
                return new([new ReleaseChainLinkCommand(link.Side, link, index + 1)], freed => Resolve(duel, index));
            }
            // A negated link does nothing; its card was destroyed when negated.
            // An Equip Spell destroyed while it waits on the chain has nothing to equip: its effect does not happen
            // (relinquished 603-615: Mystical Space Typhoon answers Snatch Steal and no control changes).
            bool equipGone = card.ClassCode == 22 && card.SpellSubtype == 3 && link.Zone != DuelZone.Hand &&
                !duel.reactivatedLinks.Contains(link) && !duel.TryResolveCardTarget(link, out _, out _);
            var effect = negated.Contains(index) || equipGone || card.ClassCode == 22 && duel.SpellEffectsNegated(link.Side) ||
                // A Field or Continuous card negated for the turn (P171) does nothing; an Equip Spell still equips, without its bonus.
                link.Zone != DuelZone.Monster && card.SpellSubtype != 3 && duel.NegatedThisTurn(card) ? Enumerable.Empty<EffectStep>().GetEnumerator()
                : rest ?? (linkSteps[index]?.Invoke() ?? steps(card, link)).GetEnumerator();
            if (redirected.Contains(index) && rest is not null && ReferenceEquals(effect, rest) && targetPicks[index].Chosen is { } newTarget)
                effect = Replayed(linkSteps[index]?.Invoke() ?? steps(card, link), activationAnswers[index], targetPicks[index], newTarget);
            return duel.RunSteps(card, effect, () =>
                !duel.GameOver && link.Zone is not (DuelZone.Monster or DuelZone.FieldSpell) && !card.IsContinuous && !CardRegistry.For(card.Id).StaysFaceUpAfterResolving &&
                duel.TryResolveCardTarget(link, out _, out _) && !duel.IsEquipmentSource(link)
                    ? CardRegistry.For(card.Id).ShufflesIntoDeckAfterResolving
                        ? new([new SendToGraveyardCommand(link.Side, link) { ToOwnerDeck = true }, new ShuffleDeckCommand(duel.OwnerOr(card, link.Side))], paid => Resolve(duel, index - 1))
                        : new([new SendToGraveyardCommand(link.Side, link), .. duel.BorrowedSpellDamage(card)], paid => Resolve(duel, index - 1))
                    : Resolve(duel, index - 1));
        }
    }

    /// <summary>
    /// The leading OnActivation steps of a card (its current step included); stops at
    /// the first other step, which <see cref="Rest"/> then yields first.
    /// </summary>
    internal sealed class ActivationSteps(IEnumerator<EffectStep> steps) : IEnumerator<EffectStep>
    {
        private bool started;
        public IEnumerator<EffectStep> Rest { get; private set; } = Enumerable.Empty<EffectStep>().GetEnumerator();
        public List<EffectStep> Ran { get; } = [];
        public EffectStep Current => steps.Current;
        object System.Collections.IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (!started)
            {
                Ran.Add(steps.Current);
                return started = true;
            }
            if (!steps.MoveNext()) return false;
            if (steps.Current.AtActivation)
            {
                Ran.Add(steps.Current);
                return true;
            }
            Rest = Prepend(steps.Current, steps);
            return false;
        }

        public void Reset() => throw new NotSupportedException();
        public void Dispose() { }
    }

    internal AttackView DescribeAttack(DuelAttackDeclaration attack) =>
        new(Monster(attack.AttackingPlayer, attack.AttackerZone, attack.Attacker),
            attack.Defender is { } defender ? Monster(1 - attack.AttackingPlayer, attack.TargetZone, defender) : null);

    // Face-up cards whose class acts in a Standby Phase, active player's side first.
    private List<(Card Card, CardTarget At)> StandbyCards(int active) => PhaseEffectCards(active, endPhase: false);

    private List<(Card Card, CardTarget At)> PhaseEffectCards(int active, bool endPhase)
    {
        bool ActsInStandby(Card card) => Overrides(card, endPhase ? nameof(CardBehavior.OnEndPhase) : nameof(CardBehavior.OnStandbyPhase));
        var found = new List<(Card, CardTarget)>();
        foreach (int side in new[] { active, 1 - active })
        {
            for (int slot = 0; slot < 5; slot++)
                if (Monsters[side, slot] is Card monster && !MonsterFaceDown[side, slot] && ActsInStandby(monster) &&
                    TryCaptureCardTarget(side, DuelZone.Monster, slot, out var at))
                    found.Add((monster, at));
            for (int slot = 0; slot < 5; slot++)
                if (Spells[side, slot] is Card spell && !SpellFaceDown[side, slot] && ActsInStandby(spell) && !CardEffectsNegated(spell, side) &&
                    TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var at))
                    found.Add((spell, at));
        }
        for (int index = 0; index < graves[active].Count && !endPhase; index++)
            if (Overrides(graves[active][index], nameof(CardBehavior.OnStandbyPhaseInGraveyard)) &&
                TryCaptureCardTarget(active, DuelZone.Graveyard, index, out var at))
                found.Add((graves[active][index], at));
        return found;
    }


    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(Type, string), bool> overrides = new();

    internal static bool Overrides(Card card, string hook) =>
        overrides.GetOrAdd((CardRegistry.For(card.Id).GetType(), hook),
            key => key.Item1.GetMethod(key.Item2) is { } method && method.DeclaringType != method.GetBaseDefinition().DeclaringType);

    // Continuous stat bonuses of face-up cards (a Trap only while Traps are not negated).
    private (int Attack, int Defense) ContinuousStatBonus(int side, int slot)
    {
        List<StatTarget>? view = null;
        int attack = 0, defense = 0;
        void Add(Card source, int owner, int sourceSlot)
        {
            if (!Overrides(source, nameof(CardBehavior.StatBonus))) return;
            view ??= StatTargets();
            var target = view.First(m => m.Side == side && m.Slot == slot);
            var self = sourceSlot < 0 ? null : view.First(m => m.Side == owner && m.Slot == sourceSlot);
            var (a, d) = CardRegistry.For(source.Id).StatBonus(owner, view, target, self);
            attack += a; defense += d;
        }
        for (int owner = 0; owner < 2; owner++)
        for (int zone = 0; zone < 5; zone++)
        {
            if (Monsters[owner, zone] is Card monster && !MonsterFaceDown[owner, zone]) Add(monster, owner, zone);
            if (Spells[owner, zone] is Card spell && !SpellFaceDown[owner, zone] &&
                !CardEffectsNegated(spell, owner)) Add(spell, owner, -1);
        }
        // The active Field Spell (at most one face-up): not cached, so it applies or ends at once.
        for (int owner = 0; owner < 2; owner++)
            if (ReferenceEquals(FieldSpells[owner], ActiveFieldSpell) && ActiveFieldSpell is Card field)
            {
                Add(field, owner, -1);
                break;
            }
        return (attack, defense);
    }

    private List<StatTarget> StatTargets()
    {
        var list = new List<StatTarget>();
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
            if (Monsters[side, slot] is Card monster)
                // A face-up monster shows the Type it is treated as (DNA Surgery, Dragonic Attack), as in Monster().
                list.Add(new(side, slot, MonsterFaceDown[side, slot] ? CardEffects.Info(monster)
                        : CardEffects.Info(monster) with { MonsterType = EffectiveMonsterType(side, monster) },
                    MonsterFaceDown[side, slot], DefensePosition[side, slot])
                {
                    EquipCount = equipment.Count(e => ReferenceEquals(e.TargetCard, monster) &&
                        (!e.LinkOnly || Joey.Cards.EquipmentEffects.For(e.Card.Id) is not null) &&
                        ReferenceEquals(Spells[e.Owner, e.SourceZone], e.Card) && !SpellFaceDown[e.Owner, e.SourceZone]),
                    Counters = Counters(monster),
                });
        return list;
    }

    // One card at a time; a card that left the field or turned face-down meanwhile is skipped.
    internal ActionContinuationStep RunStandbyEffects(Queue<(Card Card, CardTarget At)> pending, bool endPhase = false,
        Func<ActionContinuationStep>? done = null)
    {
        while (pending.Count > 0 && !GameOver)
        {
            var (card, at) = pending.Dequeue();
            if (!TryResolveCardTarget(at, out int slot, out _) || at.Zone == DuelZone.Monster && MonsterFaceDown[at.Side, slot] ||
                at.Zone == DuelZone.SpellTrap && SpellFaceDown[at.Side, slot])
                continue;
            var behavior = CardRegistry.For(card.Id);
            var context = ActivationContext(card, at.Side, at);
            var steps = (at.Zone == DuelZone.Graveyard
                ? behavior.OnStandbyPhaseInGraveyard(context, new(at.Side, CardZone.Graveyard, slot, CardEffects.Info(card)))
                : endPhase ? behavior.OnEndPhase(context) : behavior.OnStandbyPhase(context)).GetEnumerator();
            ActionContinuationStep Next() => RunStandbyEffects(pending, endPhase, done);
            // A Standby effect that acts is shown being used on its card first (native 0x72 after the 0x51 notice, 20
            // updates; jam replay: 0x72 1441 then its 800 LP, 0x72 1426 then its token). Not seen in the End Phase.
            var run = RunSteps(card, steps, Next);
            // An effect with nothing to do this turn shows nothing (jam: no 0x72 on those turns). Steps only plan
            // commands, so planning them before the activation is shown sees the same duel.
            if (endPhase || run.Commands.Count == 0 && run.Decision is null ||
                !TryCaptureCardTarget(at.Side, at.Zone, slot, out var shown))
                return run;
            return run.Decision is null
                ? run with { Commands = [new ShowCardEffectCommand(at.Side, shown), .. run.Commands] }
                : new([new ShowCardEffectCommand(at.Side, shown)], _ => run);
        }
        return done?.Invoke() ?? new([]);
    }

    internal CommandResult ScheduleEndPhaseDestruction(ScheduleEndPhaseDestructionCommand command)
    {
        if (!TryResolveCardTarget(command.Target, out _, out var monster))
            return new(CommandOutcome.Skipped, "The monster is no longer on the field.");
        SetModifier(monster, new EndPhaseDestructionModifier(Turn + command.TurnsLater));
        return new(CommandOutcome.Applied);
    }

    internal CommandResult AddCounter(AddCounterCommand command)
    {
        if (!TryResolveCardTarget(command.Target, out _, out var card))
            return new(CommandOutcome.Skipped, "The card is no longer on the field.");
        SetModifier(card, new CounterModifier(Counters(card) + 1));
        return new(CommandOutcome.Applied);
    }

    internal int Counters(Card card) => Modifier<CounterModifier>(card)?.Count ?? 0;

    // "Cannot attack on its following turn": the controller's next turn.
    internal CommandResult BarAttackNextTurn(BarAttackNextTurnCommand command)
    {
        if (!TryResolveCardTarget(command.Target, out _, out var monster))
            return new(CommandOutcome.Skipped, "The monster is no longer on the field.");
        AddModifier(monster, new NoAttackOnTurnModifier(command.Target.Side == ActivePlayer ? Turn + 2 : Turn + 1));
        return new(CommandOutcome.Applied);
    }

    // The next monster due for destruction in this End Phase.
    private EndPhaseDestroyCommand? PlanEndPhaseDestruction(int endingPlayer, int turn)
    {
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
            if (Monsters[side, slot] is Card card && Modifier<EndPhaseDestructionModifier>(card) is { } due &&
                due.Turn == turn && TryCaptureCardTarget(side, DuelZone.Monster, slot, out var target))
                return new(endingPlayer, target, turn);
        return null;
    }

    // 005A4AB0: the next marked face-up monster whose controller has a free zone; the turn player first.
    private EndPhaseTokenCommand? PlanEndPhaseToken(int endingPlayer, int turn)
    {
        foreach (int side in new[] { endingPlayer, 1 - endingPlayer })
        for (int slot = 0; slot < 5; slot++)
            if (Monsters[side, slot] is Card card && !MonsterFaceDown[side, slot] &&
                Modifier<BattleWinTokenModifier>(card) is { } mark && Catalog.Find(mark.Token) is not null &&
                FirstFreeMonsterZone(side) >= 0 && TryCaptureCardTarget(side, DuelZone.Monster, slot, out var source))
                return new(endingPlayer, source, turn);
        return null;
    }

    private int FirstFreeMonsterZone(int side)
    {
        for (int slot = 0; slot < 5; slot++)
            if (ZoneFree(side, slot)) return slot;
        return -1;
    }

    // A new token instance, face-up in Attack Position (5ADA20 with position 0); the mark is cleared.
    internal CommandResult SummonEndPhaseToken(EndPhaseTokenCommand command)
    {
        if (!queuedEndTurn || Phase != DuelPhase.End || command.Side != ActivePlayer || command.ExpectedTurn != Turn ||
            !TryResolveCardTarget(command.Source, out int sourceSlot, out var source) ||
            MonsterFaceDown[command.Source.Side, sourceSlot] ||
            Modifier<BattleWinTokenModifier>(source) is not { } mark || Catalog.Find(mark.Token) is not { } token)
            return new(CommandOutcome.Skipped, "No matching End Phase token.");
        int side = command.Source.Side, slot = FirstFreeMonsterZone(side);
        if (slot < 0) return new(CommandOutcome.Skipped, "No free Monster Card Zone for the token.");
        RemoveModifiers(modifier => modifier is BattleWinTokenModifier, source);
        PlaceSelectedMonster(side, slot, NewOccurrence(token, side), faceDownDefense: false);
        return new(CommandOutcome.Applied);
    }

    /// <summary>A token exists only on the field: leaving it, it goes nowhere.</summary>
    public static bool IsToken(Card card) => CardEffects.Behavior(card).IsToken;

    private CommandResult ApplyStatChange(ApplyStatChangeCommand command)
    {
        if (!TryResolveCardTarget(command.Target, out _, out var monster))
            return new(CommandOutcome.Skipped, "The monster is no longer on the field.");
        AddStat(monster, command.Attack, command.Defense, command.UntilEndOfTurn, command.ThroughTurn);
        return new(CommandOutcome.Applied);
    }

    // Native 0058C080 states 4/5 then 2/3: the opponent's Deck, the own Deck, then both shuffles.
    private IReadOnlyList<DuelCommand> PlanDeckBanishment(BanishFromDecks step)
    {
        var commands = new List<DuelCommand>();
        foreach (int side in new[] { 1 - step.Side, step.Side })
        {
            var deck = decks[side].ToArray();
            for (int index = deck.Length - 1; index >= 0; index--)
                if (step.Filter(CardEffects.Info(deck[index])) && TryCaptureCardTarget(side, DuelZone.Deck, index, out var target))
                    commands.Add(new BanishCommand(side, target));
        }
        commands.Add(new ShuffleDeckCommand(1 - step.Side));
        commands.Add(new ShuffleDeckCommand(step.Side));
        return commands;
    }

    private IReadOnlyList<DuelCommand> PlanHandAndDeckDestruction(DestroyInHandAndDeck wipe)
    {
        var commands = new List<DuelCommand>();
        // Highest index first: sending a card never shifts the ones still to send.
        void Add(DuelZone zone, IReadOnlyList<Card> cards)
        {
            for (int index = cards.Count - 1; index >= 0; index--)
                if (wipe.Filter(CardEffects.Info(cards[index])) &&
                    TryCaptureCardTarget(wipe.Side, zone, index, out var target))
                    commands.Add(new SendToGraveyardCommand(wipe.Side, target));
        }
        Add(DuelZone.Hand, hands[wipe.Side]);
        Add(DuelZone.Deck, decks[wipe.Side].ToArray());
        commands.Add(new ShuffleDeckCommand(wipe.Side));
        return commands;
    }

    internal CommandResult RevealFaceUpAttack(RevealFaceUpAttackCommand command, IActionCommandSink followups)
    {
        if (!TryResolveCardTarget(command.Target, out int slot, out var monster) ||
            !MonsterFaceDown[command.Side, slot] || command.ToAttack && !DefensePosition[command.Side, slot])
            return new(CommandOutcome.Skipped, "The monster is no longer face-down.");
        if (command.ToAttack)
        {
            CommitManualPosition(command.Side, slot, countsAsManualChange: false);
            if (command.LocksForTurn) changedPosition[command.Side, slot] = true;
            // Stop Defense: the flipped monster's FLIP effect is activated immediately.
            if (command.ActivateFlip && !FlipEffectsNegated && CardRegistry.For(monster.Id) is FlipMonster flipper)
            {
                var steps = flipper.OnFlip(FieldContext(monster, command.Side, slot)).GetEnumerator();
                followups.ScheduleContinuation(_ => RunSteps(monster, steps));
            }
            return new(CommandOutcome.Applied);
        }
        // Face-up in place: same reveal presentation as a position change, position kept.
        bool defense = DefensePosition[command.Side, slot];
        MonsterFaceDown[command.Side, slot] = false;
        MonsterWasFlipped[command.Side, slot] = true;
        MonsterPositionChanged?.Invoke(new(command.Side, slot, monster, true, defense, false, defense));
        if (command.ActivateFlip && !FlipEffectsNegated && CardRegistry.For(monster.Id) is FlipMonster inPlaceFlipper)
        {
            var flipSteps = inPlaceFlipper.OnFlip(FieldContext(monster, command.Side, slot)).GetEnumerator();
            followups.ScheduleContinuation(_ => RunSteps(monster, flipSteps));
        }
        return new(CommandOutcome.Applied);
    }

    internal CommandResult LinkEquipment(LinkEquipmentCommand command)
    {
        if (!TryResolveCardTarget(command.Source, out int slot, out var card) || SpellFaceDown[command.Side, slot] ||
            !TryResolveCardTarget(command.Target, out int zone, out var monster))
            return new(CommandOutcome.Skipped, "The card or the monster left the field.");
        if (equipment.Any(e => e.Owner == command.Side && e.SourceZone == slot))
            return new(CommandOutcome.Rejected, "The card is already linked.");
        equipment.Add(new(card, command.Side, slot, command.Target.Side, zone, monster) { LinkOnly = true, Turn = Turn });
        return new(CommandOutcome.Applied);
    }

    // A linked Equip Spell fits a face-up monster other than its own: the same checks as equipping it from the hand
    // (own-monster equips, the audited target predicates).
    internal bool EquipmentFits(int owner, int slot, int side, int zone)
    {
        int index = equipment.FindIndex(e => e.Owner == owner && e.SourceZone == slot && ReferenceEquals(e.Card, Spells[owner, slot]));
        if (index < 0 || equipment[index] is { LinkOnly: true } || SpellFaceDown[owner, slot] ||
            Monsters[side, zone] is null || MonsterFaceDown[side, zone]) return false;
        var link = equipment[index];
        if (link.TargetPlayer == side && link.TargetZone == zone) return false;
        if (Joey.Cards.EquipmentEffects.For(link.Card.Id) is { OwnMonsterOnly: true } && side != owner) return false;
        if (!EquipmentRules.SupportsQueued(link.Card.Id)) return false;
        // Equip Spells only: Equip Traps and Premature Burial are card-class links, and a monster treated as an Equip
        // Card (Kiseitai) is not offered.
        if (link.Card.IsMonster || link.Card.ClassCode != 22) return false;
        return EquipmentRules.QueuedEligibility(link.Card.Id, DuelEquipmentTarget(side, zone)) is { IsSupported: true, Value: true };
    }

    internal CommandResult MoveEquipment(MoveEquipmentCommand command)
    {
        if (!TryResolveCardTarget(command.Source, out int slot, out _) ||
            !TryResolveCardTarget(command.Target, out int zone, out var monster))
            return new(CommandOutcome.Skipped, "The Equip Card or the monster left the field.");
        if (!EquipmentFits(command.Source.Side, slot, command.Target.Side, zone))
            return new(CommandOutcome.Skipped, "The monster is not a correct target for the Equip Card.");
        int index = equipment.FindIndex(e => e.Owner == command.Source.Side && e.SourceZone == slot);
        var moved = equipment[index] with { TargetPlayer = command.Target.Side, TargetZone = zone, TargetCard = monster, Turn = Turn };
        equipment[index] = moved;
        return new(CommandOutcome.Applied);
    }

    internal CommandResult BecomeEquipCard(BecomeEquipCardCommand command)
    {
        if (!TryResolveCardTarget(command.Source, out int index, out var card) ||
            !TryResolveCardTarget(command.Target, out int zone, out var monster) || MonsterFaceDown[command.Target.Side, zone])
            return new(CommandOutcome.Skipped, "The card left its zone or the monster is no longer face-up.");
        if (Spells[command.Side, command.Slot] is not null)
            return new(CommandOutcome.Skipped, "The Spell & Trap Zone is no longer free.");
        if (command.Source.Zone == DuelZone.Graveyard) graves[command.Source.Side].RemoveAt(index);
        else ClearMonsterSlot(command.Source.Side, index);
        CommitEquipmentActivation(command.Side, command.Slot, null, card, command.Target.Side, zone, monster);
        Spells[command.Side, command.Slot] = card;
        spellSetTurn[command.Side, command.Slot] = 0;
        EquipmentActivated?.Invoke(new(card, command.Side, command.Slot, command.Target.Side, zone));
        RaiseEvent(new(DuelEventKind.EquipmentAttached, command.Target.Side)
        {
            Monster = Monster(command.Target.Side, zone, monster),
            SpellTrap = new(command.Side, command.Slot, CardEffects.Info(card), false),
        }, monster);
        return new(CommandOutcome.Applied);
    }

    // A position answer runs a copy of the SpecialSummon step; the card's own step still learns the result.
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Joey.Cards.SpecialSummon, Joey.Cards.SpecialSummon> summonCopies = new();

    private CardTarget? FaceUpSpellTrapTarget(Card source)
    {
        for (int side = 0; side < 2; side++)
            for (int slot = 0; slot < 5; slot++)
                if (ReferenceEquals(Spells[side, slot], source) && !SpellFaceDown[side, slot] &&
                    TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var target))
                    return target;
        return null;
    }

    internal bool IsEquipmentSource(CardTarget source) =>
        source.Zone == DuelZone.SpellTrap && TryResolveCardTarget(source, out int slot, out var card) &&
        equipment.Any(e => e.Owner == source.Side && e.SourceZone == slot && ReferenceEquals(e.Card, card));

    internal CommandResult TurnFaceDown(TurnFaceDownCommand command)
    {
        if (!TryResolveCardTarget(command.Target, out int slot, out var monster) || MonsterFaceDown[command.Side, slot])
            return new(CommandOutcome.Skipped, "The monster is no longer face-up.");
        // Light of Intervention (005754A0 skips the face-down flip).
        if (FaceDownForbidden(command.Side)) return new(CommandOutcome.Skipped, "Monsters cannot be face-down.");
        bool defense = DefensePosition[command.Side, slot];
        MonsterFaceDown[command.Side, slot] = true;
        MonsterPositionChanged?.Invoke(new(command.Side, slot, monster, false, defense, true, defense));
        return new(CommandOutcome.Applied);
    }

    private CommandResult ScheduleStandbyRevival(ScheduleStandbyRevivalCommand command)
    {
        if (!TryResolveCardTarget(command.Source, out _, out var card))
            return new(CommandOutcome.Skipped, "The card is no longer in the Graveyard.");
        // Due at the owner's next turn; FindDueStandbyRevival also requires the owner to be active.
        delayedRevivals.Add(new(++nextEffectDecisionId, command.Side, card, Turn + 1));
        return new(CommandOutcome.Applied);
    }

    // Per side: its next turn is skipped (Gamble, native player flag 0x23).
    private readonly bool[] skipNextTurn = new bool[2];

    internal CommandResult SkipNextTurn(SkipNextTurnCommand command)
    {
        skipNextTurn[command.Side] = true;
        return new(CommandOutcome.Applied);
    }

    private CommandResult SkipNextDrawPhase(SkipNextDrawPhaseCommand command)
    {
        ScheduleNextDrawPhaseSkip(command.Side);
        return new(CommandOutcome.Applied);
    }
}
