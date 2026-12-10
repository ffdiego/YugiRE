using Joey.Core;

// Engine checks for class-based card activation (A10): timing, payment before
// effect, and one representative per effect step. Not per-card rule tests.
internal static class CardActivationChecks
{
    private const ushort Draw = 1447, Life = 1092, SkipDraw = 1090, Positions = 1177;
    private const ushort GainOnAttack = 1098, WeakenAttacker = 1415; // AttackResponseTrap classes
    private const ushort BurnOnDamage = 1304, HealOnDamage = 1140;    // EventResponseTrap classes (DamageTaken)
    private const ushort DestroyOnLoss = 1301;                        // EventResponseTrap with a choice (monster to GY)
    private const ushort RevealOnSet = 1325, WipeCopiesOnSummon = 969; // EventResponseTrap on Set / summon
    private const ushort QuickHeal = 1179, Typhoon = 1079, Archer = 1432, Offerings = 1451, CounterTrap = 1531;                            // EventResponseSpell (direct damage)

    private static Card Trap(ushort id) => new(id, id, $"Trap {id}", "", 21u << 20);
    private static Card Monster(ushort id, int attack = 1000) =>
        new(id, id, $"Monster {id}", "", (1u << 20) | (4u << 25) | ((uint)attack / 10 << 9));
    private static Card?[] Slots(params Card?[] cards) => [.. cards, .. new Card?[5 - cards.Length]];

    private static void Drain(ActionQueue queue)
    {
        for (int tick = 0; tick < 100 && queue.IsBusy; tick++) queue.Tick();
        if (queue.IsBusy) throw new InvalidOperationException("Activation fixture queue did not drain.");
    }

    // P1 Sets the trap, both players pass a turn, P1 may then activate it.
    private static Duel SetAndWait(ushort trap, Card?[] own, Card?[] enemy, out bool sameTurnRefused)
    {
        var duel = Duel.FromPartialObservation(0, [Trap(trap)], own, enemy, 8000,
            side0Deck: [Monster(30), Monster(31)], side1Deck: [Monster(32), Monster(33)]);
        if (!TurnFixture.SetFromHand(duel, 0, out _)) throw new InvalidOperationException("Set failed.");
        sameTurnRefused = !duel.TryQueueActivation(0, fromSet: true, out _, ActionOrigin.Test);
        TurnFixture.Advance(duel);
        TurnFixture.Advance(duel);
        return duel;
    }

    private static DuelCommand[] Activate(Duel duel, Action<bool, string> check, string name)
    {
        int baseline = duel.Actions.Trace.Count;
        check(duel.CanQueueFixedSpellActivation(DuelZone.SpellTrap, 0) &&
              duel.TryQueueActivation(0, fromSet: true, out _, ActionOrigin.Test), $"A10 {name}: Set trap activates on a later turn");
        Drain(duel.Actions);
        return duel.Actions.Trace.Skip(baseline).Where(entry => entry.Stage == ActionTraceStage.Executed)
            .Select(entry => entry.Entry.Command).ToArray();
    }

    public static void Run(Action<bool, string> check)
    {
        var draw = SetAndWait(Draw, Slots(), Slots(), out bool refused);
        int hand = draw.Hand.Count;
        var drawCommands = Activate(draw, check, "draw");
        check(refused && drawCommands.Select(c => c.GetType()).SequenceEqual(
                [typeof(ActivateCardCommand), typeof(DrawCommand), typeof(CardsDrawnCommand), typeof(SendToGraveyardCommand)]) &&
              draw.Hand.Count == hand + 1 && draw.Graveyard(0).Single().Id == Draw,
            "A10 draw: refused on its Set turn; as a chain link it resolves, then goes to the Graveyard");

        var life = SetAndWait(Life, Slots(Monster(24)), Slots(Monster(25), Monster(26)), out _);
        Activate(life, check, "life");
        check(life.Life[0] == 8000 + 900, "A10 life: 300 LP for each monster on the field");

        var positions = SetAndWait(Positions, Slots(), Slots(Monster(25), Monster(26), Monster(27)), out _);
        positions.MonsterFaceDown[1, 2] = positions.DefensePosition[1, 2] = true;
        positions.DefensePosition[1, 1] = true;
        Activate(positions, check, "positions");
        check(positions.DefensePosition[1, 0] && !positions.DefensePosition[1, 1] &&
              positions.MonsterFaceDown[1, 2] && positions.DefensePosition[1, 2],
            "A10 positions: every face-up opposing monster switches; face-down stays");

        var skip = SetAndWait(SkipDraw, Slots(), Slots(), out _);
        Activate(skip, check, "skip draw");
        TurnFixture.Advance(skip);
        int opponentHand = skip.HandFor(1).Count;
        skip.TryQueueTurnDraw(out _, ActionOrigin.Test);
        Drain(skip.Actions);
        check(skip.HandFor(1).Count == opponentHand, "A10 skip draw: the opponent's next Draw Phase draws nothing");

        // A Main Phase activation is the first chain link: the opponent is asked
        // "<card> is activated. Chain another card?", links resolve last first, and the
        // activated card goes to the Graveyard after its own resolution.
        var main = Duel.FromPartialObservation(0, [], Slots(Monster(24)), Slots(), 8000,
            side0Deck: [Monster(30), Monster(31)], side1Deck: [Monster(32), Monster(33)],
            checkpoint: new DuelCheckpoint(3, DuelPhase.Main, Side0SetSpells: Slots(Trap(Draw)),
                Side1SetSpells: Slots(Trap(Positions))));
        int mainHand = main.Hand.Count;
        check(main.TryQueueActivation(0, fromSet: true, out _, ActionOrigin.Test), "C06 main chain: Set card activates");
        var mainQuestions = new List<PendingEffectDecision>();
        for (int tick = 0; tick < 200 && main.Actions.IsBusy; tick++)
        {
            if (main.Actions.PendingDecision is { Kind: EffectDecisionKind.ActivateCard } offer)
            {
                mainQuestions.Add(offer);
                main.Actions.SubmitDecision(offer.Id, offer.Owner == 1 ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline);
            }
            main.Actions.Tick();
        }
        var mainExecuted = main.Actions.Trace.Where(entry => entry.Stage == ActionTraceStage.Executed)
            .Select(entry => entry.Entry.Command).ToList();
        check(mainQuestions.Count >= 1 && mainQuestions[0] is { Owner: 1, Prompt: { Event: ActivationPromptEvent.ChainLink, Actor: 0, ChainedTo.Id: Draw } } &&
              main.DefensePosition[0, 0] && main.Hand.Count == mainHand + 1 &&
              main.Graveyard(0).Single().Id == Draw && main.Graveyard(1).Single().Id == Positions &&
              mainExecuted.FindIndex(command => command is DrawCommand) >
                  mainExecuted.FindIndex(command => command is ChangePositionByFlipCommand),
            "C06 main chain: the opponent chains to a Main Phase activation; the last link resolves first");

        // OnActivation steps: Mystical Space Typhoon picks its target when activated,
        // before the chain question. The opponent chains that very Trap, which resolves
        // first and leaves; the Typhoon then finds no target and destroys nothing.
        var typhoon = Duel.FromPartialObservation(0, [new(Typhoon, Typhoon, "Quick", "", (22u << 20) | (5u << 17))],
            Slots(Monster(24)), Slots(), 8000, side0Deck: [Monster(30)], side1Deck: [Monster(32)],
            checkpoint: new DuelCheckpoint(3, DuelPhase.Main, Side1SetSpells: Slots(Trap(Positions))));
        check(typhoon.TryQueueActivation(0, fromSet: false, out _, ActionOrigin.Test), "C06 OnActivation: Typhoon activates");
        bool targetFirst = false, askedAfter = false;
        for (int tick = 0; tick < 200 && (typhoon.Actions.IsBusy || typhoon.PendingCardChoice is not null); tick++)
        {
            if (typhoon.PendingCardChoice is { } pick)
            {
                targetFirst = !askedAfter;
                typhoon.TrySubmitCardChoice(pick, pick.Options.Single().Target, out _, ActionOrigin.Test);
            }
            if (typhoon.Actions.PendingDecision is { Kind: EffectDecisionKind.ActivateCard } offer)
            {
                askedAfter = targetFirst;
                typhoon.Actions.SubmitDecision(offer.Id, offer.Owner == 1 ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline);
            }
            typhoon.Actions.Tick();
        }
        check(targetFirst && askedAfter && typhoon.DefensePosition[0, 0] &&
              typhoon.Graveyard(1).Single().Id == Positions && typhoon.Graveyard(0).Single().Id == Typhoon,
            "C06 OnActivation: the target is picked before the chain question; a target gone by resolution is not replaced");

        // Ignition: a face-up monster starts its own effect in its Main Phase; the
        // Tribute cost is paid on activation and the monster stays on the field.
        var archer = Duel.FromPartialObservation(0, [], Slots(Monster(Archer), Monster(24), Monster(25)), Slots(), 8000,
            side0Deck: [Monster(30)], side1Deck: [Monster(32)]);
        check(archer.CanQueueMonsterEffect(0) && !archer.CanQueueMonsterEffect(1) &&
              archer.TryQueueMonsterEffect(0, out _, ActionOrigin.Test), "C06 ignition: the monster effect is admitted");
        for (int tick = 0; tick < 200 && (archer.Actions.IsBusy || archer.PendingCardChoice is not null); tick++)
        {
            if (archer.PendingCardChoice is { } pick)
                archer.TrySubmitCardChoice(pick, pick.Options.First(o => o.Monster?.Slot != 0).Target, out _, ActionOrigin.Test);
            archer.Actions.Tick();
        }
        check(archer.Monsters[0, 0]?.Id == Archer && archer.Graveyard(0).Count == 2 && archer.Life[1] == 6800 &&
              archer.Actions.Fault is null, "C06 ignition: two Tributes paid, the effect resolves, the monster stays");

        // Once per turn, and a monster marked for destruction at the end of the turn.
        var karate = Duel.FromPartialObservation(0, [], Slots(Monster(1112), Monster(24)), Slots(), 8000,
            side0Deck: [Monster(30)], side1Deck: [Monster(32)]);
        check(karate.TryQueueMonsterEffect(0, out _, ActionOrigin.Test), "C06 once per turn: first use admitted");
        for (int tick = 0; tick < 200 && karate.Actions.IsBusy; tick++) karate.Actions.Tick();
        bool doubled = karate.AttackValue(0, 0) == 2000, usedUp = !karate.CanQueueMonsterEffect(0);
        for (int round = 0; round < 5 && karate.Turn == 1; round++)
        {
            karate.TryQueueEndTurn(out _, ActionOrigin.Test);
            for (int tick = 0; tick < 200 && karate.Actions.IsBusy; tick++) karate.Actions.Tick();
        }
        check(doubled && usedUp && karate.Turn == 2 && karate.Monsters[0, 0] is null && karate.Monsters[0, 1]?.Id == 24 &&
              karate.Graveyard(0).Single().Id == 1112 && karate.Actions.Fault is null,
            "C06 once per turn: the effect is refused again this turn; the marked monster is destroyed in the End Phase");

        // A Continuous Trap stays face-up after it resolves; Skull Lair may use its effect again.
        var lairCard = new Card(1532, 1532, "Skull Lair", "", (21u << 20) | (4u << 17));
        var lair = Duel.FromPartialObservation(0, [], Slots(), Slots(Monster(24), Monster(25)), 8000,
            side0Graveyard: [.. Enumerable.Range(0, 8).Select(_ => Monster(30))], side0Deck: [Monster(30)], side1Deck: [Monster(32)],
            checkpoint: new DuelCheckpoint(3, DuelPhase.Main, Side0SetSpells: Slots(lairCard)));
        void RunLair()
        {
            for (int tick = 0; tick < 400 && (lair.Actions.IsBusy || lair.PendingCardChoice is not null ||
                     lair.PendingCardSelection is not null); tick++)
            {
                // Native order: "Use the effect now?" (from Set), the count from the Graveyard, then the target.
                if (lair.Actions.PendingDecision is { } ask)
                    lair.Actions.SubmitDecision(ask.Id, ask.Kind == EffectDecisionKind.ActivateCard
                        ? EffectDecisionAnswer.Decline : EffectDecisionAnswer.Accept);
                else if (lair.PendingCardChoice is { } pick)
                    lair.TrySubmitCardChoice(pick, pick.Options.First().Target, out _, ActionOrigin.Test);
                else if (lair.PendingCardSelection is { } cost && lair.UsesZoneChoice(cost))
                {
                    int count = Enumerable.Range(0, 5).Select(slot => lair.Monsters[1, slot]).OfType<Card>()
                        .Select(monster => (int)monster.Level).First(level => level >= 1 && level <= cost.MaxSelections);
                    lair.TrySubmitZoneChoice(cost, [.. cost.EligibleCards.Take(count).Select(c => c.SourceIndex)],
                        out _, ActionOrigin.Test);
                }
                lair.Actions.Tick();
            }
        }
        check(lair.TryQueueActivation(0, fromSet: true, out _, ActionOrigin.Test), "C06 continuous: Skull Lair activates from Set");
        RunLair();
        bool stays = lair.Spells[0, 0]?.Id == 1532 && !lair.SpellFaceDown[0, 0] && lair.Monsters[1, 0] is null;
        check(stays && lair.TryQueueActivation(0, fromSet: true, out _, ActionOrigin.Test),
            "C06 continuous: it stays face-up and its effect can be used again");
        RunLair();
        check(lair.Monsters[1, 1] is null && lair.Spells[0, 0]?.Id == 1532 && lair.Graveyard(0).Count == 0 && lair.Banished(0).Count == 8 &&
              lair.Actions.Fault is null, "C06 continuous: the second use resolves; the Trap is still on the field");

        // Standby Phase: face-up field cards and the active player's Graveyard act after the turn draw.
        var standby = Duel.FromPartialObservation(0, [], Slots(Monster(1441), Monster(1437)), Slots(Monster(1441)), 8000,
            side0Graveyard: [Monster(1446)], side0Deck: [Monster(30)], side1Deck: [Monster(32)]);
        standby.DefensePosition[0, 1] = true;
        check(standby.TryQueueTurnDraw(out _, ActionOrigin.Test), "C06 Standby: turn draw admitted");
        for (int tick = 0; tick < 200 && standby.Actions.IsBusy; tick++) standby.Actions.Tick();
        check(standby.Life[0] == 9000 && standby.Life[1] == 8000 && standby.Actions.Fault is null,
            "C06 Standby: own face-up healer and Graveyard card act; a wrong position and the opponent's card do not");

        // Field rules come from face-up sources: Jinzo stops Traps and switches off Royal Command.
        var rules = Duel.FromPartialObservation(0, [], Slots(Monster(751)), Slots(), 8000,
            side0Deck: [Monster(30)], side1Deck: [Monster(32)]);
        rules.Spells[1, 0] = new Card(1530, 1530, "Royal Command", "", (21u << 20) | (4u << 17));
        check(rules.ActiveFieldRules() is { Count: 2 } jinzoRules && jinzoRules.All(rule => rule.Card.Id == 751 &&
                rule.Zone == DuelZone.Monster && rule.Owner == 0) && !rules.FlipEffectsNegated,
            "C06 field rules: face-up Jinzo is the only source; Royal Command is switched off");
        rules.MonsterFaceDown[0, 0] = true;
        check(rules.ActiveFieldRules() is [{ Rule: Joey.Cards.FieldRule.NegateFlipEffects, Owner: 1 }] && rules.FlipEffectsNegated,
            "C06 field rules: with Jinzo face-down the rules end and Royal Command applies");

        // A face-up card may forbid attacks: Messenger of Peace stops monsters with 1500 ATK or more.
        var peace = Duel.FromPartialObservation(0, [new Card(1131, 1131, "Messenger", "", (22u << 20) | (4u << 17))],
            Slots(Monster(30, 1500), Monster(31, 1000)), Slots(), 8000, side0Deck: [Monster(30)], side1Deck: [Monster(32)],
            checkpoint: new DuelCheckpoint(3, DuelPhase.Main, DrawTaken: true));
        check(peace.TryQueueActivation(0, fromSet: false, out _, ActionOrigin.Test), "C06 attack restriction: Messenger activates");
        for (int tick = 0; tick < 200 && peace.Actions.IsBusy; tick++) peace.Actions.Tick();
        check(peace.TryQueueBattlePhaseChange(true, out _, ActionOrigin.Test), "C06 attack restriction: Battle Phase");
        for (int tick = 0; tick < 200 && peace.Actions.IsBusy; tick++) peace.Actions.Tick();
        check(peace.Spells[0, 0]?.Id == 1131 && !peace.SpellFaceDown[0, 0] && !peace.CanAttack(0) && peace.CanAttack(1),
            "C06 attack restriction: the face-up card forbids only the matching attacker");

        // A face-up card reacts to a duel event: Fire Princess burns when its controller gains LP.
        var princess = Duel.FromPartialObservation(0, [new Card(1315, 1315, "Rain of Mercy", "", 22u << 20)],
            Slots(Monster(1434)), Slots(), 8000, side0Deck: [Monster(30)], side1Deck: [Monster(32)]);
        check(princess.TryQueueActivation(0, fromSet: false, out _, ActionOrigin.Test), "C06 event hook: heal spell activates");
        for (int tick = 0; tick < 200 && princess.Actions.IsBusy; tick++) princess.Actions.Tick();
        check(princess.Life[0] == 9000 && princess.Life[1] == 8500 && princess.Actions.Fault is null,
            "C06 event hook: only its controller's gain triggers the face-up card");

        // Negation: a Counter Trap answers the Spell's link (its single monster target
        // was recorded on activation); the Spell is destroyed and does not resolve.
        var counter = Duel.FromPartialObservation(0, [new(Offerings, Offerings, "Quick", "", (22u << 20) | (5u << 17))],
            Slots(Monster(24)), Slots(Monster(25)), 8000, side0Deck: [Monster(30)], side1Deck: [Monster(32)],
            checkpoint: new DuelCheckpoint(3, DuelPhase.Main,
                Side1SetSpells: Slots(new Card(CounterTrap, CounterTrap, "Counter", "", (21u << 20) | (1u << 17)))));
        check(counter.TryQueueActivation(0, fromSet: false, out _, ActionOrigin.Test), "C06 negation: the Spell activates");
        bool offered = false;
        for (int tick = 0; tick < 200 && (counter.Actions.IsBusy || counter.PendingCardChoice is not null); tick++)
        {
            if (counter.PendingCardChoice is { } pick)
                counter.TrySubmitCardChoice(pick, pick.Options.First(o => o.Target.Side == 1).Target, out _, ActionOrigin.Test);
            if (counter.Actions.PendingDecision is { Kind: EffectDecisionKind.ActivateCard } offer)
            {
                offered |= offer.Owner == 1;
                counter.Actions.SubmitDecision(offer.Id, offer.Owner == 1 ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline);
            }
            counter.Actions.Tick();
        }
        check(offered && counter.Monsters[1, 0] is not null && counter.Graveyard(0).Single().Id == Offerings &&
              counter.Graveyard(1).Single().Id == CounterTrap && counter.Actions.Fault is null,
            "C06 negation: the Counter Trap negates and destroys the Spell; its target stays");

        CheckAttackResponses(check);
        CheckEventResponses(check);
    }

    // Run the queue, answering every "activate a card?" decision with the given answer.
    private static int RunAnswering(Duel duel, EffectDecisionAnswer answer)
    {
        int asked = 0;
        for (int tick = 0; tick < 200 && duel.Actions.IsBusy; tick++)
        {
            if (duel.Actions.PendingDecision is { Kind: EffectDecisionKind.ActivateCard } decision)
            {
                asked++;
                duel.Actions.SubmitDecision(decision.Id, answer);
            }
            duel.Actions.Tick();
        }
        if (duel.Actions.IsBusy) throw new InvalidOperationException("Event response fixture did not drain.");
        return asked;
    }

    private static void CheckEventResponses(Action<bool, string> check)
    {
        var healed = AttackFixture(HealOnDamage, Slots());
        healed.TryQueueAttack(0, -1, out _, ActionOrigin.Test);
        int asked = RunAnswering(healed, EffectDecisionAnswer.Accept);
        check(asked == 1 && healed.Life[0] == 8000 - 1000 + 1000 && healed.Graveyard(0).Single().Id == HealOnDamage,
            "A10 event response: damage asks the Trap owner; accepting pays and runs the steps");

        // Native window: one question per player listing every candidate; the
        // player picks which Set card to activate (never the engine).
        var pair = Duel.FromPartialObservation(1, [], Slots(), Slots(Monster(40, 1000)), 8000,
            checkpoint: new DuelCheckpoint(2, DuelPhase.Battle, Side0SetSpells: Slots(Trap(HealOnDamage), Trap(HealOnDamage))));
        pair.TryQueueAttack(0, -1, out _, ActionOrigin.Test);
        PendingEffectDecision? first = null;
        bool foreignRefused = false, picked = false;
        for (int tick = 0; tick < 200 && pair.Actions.IsBusy; tick++)
        {
            if (pair.Actions.PendingDecision is { Kind: EffectDecisionKind.ActivateCard } offer)
            {
                if (first is null)
                {
                    first = offer;
                    pair.TryCaptureCardTarget(1, DuelZone.Monster, 0, out var foreign);
                    foreignRefused = !pair.Actions.SubmitDecision(offer.Id, EffectDecisionAnswer.Accept, foreign);
                    picked = pair.Actions.SubmitDecision(offer.Id, EffectDecisionAnswer.Accept, offer.Choices![1]);
                }
                else pair.Actions.SubmitDecision(offer.Id, EffectDecisionAnswer.Decline);
            }
            pair.Actions.Tick();
        }
        check(first?.Choices?.Count == 2 && foreignRefused && picked &&
              pair.Spells[0, 1] is null && pair.Spells[0, 0] is not null && pair.Life[0] == 8000,
            "A10 event response: one question lists both Set Traps; the chosen one is activated");

        // Chain (005BAFD0/005BAAB0): after an activation its controller's opponent and
        // then the controller are asked "<card> is activated. Chain another card?".
        // Links stay face-up on the field; they resolve last first, each card going
        // to the Graveyard after its own resolution.
        var chained = Duel.FromPartialObservation(1, [], Slots(), Slots(Monster(40, 1000)), 8000,
            checkpoint: new DuelCheckpoint(2, DuelPhase.Battle, Side0SetSpells: Slots(Trap(HealOnDamage), Trap(HealOnDamage))));
        chained.TryQueueAttack(0, -1, out _, ActionOrigin.Test);
        var questions = new List<PendingEffectDecision>();
        bool bothFaceUp = false;
        for (int tick = 0; tick < 300 && chained.Actions.IsBusy; tick++)
        {
            if (chained.Actions.PendingDecision is { Kind: EffectDecisionKind.ActivateCard } offer)
            {
                questions.Add(offer);
                chained.Actions.SubmitDecision(offer.Id, EffectDecisionAnswer.Accept, offer.Choices![0]);
            }
            bothFaceUp |= chained.Spells[0, 0] is not null && chained.Spells[0, 1] is not null &&
                !chained.SpellFaceDown[0, 0] && !chained.SpellFaceDown[0, 1];
            chained.Actions.Tick();
        }
        var executed = chained.Actions.Trace.Where(entry => entry.Stage == ActionTraceStage.Executed)
            .Select(entry => entry.Entry.Command).ToList();
        var heals = executed.OfType<HealCommand>().Select(heal => heal.Amount).ToList();
        int firstHeal = executed.FindIndex(command => command is HealCommand);
        int firstPaid = executed.FindIndex(command => command is SendToGraveyardCommand);
        check(questions.Count == 2 && questions[0].Prompt?.Event == ActivationPromptEvent.BattleDamage &&
              questions[1].Prompt is { Event: ActivationPromptEvent.ChainLink, Actor: 0, ChainedTo.Id: HealOnDamage } &&
              questions[1].Choices?.Count == 1 && bothFaceUp && firstHeal < firstPaid &&
              heals.SequenceEqual([1000, 1500]) && chained.Graveyard(0).Count == 2 && chained.Life[0] == 9500,
            "A10 chain: both links stay face-up; the last resolves first, then each goes to the Graveyard");
        check(executed.OfType<ShowChainLinksCommand>().SingleOrDefault()?.Links.Count == 2 &&
              executed.OfType<ReleaseChainLinkCommand>().Select(release => release.Number).SequenceEqual([2, 1]) &&
              executed.FindIndex(command => command is ReleaseChainLinkCommand) < firstHeal,
            "V23 chain: the closed chain shows both numbers once, then releases the top link before each resolution");

        // A Quick-Play Spell (data subtype 5) in the attacker's hand answers its own
        // direct damage: it is placed face-up as the link, then paid after resolving.
        var quick = Duel.FromPartialObservation(1, [new(QuickHeal, QuickHeal, "Quick", "", (22u << 20) | (5u << 17))],
            Slots(), Slots(Monster(40, 1000)), 8000, checkpoint: new DuelCheckpoint(2, DuelPhase.Battle));
        quick.TryQueueAttack(0, -1, out _, ActionOrigin.Test);
        bool placed = false;
        int quickAsked = 0;
        for (int tick = 0; tick < 200 && quick.Actions.IsBusy; tick++)
        {
            if (quick.Actions.PendingDecision is { Kind: EffectDecisionKind.ActivateCard } offer)
            {
                quickAsked++;
                quick.Actions.SubmitDecision(offer.Id, EffectDecisionAnswer.Accept);
            }
            placed |= Enumerable.Range(0, 5).Any(z => quick.Spells[1, z]?.Id == QuickHeal && !quick.SpellFaceDown[1, z]);
            quick.Actions.Tick();
        }
        check(quickAsked == 1 && placed && quick.HandFor(1).Count == 0 && quick.Graveyard(1).Single().Id == QuickHeal &&
              quick.Life[0] == 7000 && quick.Life[1] == 9000,
            "C06 quick-play: a hand Quick-Play answers the event as a face-up link and is paid after resolving");

        var declined = AttackFixture(HealOnDamage, Slots());
        declined.TryQueueAttack(0, -1, out _, ActionOrigin.Test);
        check(RunAnswering(declined, EffectDecisionAnswer.Decline) == 1 && declined.Life[0] == 7000 &&
              declined.Spells[0, 0] is not null, "A10 event response: declining keeps the Trap Set");

        var burn = Duel.FromPartialObservation(1, [], Slots(), Slots(Monster(40, 1000)), 8000,
            side0Graveyard: [Trap(BurnOnDamage)],
            checkpoint: new DuelCheckpoint(2, DuelPhase.Battle, Side0SetSpells: Slots(Trap(BurnOnDamage))));
        burn.TryQueueAttack(0, -1, out _, ActionOrigin.Test);
        RunAnswering(burn, EffectDecisionAnswer.Accept);
        check(burn.Life[1] == 8000 - 700 - 300, "A10 event response: additional copies in the Graveyard add to the effect");

        CheckChoice(check);
        CheckSummonEvents(check);
        CheckBattleRecruit(check);
        CheckMainPhaseChoices(check);
        CheckNormalTrapOnEvent(check);
        CheckNormalTrapOnAttack(check);
        CheckPhaseChangeOffers(check);
        CheckZoneChoices(check);
        CheckSummonTrigger(check);
        CheckLifePointOffer(check);
        CheckBattleFlip(check);
        CheckZoneOrderSteps(check);
    }

    private static Duel FlipSummon(ushort flip, Card?[] opponent, Card[] hand0, Card[] deck0, Card[] deck1)
    {
        var duel = Duel.FromPartialObservation(0, hand0, Slots(Monster(flip)), opponent, 8000,
            side0Deck: deck0, side1Deck: deck1, checkpoint: new DuelCheckpoint(3, DuelPhase.Main));
        duel.MonsterFaceDown[0, 0] = duel.DefensePosition[0, 0] = true;
        if (!duel.TryQueueChangePosition(0, out _, ActionOrigin.Test)) throw new InvalidOperationException("Flip refused.");
        RunAnswering(duel, EffectDecisionAnswer.Decline);
        return duel;
    }

    // MillDeck, DiscardHand + Draw, ReturnToDeck + ExcavateUntilMonsters (A10): plans read the zones as they are.
    private static void CheckZoneOrderSteps(Action<bool, string> check)
    {
        Card[] Deck(int n, ushort first) => [.. Enumerable.Range(0, n).Select(i => Monster((ushort)(first + i)))];
        var worm = FlipSummon(561, Slots(), [], Deck(3, 30), Deck(7, 40));
        check(worm.DeckCount(1) == 2 && worm.Graveyard(1).Select(c => c.Id).SequenceEqual(new ushort[] { 40, 41, 42, 43, 44 }),
            "A10 zone steps: Needle Worm mills the top 5 of the opponent's Deck in order");
        var jar = FlipSummon(590, Slots(), [Monster(20)], Deck(6, 30), Deck(6, 40));
        check(jar.HandFor(0).Count == 5 && jar.HandFor(1).Count == 5 && jar.DeckCount(1) == 1 && jar.Graveyard(0).Any(c => c.Id == 20),
            "A10 zone steps: Morphing Jar discards both hands, then both players draw 5");
        var jar2 = FlipSummon(1163, Slots(Monster(25)), [], Deck(4, 30), Deck(4, 40));
        check(Enumerable.Range(0, 5).Count(z => jar2.Monsters[0, z] is not null) == 1 &&
              Enumerable.Range(0, 5).Count(z => jar2.Monsters[1, z] is not null) == 1 &&
              jar2.MonsterFaceDown[1, 0] && jar2.DefensePosition[1, 0],
            "A10 zone steps: Morphing Jar #2 returns every monster and each side excavates its count face-down");
    }

    // OnFlip by attack (A10): damage first, then the FLIP choice, then the battle removal finishes.
    private static void CheckBattleFlip(Action<bool, string> check)
    {
        var duel = Duel.FromPartialObservation(0, [], Slots(Monster(40, 1500)), Slots(Monster(500, 450)), 8000,
            side0Deck: [Monster(30)], side1Deck: [Monster(31)], checkpoint: new DuelCheckpoint(3, DuelPhase.Battle));
        duel.MonsterFaceDown[1, 0] = duel.DefensePosition[1, 0] = true;
        check(duel.TryQueueAttack(0, 0, out _, ActionOrigin.Test), "A10 battle FLIP: attack admitted");
        Drain(duel.Actions);
        check(duel.PendingCardChoice is { Owner: 1 } choice && choice.Options.Any(o => o.Monster.Side == 0) &&
              duel.TrySubmitCardChoice(choice, 0, 0, out _, ActionOrigin.Test),
            "A10 battle FLIP: the attacked Man-Eater Bug's owner chooses after damage");
        Drain(duel.Actions);
        check(duel.Monsters[0, 0] is null && duel.Monsters[1, 0] is null &&
              duel.Graveyard(0).Any(c => c.Id == 40) && duel.Graveyard(1).Any(c => c.Id == 500),
            "A10 battle FLIP: the attacker is destroyed by the effect and the defender by battle");
    }

    // OfferToPayLifePoints + ReviveAtNextStandby (A10): Revival Jam destroyed by battle.
    private static void CheckLifePointOffer(Action<bool, string> check)
    {
        foreach (bool accept in new[] { true, false })
        {
            var duel = Duel.FromPartialObservation(0, [], Slots(Monster(40, 2000)), Slots(Monster(1405, 500)), 8000,
                side0Deck: [Monster(30)], side1Deck: [Monster(31), Monster(32)],
                checkpoint: new DuelCheckpoint(3, DuelPhase.Battle));
            check(duel.TryQueueAttack(0, 0, out _, ActionOrigin.Test), "A10 LP offer: attack admitted");
            int asked = 0;
            for (int tick = 0; tick < 200 && duel.Actions.IsBusy; tick++)
            {
                if (duel.Actions.PendingDecision is { Kind: EffectDecisionKind.PayLifePointsForRevival, Owner: 1 } offer)
                {
                    asked++; // the payment question comes after the declaration, once it resolves
                    duel.Actions.SubmitDecision(offer.Id, EffectDecisionAnswer.Accept);
                }
                else if (duel.Actions.PendingDecision is { Kind: EffectDecisionKind.OptionalEffect, Owner: 1 } declaration)
                    duel.Actions.SubmitDecision(declaration.Id, accept ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline);
                else if (duel.Actions.PendingDecision is { } other)
                    duel.Actions.SubmitDecision(other.Id, EffectDecisionAnswer.Decline);
                duel.Actions.Tick();
            }
            check(asked == (accept ? 1 : 0) && duel.Life[1] == 8000 - 1500 - (accept ? 1000 : 0) &&
                  duel.PendingDelayedRevivals.Count == (accept ? 1 : 0) && duel.PendingDelayedRevivals.All(r => r.Owner == 1),
                $"A10 LP offer: {(accept ? "paying schedules the Standby revival" : "declining pays nothing")}");
        }
    }

    // OnSummoned (A10): a Normal Summon runs the card's own optional Deck search.
    private static void CheckSummonTrigger(Action<bool, string> check)
    {
        const ushort searcher = 1122, ritualSpell = 672;
        foreach (bool accept in new[] { true, false })
        {
            var duel = Duel.FromPartialObservation(0, [Monster(searcher)], Slots(), Slots(), 8000,
                side0Deck: [Monster(30), new Card(ritualSpell, ritualSpell, "Ritual", "", 22u << 20), Monster(31)],
                checkpoint: new DuelCheckpoint(3, DuelPhase.Main));
            check(duel.TryQueueNormalPlacement(0, 0, faceDown: false, out _, origin: ActionOrigin.Test),
                "A10 summon trigger: summon admitted");
            Drain(duel.Actions);
            var request = duel.PendingCardSelection;
            check(request is { MinSelections: 0, MaxSelections: 1 } && request.EligibleCards.Single().Card.Id == ritualSpell &&
                  duel.TrySubmitZoneChoice(request, accept ? [request.EligibleCards[0].SourceIndex] : [], out _, ActionOrigin.Test),
                "A10 summon trigger: optional search lists only the matching card");
            Drain(duel.Actions);
            check(duel.Hand.Any(card => card.Id == ritualSpell) == accept &&
                  duel.Actions.Trace.Any(t => t.Entry.Command is ShuffleDeckCommand) == accept,
                $"A10 summon trigger: {(accept ? "accepting adds and shuffles" : "declining changes nothing")}");
        }
    }

    // Deck/Graveyard picks through the shared selection window, resumed by the card class.
    private static void CheckZoneChoices(Action<bool, string> check)
    {
        const ushort backup = 1147, lair = 1532;
        // Catalog kinds: 1, 40, 73 are Normal; 427 is Effect.
        Card[] graveyard = [Monster(1, 800), Monster(40, 1400), Monster(73, 1300), Monster(427, 300), Monster(25, 1700)];
        Duel Fixture(ushort trap, Card?[] enemy) => Duel.FromPartialObservation(0, [], Slots(), enemy, 8000,
            side0Graveyard: graveyard, checkpoint: new DuelCheckpoint(3, DuelPhase.Main, Side0SetSpells: Slots(Trap(trap))));

        var soldier = Fixture(backup, Slots());
        check(soldier.TryQueueActivation(0, fromSet: true, out _, ActionOrigin.Test), "A10 zone choice: Graveyard pick activates");
        Drain(soldier.Actions);
        var request = soldier.PendingCardSelection;
        check(request is { Destination: CardSelectionDestination.Effect, MinSelections: 1, MaxSelections: 3 } &&
              request.EligibleCards.Select(c => c.Card.Id).Order().SequenceEqual(new ushort[] { 1, 40, 73 }),
            "A10 zone choice: only cards passing the card's filter are listed");
        check(request is not null && soldier.UsesZoneChoice(request) &&
              soldier.TrySubmitZoneChoice(request, [request.EligibleCards[0].SourceIndex, request.EligibleCards[2].SourceIndex], out _, ActionOrigin.Test),
            "A10 zone choice: picks are admitted");
        Drain(soldier.Actions);
        check(soldier.PendingCardSelection is null && soldier.Hand.Count == 2 && soldier.Graveyard(0).Count == 4,
            "A10 zone choice: the effect resumes and moves the picks to hand");

        // Native 0057CE80: "Use the effect now?", the count from the Graveyard (asked again while no face-up
        // monster has that Level), the banishment, then the Level-matching target.
        var skull = Fixture(lair, Slots(Monster(41, 1800)));
        check(skull.TryQueueActivation(0, fromSet: true, out _, ActionOrigin.Test), "A10 zone choice: two-step effect activates");
        for (int tick = 0; tick < 100 && skull.Actions.IsBusy && skull.Actions.PendingDecision is null; tick++) skull.Actions.Tick();
        check(skull.Actions.PendingDecision is { Owner: 0 } use && skull.Actions.SubmitDecision(use.Id, EffectDecisionAnswer.Accept),
            "A10 zone choice: flipped from Set, the owner is asked to use the effect now");
        Drain(skull.Actions);
        var wrong = skull.PendingCardSelection;
        check(wrong is { MinSelections: 1, MaxSelections: 5, Prompt: not (null or "") } &&
              skull.TrySubmitZoneChoice(wrong, wrong.EligibleCards.Take(3).Select(c => c.SourceIndex).ToArray(), out _, ActionOrigin.Test),
            "A10 zone choice: any count of Graveyard cards may be picked");
        Drain(skull.Actions);
        var cost = skull.PendingCardSelection;
        check(cost is { Prompt: "" } && !ReferenceEquals(cost, wrong) && skull.Banished(0).Count == 0 &&
              skull.TrySubmitZoneChoice(cost, cost.EligibleCards.Take(4).Select(c => c.SourceIndex).ToArray(), out _, ActionOrigin.Test),
            "A10 zone choice: a count no face-up monster matches reopens the list without its text");
        Drain(skull.Actions);
        check(skull.Banished(0).Count == 4 && skull.PendingCardChoice is { Prompt: not null } target &&
              skull.TrySubmitCardChoice(target, target.Options[0].Target, out _, ActionOrigin.Test),
            "A10 zone choice: the picks are banished, then the monster of that Level is designated");
        Drain(skull.Actions);
        check(skull.Monsters[1, 0] is null && skull.Graveyard(0).Count == 2,
            "A10 zone choice: chosen cards are banished, then the monster is destroyed");
    }

    // dlg 0xFB / 0x110: before the opponent ends their turn or Battle Phase, the other player is asked.
    private static void CheckPhaseChangeOffers(Action<bool, string> check)
    {
        Duel Fixture(DuelPhase phase) => Duel.FromPartialObservation(1, [], Slots(), Slots(Monster(40)), 8000,
            side0Deck: [Monster(30)], side1Deck: [Monster(31)],
            checkpoint: new DuelCheckpoint(2, phase, Side0SetSpells: Slots(Trap(Draw))));

        var endTurn = Fixture(DuelPhase.Main);
        int hand = endTurn.HandFor(0).Count;
        bool drewBeforeTurnChanged = false;
        check(endTurn.TryQueueEndTurn(out _, ActionOrigin.Test), "A10 phase offer: end of turn admitted");
        for (int tick = 0; tick < 200 && endTurn.Actions.IsBusy; tick++)
        {
            if (endTurn.Actions.PendingDecision is { Kind: EffectDecisionKind.ActivateCard } offer)
            {
                check(offer.Owner == 0 && endTurn.Turn == 2, "A10 phase offer: asked before the opponent's turn ends");
                endTurn.Actions.SubmitDecision(offer.Id, EffectDecisionAnswer.Accept);
            }
            endTurn.Actions.Tick();
            if (endTurn.HandFor(0).Count == hand + 1 && endTurn.Turn == 2) drewBeforeTurnChanged = true;
        }
        check(drewBeforeTurnChanged && endTurn.Turn == 3, "A10 phase offer: the effect runs, then the turn ends");

        var battle = Fixture(DuelPhase.Battle);
        check(battle.TryQueueBattlePhaseChange(false, out _, ActionOrigin.Test) &&
              RunAnswering(battle, EffectDecisionAnswer.Decline) == 1 && battle.Phase != DuelPhase.Battle &&
              battle.Spells[0, 0] is not null,
            "A10 phase offer: asked before the opponent's Battle Phase ends; declining keeps the Trap Set");
    }

    private static void CheckNormalTrapOnAttack(Action<bool, string> check)
    {
        var duel = AttackFixture(Positions, Slots());
        duel.TryQueueAttack(0, -1, out _, ActionOrigin.Test);
        AttackWindowFixture.RunToQuestion(duel.Actions);
        check(AttackWindowFixture.Question(duel.Actions) is { Source.Id: Positions, Prompt.Event: ActivationPromptEvent.BattleDeclared } &&
              AttackWindowFixture.ActivateOnly(duel.Actions),
            "A10 Normal Trap on attack: offered in the attack response window");
        Drain(duel.Actions);
        check(duel.DefensePosition[1, 0] && duel.Life[0] == 8000 && duel.Graveyard(0).Single().Id == Positions,
            "A10 Normal Trap on attack: its steps run, then the attack is re-planned (stopped here)");
    }

    private static void CheckNormalTrapOnEvent(Action<bool, string> check)
    {
        var opponentTurn = Duel.FromPartialObservation(1, [Monster(42)], Slots(), Slots(), 8000,
            side0Deck: [Monster(30)], checkpoint: new DuelCheckpoint(2, DuelPhase.Main, Side0SetSpells: Slots(Trap(Draw))));
        int hand = opponentTurn.HandFor(0).Count;
        check(opponentTurn.TryQueueNormalPlacement(0, 0, faceDown: false, out _, origin: ActionOrigin.Test) &&
              RunAnswering(opponentTurn, EffectDecisionAnswer.Accept) == 1 &&
              opponentTurn.HandFor(0).Count == hand + 1 && opponentTurn.Graveyard(0).Single().Id == Draw,
            "A10 Normal Trap on event: offered in the opponent's turn and its activation steps run");

        var ownTurn = Duel.FromPartialObservation(0, [Monster(42)], Slots(), Slots(), 8000,
            side0Deck: [Monster(30)], checkpoint: new DuelCheckpoint(3, DuelPhase.Main, Side0SetSpells: Slots(Trap(Draw))));
        check(ownTurn.TryQueueNormalPlacement(0, 0, faceDown: false, out _, origin: ActionOrigin.Test) &&
              RunAnswering(ownTurn, EffectDecisionAnswer.Accept) == 0 && ownTurn.Spells[0, 0] is not null,
            "A10 Normal Trap on event: not offered after its owner's own summon");

        // In its owner's turn a Normal Trap is offered when they attack, before the battle resolves.
        var attacking = Duel.FromPartialObservation(0, [], Slots(Monster(40, 1000)), Slots(), 8000,
            side0Deck: [Monster(30)], checkpoint: new DuelCheckpoint(3, DuelPhase.Battle, Side0SetSpells: Slots(Trap(Draw))));
        int before = attacking.HandFor(0).Count;
        attacking.TryQueueAttack(0, -1, out _, ActionOrigin.Test);
        check(RunAnswering(attacking, EffectDecisionAnswer.Accept) == 1 && attacking.HandFor(0).Count == before + 1 &&
              attacking.Life[1] == 7000, "A10 Normal Trap on own attack: offered to the attacker, then the attack resolves");
    }

    private static void CheckMainPhaseChoices(Action<bool, string> check)
    {
        const ushort ceasefire = 1150, twoPronged = 1005, effectMonster = 427, normalMonster = 1;
        var cease = SetAndWait(ceasefire, Slots(), Slots(Monster(effectMonster), Monster(normalMonster)), out _);
        cease.MonsterFaceDown[1, 0] = cease.DefensePosition[1, 0] = true;
        Activate(cease, check, "reveal");
        check(!cease.MonsterFaceDown[1, 0] && cease.DefensePosition[1, 0] && cease.Life[1] == 8000 - 500,
            "A10 reveal: face-down monsters turn face-up in place; damage counts Effect Monsters by catalog kind");

        // Two-Pronged Attack: two own monsters, then one of the opponent's, each its own pick.
        var chain = SetAndWait(twoPronged, Slots(Monster(46, 1000), Monster(48, 900)), Slots(Monster(47, 1800)), out _);
        Activate(chain, check, "ordered choices");
        int answered = 0;
        while (chain.PendingCardChoice is { } choice && answered < 4)
        {
            chain.TrySubmitCardChoice(choice, choice.Options[0].Target, out _, ActionOrigin.Test);
            Drain(chain.Actions);
            answered++;
        }
        check(answered == 3 && chain.Monsters[0, 0] is null && chain.Monsters[0, 1] is null && chain.Monsters[1, 0] is null,
            "A10 ordered choices: each pick applies its own step in order");
    }

    // A card-class OnSentToGraveyard recruit opens the shared Deck → Field selection.
    private static void CheckBattleRecruit(Action<bool, string> check)
    {
        const ushort recruiter = 1123; // BattleRecruiter(Dark)
        Card Dark(ushort id, int attack) => new(id, id, $"Dark {id}", "", (2u << 29) | (1u << 20) | (4u << 25) | ((uint)attack / 10 << 9));
        var duel = Duel.FromPartialObservation(1, [], Slots(Dark(recruiter, 800)), Slots(Monster(40, 1000)), 8000,
            side0Deck: [Monster(50, 1000), Dark(51, 1600), Dark(52, 1200)],
            checkpoint: new DuelCheckpoint(2, DuelPhase.Battle));
        duel.TryQueueAttack(0, 0, out _, ActionOrigin.Test);
        Drain(duel.Actions);
        var request = duel.PendingCardSelection;
        check(request is { FromCardEffect: true, Owner: 0 } && request.EligibleCards.Select(c => c.Card.Id).SequenceEqual(new ushort[] { 52 }),
            "A10 recruit: battle loss opens the Deck selection with only the card's eligible monsters");
        check(request is not null && duel.UsesZoneChoice(request) &&
              duel.TrySubmitZoneChoice(request, [request.EligibleCards[0].SourceIndex], out _, ActionOrigin.Test),
            "A10 recruit: the card-class Deck choice admits the pick");
        Drain(duel.Actions);
        check(Enumerable.Range(0, 5).Any(slot => duel.Monsters[0, slot]?.Id == 52) && duel.DeckCount(0) == 2,
            "A10 recruit: the chosen monster is Special Summoned from the Deck");
    }

    // P2 places a monster from hand in Main Phase; P1 holds a Trap Set on an earlier turn.
    private static Duel PlacementFixture(ushort trap, Card[] hand, Card[]? deck = null) =>
        Duel.FromPartialObservation(1, hand, Slots(), Slots(), 8000, side1Deck: deck,
            checkpoint: new DuelCheckpoint(2, DuelPhase.Main, Side0SetSpells: Slots(Trap(trap))));

    private static void CheckSummonEvents(Action<bool, string> check)
    {
        var set = PlacementFixture(RevealOnSet, [Monster(42)]);
        check(set.TryQueueNormalPlacement(0, 0, faceDown: true, out _, origin: ActionOrigin.Test) &&
              RunAnswering(set, EffectDecisionAnswer.Accept) == 1, "A10 Set event: the opponent's Set asks the Trap owner");
        check(!set.MonsterFaceDown[1, 0] && !set.DefensePosition[1, 0] && set.Graveyard(0).Single().Id == RevealOnSet,
            "A10 Set event: the Set monster turns face-up in Attack Position");

        var copy = Monster(43, 1500);
        var summon = PlacementFixture(WipeCopiesOnSummon, [copy, copy, Monster(44)], deck: [copy, Monster(45), copy]);
        check(summon.TryQueueNormalPlacement(0, 0, faceDown: false, out _, origin: ActionOrigin.Test) &&
              RunAnswering(summon, EffectDecisionAnswer.Accept) == 1, "A10 summon event: the opponent's summon asks the Trap owner");
        check(summon.Monsters[1, 0]?.Id == 43 && summon.HandFor(1).Single().Id == 44 && summon.DeckCount(1) == 1 &&
              summon.Graveyard(1).Count(card => card.Id == 43) == 3,
            "A10 summon event: same-name copies in hand and Deck go to the Graveyard; the summoned one stays");
    }

    // P1's monster is destroyed in battle; its Set Trap responds and its owner picks the monster to destroy.
    private static void CheckChoice(Action<bool, string> check)
    {
        var duel = AttackFixture(DestroyOnLoss, Slots(Monster(41, 500)));
        duel.TryQueueAttack(0, 0, out _, ActionOrigin.Test);
        PendingCardChoice? opened = null;
        for (int tick = 0; tick < 200 && (duel.Actions.IsBusy || duel.PendingCardChoice is not null); tick++)
        {
            if (duel.Actions.PendingDecision is { Kind: EffectDecisionKind.ActivateCard } decision)
                duel.Actions.SubmitDecision(decision.Id, EffectDecisionAnswer.Accept);
            if (!duel.Actions.IsBusy && duel.PendingCardChoice is { } choice)
            {
                opened = choice;
                check(choice.Owner == 0 && choice.Options.Count == 1 && duel.Monsters[1, 0] is not null &&
                      !duel.TryQueueEndTurn(out _), "A10 choice: the effect pauses with its options and blocks other actions");
                check(!duel.TrySubmitCardChoice(choice, 1, 4, out _) &&
                      duel.TrySubmitCardChoice(choice, choice.Options[0].Target, out _, ActionOrigin.Test),
                    "A10 choice: only a listed option is admitted");
            }
            duel.Actions.Tick();
        }
        check(opened is not null && duel.PendingCardChoice is null && duel.Monsters[1, 0] is null &&
              duel.Graveyard(1).Count == 1 && duel.Graveyard(0).Select(c => c.Id).Order().SequenceEqual(new ushort[] { 41, DestroyOnLoss }.Order()),
            "A10 choice: the effect resumes after the answer and destroys the chosen monster");
    }

    // P2 attacks in Battle Phase; P1 holds a Trap Set on an earlier turn.
    private static Duel AttackFixture(ushort trap, Card?[] defenders) =>
        Duel.FromPartialObservation(1, [], defenders, Slots(Monster(40, 1000)), 8000,
            checkpoint: new DuelCheckpoint(2, DuelPhase.Battle, Side0SetSpells: Slots(Trap(trap))));

    private static ActionTraceEntry[] Respond(Duel duel, int target, bool activate)
    {
        int baseline = duel.Actions.Trace.Count;
        duel.TryQueueAttack(0, target, out _, ActionOrigin.Test);
        AttackWindowFixture.RunToQuestion(duel.Actions);
        if (AttackWindowFixture.Question(duel.Actions) is null) return [];
        if (activate) AttackWindowFixture.ActivateOnly(duel.Actions); else AttackWindowFixture.Pass(duel.Actions);
        Drain(duel.Actions);
        return duel.Actions.Trace.Skip(baseline).Where(entry => entry.Stage == ActionTraceStage.Executed).ToArray();
    }

    private static void CheckAttackResponses(Action<bool, string> check)
    {
        var javelin = AttackFixture(GainOnAttack, Slots());
        var trace = Respond(javelin, -1, activate: true);
        var types = trace.Select(entry => entry.Entry.Command.GetType()).ToList();
        check(javelin.Life[0] == 8000 && javelin.Graveyard(0).Single().Id == GainOnAttack &&
              types.IndexOf(typeof(HealCommand)) is >= 0 and var heal && heal < types.IndexOf(typeof(DamageCommand)),
            "A10 attack response: steps run after payment, then the direct attack continues");

        var mask = AttackFixture(WeakenAttacker, Slots(Monster(41, 500)));
        Respond(mask, 0, activate: true);
        check(mask.Monsters[1, 0] is null && mask.Monsters[0, 0] is not null && mask.Life[1] == 8000 - 200,
            "A10 attack response: battle uses the ATK changed by the response");

        var passed = AttackFixture(WeakenAttacker, Slots());
        Respond(passed, -1, activate: false);
        check(passed.Life[0] == 7000 && passed.Spells[0, 0] is not null,
            "A10 attack response: passing keeps the Trap Set and the attack resolves normally");
    }
}
