using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    static DuelConsoleSession? labSession, liveConsoleSession;
    static DuelConsoleSession? ConsoleSession => labSession ?? liveConsoleSession;
    static float consoleHeight;
    static bool consoleCapturedThisFrame;
    static bool ConsoleCapturesInput => screen == "duel" && (labConsoleOpen || consoleHeight > 0 || consoleCapturedThisFrame);
    static readonly List<string> consoleHistory=[];
    static int consoleHistoryIndex;
    static int consoleScroll;
    const int ConsolePanelHeight=330;

    static bool ConsoleTogglePressed() => Raylib.IsKeyPressed(KeyboardKey.Apostrophe) ||
        Raylib.IsKeyPressed(KeyboardKey.Grave) || Raylib.IsKeyPressed(KeyboardKey.F10);

    static void ResetConsoleLog()
    {
        labInput="";labLog.Clear();consoleHistory.Clear();consoleHistoryIndex=0;consoleScroll=0;
        labTraceCursor=0;labLastWaiting="";
        labWallClock.Restart();labLastProgressMs=labLastStallMs=0;
    }

    static void ReadDuelConsoleToggle()
    {
        consoleCapturedThisFrame=false;
        bool toggle=ConsoleTogglePressed();
        bool close=labConsoleOpen && Raylib.IsKeyPressed(KeyboardKey.Escape);
        if(!toggle&&!close)return;
        consoleCapturedThisFrame=true;
        if(labConsoleOpen)labConsoleOpen=false;
        else
        {
            if(ConsoleSession is null)
            {
                // Attach the console to the existing action queue.
                liveConsoleSession=DuelConsoleSession.Attach(duel,cards:cards);
                queuedDuel=liveConsoleSession.Queue;
                labStatus=DuelScriptStatus.Completed;
                ResetConsoleLog();
                labTraceCursor=queuedDuel.Trace.Count;
                LabLog("Live duel console. CPU input paused while open. Type help.");
            }
            labConsoleOpen=true;
        }
        // Discard the toggle character; never insert it into a command.
        while(Raylib.GetCharPressed()>0) { }
    }
    static DuelConsoleScript? labScript;
    static string[]? labOriginalLines;
    static DuelScriptStatus labStatus;
    static bool labConsoleOpen;
    static string labInput="";
    static readonly List<string> labLog=[];
    static int labTraceCursor;
    static string labLastWaiting="";
    static readonly System.Diagnostics.Stopwatch labWallClock = new();
    static long labLastProgressMs, labLastStallMs;

    static void StartConsoleLab(string[]? lines)
    {
        duel=DuelConsoleSession.EmptyLabDuel();
        // Reuse the fixed near/far board perspective and both hands; the CPU
        // controller is never stepped while labSession exists.
        cpuOpponent=new(1);
        cpuBlocked=false;
        ResetDuelPresentation();
        labSession=new DuelConsoleSession(duel,new AppActionPresentationGate(),cards);
        queuedDuel=labSession.Queue;
        labOriginalLines=lines;
        labScript=lines is null ? null : new(labSession,lines);
        labStatus=lines is null ? DuelScriptStatus.Completed : DuelScriptStatus.Advanced;
        labConsoleOpen=lines is null;
        ResetConsoleLog();
        message="Laboratory: apostrophe/F10 console; no CPU.";
        LabLog(message);
    }

    // Exercise the real App phase driver without loading DAT or opening
    // a raylib window. This is the regression for the first-frame deck-out.
    static int CheckConsoleStartup()
    {
        if (SelectPresentationStyle([]).GetType() != typeof(DuelLookAndFeel) || SelectPresentationStyle([]).UpdatesPerSecond != 30 ||
            SelectPresentationStyle(["--fast"]) is not FastLookAndFeel ||
            SelectPresentationStyle(["--fast"]).UpdatesPerSecond != 60 ||
            SelectPresentationStyle(["--classic"]).GetType() != typeof(DuelLookAndFeel) ||
            SelectPresentationStyle(["--instant", "--fast"]) is not InstantLookAndFeel ||
            SelectPresentationStyle(["--mute-joey"]).PlayJoeyVoice ||
            SelectPresentationStyle(["--enhanced"]) is not Joey.LookAndFeel.Enhanced.EnhancedLookAndFeel ||
            SelectPresentationStyle(["--enhanced"]).UpdatesPerSecond != 60 ||
            SelectPresentationStyle(["--fast", "--enhanced"]) is not Joey.LookAndFeel.Enhanced.EnhancedLookAndFeel ||
            SelectPresentationStyle(["--enhanced", "--mute-joey"]).PlayJoeyVoice)
        {
            Console.Error.WriteLine("Presentation CLI profile regression.");
            return 1;
        }
        StartConsoleLab(null);
        var session = labSession!;
        string before = session.Execute("state").Message;
        for (int i = 0; i < 120; i++) AdvanceDuelPhases(TimeSpan.FromMilliseconds(17));
        if (duel.GameOver || PhaseBusy || session.Queue.IsBusy ||
            session.Queue.Trace.Count != 0 || session.Execute("state").Message != before ||
            displayedTurn != duel.Turn || displayedPhase != LogicalPhase())
        {
            Console.Error.WriteLine("Laboratory startup mutated state or blocked the scheduler.");
            return 1;
        }

        // Hotseat and CPU duels always start with the typed queue.
        if (!CheckQueuedAutomaticDraw(new DuelLookAndFeel()) ||
            !CheckQueuedAutomaticDraw(new InstantLookAndFeel()))
        {
            Console.Error.WriteLine("Queued automatic draw phase regression failed.");
            return 1;
        }
        if (!CheckQueuedCombatPresentation())
        {
            Console.Error.WriteLine("Queued player and console combat presentation regression failed.");
            return 1;
        }
        if (!CheckQueuedCpuAttack(targeted: false) || !CheckQueuedCpuAttack(targeted: true))
        {
            Console.Error.WriteLine("Queued CPU combat presentation regression failed.");
            return 1;
        }
        if (!CheckBanishSummonSelection())
        {
            Console.Error.WriteLine("Queued inherent summon selection regression failed.");
            return 1;
        }
        if (!CheckRitualBoardSelection())
        {
            Console.Error.WriteLine("Queued Ritual board selection regression failed.");
            return 1;
        }
        if (!CheckQueuedSummonResponse())
        {
            Console.Error.WriteLine("Queued summon response presentation regression failed.");
            return 1;
        }
        if (!CheckSpellActivationPresentation())
        {
            Console.Error.WriteLine("Queued spell reaction or graveyard presentation regression failed.");
            return 1;
        }
        Console.WriteLine("Laboratory, queued draw, combat, summons, spell reactions and graveyard travel passed.");
        return 0;
    }

    static bool CheckSpellActivationPresentation()
    {
        var spell = new Card(342, 342, "Sparks", "", 22u << 20);
        var elapsed = TimeSpan.FromMilliseconds(17);
        foreach (bool fromSet in new[] { false, true })
        {
            ActionTraceEntry[]? baseline = null;
            foreach (DuelLookAndFeel style in new DuelLookAndFeel[]
                     { new InstantLookAndFeel(), new(), new FastLookAndFeel(), new SilentLookAndFeel() })
            {
                duel = Duel.FromPartialObservation(0, fromSet ? [] : [spell],
                    new Card?[5], new Card?[5], 8000,
                    checkpoint: new(3, DrawTaken: true,
                        Side0SetSpells: fromSet ? [spell, null, null, null, null] : null));
                cpuOpponent = null;
                cpuBlocked = false;
                presentation.SetStyle(style);
                ResetDuelPresentation();
                displayedTurn = duel.Turn;
                displayedPhase = LogicalPhase();
                var queue = duel.ConfigureActionQueue(new AppActionPresentationGate());
                queuedDuel = queue;
                SynchronizeHand(0, duel.HandFor(0), 0);
                DuelZone sourceZone = fromSet ? DuelZone.SpellTrap : DuelZone.Hand;
                if (!duel.TryCaptureCardTarget(0, sourceZone, 0, out var source) ||
                    !duel.TryQueueActivation(0, fromSet, out _)) return false;

                var stages = new List<string>();
                for (int frame = 0; frame < 600 && queue.IsBusy; frame++)
                {
                    bool advanceEffects = CanPlayCardEffects;
                    if (!AdvanceLiveActivationReaction(elapsed)) AdvanceSpellActivation(elapsed);
                    if (advanceEffects) AdvanceCardEffects(elapsed);
                    AdvanceQueuedDuel();
                    AdvanceLifePresentation(elapsed);
                    string? stage = playerActivationReaction ? "Reaction" :
                        activationReactionPending && activation.Current?.Kind == ActivationStage.Glow ? null :
                        activation.Current?.Kind.ToString();
                    // The chain resolves first (the callback's damage, native 43), then the resolved Spell travels.
                    if (cardEffects.Current?.Kind is GraveyardTravel)
                    {
                        if (stage is not null || VisibleGraveCount(0) != 0 || VisibleGraveCount(1) != 0 ||
                            duel.Spells[0, 0] is not null || duel.Life[1] != 7800)
                            return false;
                        stage = "Graveyard";
                    }
                    if (stage is not null && (stages.Count == 0 || stages[^1] != stage)) stages.Add(stage);
                }
                string[] expected = style.PlayAnimations
                    ? [fromSet ? "Reveal" : "Travel", "Reaction", "Glow", "Graveyard"] : [];
                if (queue.IsBusy || cpuBlocked || !stages.SequenceEqual(expected) ||
                    duel.Life[1] != 7800 || VisibleGraveCount(0) != 1 ||
                    !duel.TryCaptureCardTarget(0, DuelZone.Graveyard, 0, out var arrival) ||
                    arrival.Occurrence != source.Occurrence)
                    return false;
                baseline ??= queue.Trace.ToArray();
                if (!queue.Trace.SequenceEqual(baseline)) return false;
            }
        }
        return true;
    }

    static bool CheckQueuedSummonResponse()
    {
        var monster = new Card(24, 24, "Summon fixture", "", (3u << 20) | (4u << 25) | (140u << 9));
        var trap = new Card(120, 1002, "Trap Hole", "", 21u << 20);
        var elapsed = TimeSpan.FromMilliseconds(17);

        foreach (DuelLookAndFeel style in new DuelLookAndFeel[] { new(), new InstantLookAndFeel() })
        foreach (bool flip in new[] { false, true })
        foreach (bool pass in new[] { false, true })
        {
            Card?[] monsters = flip ? [null, null, monster, null, null] : new Card?[5];
            duel = Duel.FromPartialObservation(1, [monster], new Card?[5], monsters, 8000,
                checkpoint: new(2, DrawTaken: true, Side0SetSpells: [trap, null, null, null, null]));
            if (flip) duel.MonsterFaceDown[1, 2] = duel.DefensePosition[1, 2] = true;
            presentation.SetStyle(style);
            ResetDuelPresentation();
            labSession = new DuelConsoleSession(duel, new AppActionPresentationGate());
            var queue = labSession.Queue;
            queuedDuel = queue;
            AdvanceDuelPhases(elapsed);

            // Stops at an unanswered question; an answered one is consumed by the next Tick.
            void Advance(bool answered = false)
            {
                for (int frame = 0; frame < 600 && queue.IsBusy && (answered || queue.PendingDecision is null); frame++)
                {
                    // Field poses carry the seated flip (V43) that the Flip Summon waits for.
                    AdvanceFieldPoses(elapsed);
                    AdvanceSpellActivation(elapsed);
                    if (CanPlayCardEffects) AdvanceCardEffects(elapsed);
                    AdvanceDuelPhases(elapsed);
                    AdvanceCpuDuel(elapsed);
                    AdvanceQueuedDuel();
                    AdvanceLifePresentation(elapsed);
                }
            }

            if (!labSession.Execute(flip ? "flip 2" : "summon 0 2").Enqueued) return false;
            Advance();
            // The native window: one "activate a card?" question naming the Set Trap.
            if (queue.PendingDecision is not { Kind: EffectDecisionKind.ActivateCard, Choices: [var choice] } offer ||
                offer.Prompt?.Event != (flip ? ActivationPromptEvent.FlipSummoned : ActivationPromptEvent.Summoned) ||
                !queue.SubmitDecision(offer.Id, pass ? EffectDecisionAnswer.Decline : EffectDecisionAnswer.Accept,
                    pass ? null : choice) ||
                duel.Spells[0, 0] != trap || duel.Monsters[1, 2] != monster)
                return false;
            Advance(answered: true);
            if (queue.IsBusy || queue.Fault is not null ||
                (pass ? duel.Spells[0, 0] != trap || duel.Monsters[1, 2] != monster :
                    !duel.Graveyard(0).SequenceEqual([trap]) || !duel.Graveyard(1).SequenceEqual([monster])))
                return false;
        }
        return true;
    }

    static bool CheckQueuedAutomaticDraw(DuelLookAndFeel style)
    {
        Card card = new(24, 24, "Draw fixture", "", (3u << 20) | (4u << 25));
        Card inert = new(25, 25, "Inert CPU fixture", "", 22u << 20);
        int handLimit = Duel.EndTurnHandLimit;
        duel = Duel.FromPartialObservation(0, Enumerable.Repeat(card, handLimit).ToArray(),
            new Card?[5], new Card?[5], 8000,
            side0Deck: [card], side1Deck: [inert]);
        cpuOpponent = new(1);
        cpuBlocked = false;
        presentation.SetStyle(style);
        StartDuelPresentation();
        if (queuedDuel is not { } queue) return false;
        var elapsed = TimeSpan.FromMilliseconds(17);

        void AdvanceFrame()
        {
            AdvanceCardEffects(elapsed);
            AdvanceDuelPhases(elapsed);
            AdvanceQueuedDuel();
            // As the live frame loop does: LP and the native command pacing (NativeCommandPacing) advance here.
            AdvanceLifePresentation(elapsed);
        }

        void AdvancePhases()
        {
            for (int i = 0; i < 500 && (PhaseBusy || queue.IsBusy); i++) AdvanceFrame();
        }

        bool Failed(string stage)
        {
            Console.Error.WriteLine($"Automatic draw {style.GetType().Name} failed at {stage}. " +
                $"Turn {duel.Turn}, display {displayedPhase}, updates {phaseUpdates}, " +
                $"hand {duel.Hand.Count}, queued {queue.IsBusy}, motion {MotionBusy}, message {message}");
            return false;
        }

        AdvanceDuelPhases(elapsed);
        // The draw follows the Draw notice's hold (004812B0), as the original's 0x61 follows 0x50.
        if (queuedTurnDraw == style.PlayAnimations || displayedPhase != DuelPhaseDisplay.Draw)
            return Failed("notice before draw");
        for (int i = 0; i < 200 && !queuedTurnDraw; i++) AdvanceDuelPhases(elapsed);
        if (!queuedTurnDraw || duel.Hand.Count != handLimit || displayedPhase != DuelPhaseDisplay.Draw)
            return Failed("admission");
        AdvanceQueuedDuel();
        // The draw batch goes on with the Standby opening (native 0x51) after the draw itself.
        bool drawCompleted = queue.Trace.Any(item => item.Stage == ActionTraceStage.Completed && item.Entry.Command is TurnDrawCommand);
        if (duel.Hand.Count != handLimit + 1 || !queue.IsBusy || drawCompleted == style.PlayAnimations)
            return Failed("execution");
        if (style.PlayAnimations)
        {
            if (!CardEffectsBusy || queue.Active?.Command is not TurnDrawCommand)
                return Failed("transfer");
            AdvanceFrame();
            if (displayedPhase != DuelPhaseDisplay.Draw || duel.Hand.Count != handLimit + 1)
                return Failed("gate");
        }
        AdvancePhases();
        if (PhaseBusy || queue.IsBusy || duel.Hand.Count != handLimit + 1 || displayedPhase != DuelPhaseDisplay.Main1 ||
            !TryChooseDuelPhase(DuelPhaseDisplay.End) || displayedPhase != DuelPhaseDisplay.Main1)
            return Failed("first Main Phase");
        AdvancePhases();
        if (PhaseBusy || queue.IsBusy || displayedPhase != DuelPhaseDisplay.End || !duel.HasQueuedEndDiscard ||
            duel.PendingEndDiscards != 1 || duel.ActivePlayer != 0) return Failed("End Phase");
        UseHandAction(handLimit);
        if (!queue.IsBusy || duel.Hand.Count != handLimit + 1) return Failed("discard admission");
        AdvancePhases();
        if (PhaseBusy || queue.IsBusy || duel.ActivePlayer != 1 || duel.Hand.Count != 1 ||
            duel.HandFor(0).Count != handLimit) return Failed("second Main Phase");
        // Without an attacker the CPU is not offered the Battle Phase (A11 rule): it ends the turn.
        if (cpuOpponent.Step(duel) is { Action: not CpuAction.EndTurn } endStep)
            return Failed($"CPU End Phase admission ({endStep.Action}: {endStep.Message})");
        AdvancePhases();
        var draws = queue.Trace.Where(item => item.Stage == ActionTraceStage.Completed &&
            item.Entry.Command is TurnDrawCommand).Select(item => item.Entry.Origin);
        int cpuPhases = queue.Trace.Count(item => item.Stage == ActionTraceStage.Completed &&
            item.Entry.Origin == ActionOrigin.Cpu && item.Entry.Command is ChangeBattlePhaseCommand or EndTurnCommand &&
            item.Result?.Outcome == CommandOutcome.Applied);
        if (duel.Winner != 1 || queue.IsBusy || cpuBlocked || cpuPhases != 1 ||
            !draws.SequenceEqual(new[] { ActionOrigin.Player, ActionOrigin.Cpu, ActionOrigin.Player }))
            return Failed("deck out");
        return true;
    }

    // The real App gate and existing sword cue run without loading DAT or
    // creating a window. No claim about pixel fidelity from this regression.
    static bool CombatFailed(int stage, int side, bool targeted, bool playerInput, DuelLookAndFeel style)
    {
        Console.Error.WriteLine($"Combat presentation {style.GetType().Name} failed at stage {stage} (side {side}, " +
            $"targeted {targeted}, player input {playerInput}): turn {duel.Turn}, LP {duel.Life[0]}/{duel.Life[1]}, " +
            $"queue busy {queuedDuel?.IsBusy}, active {queuedDuel?.Active?.Command.GetType().Name}, cue {attackCue is not null}, " +
            $"blocked {cpuBlocked}, message {message}");
        return false;
    }

    // Same commands (all scalar arguments), stages and results: a profile changes durations, never results. A command
    // record may hold a list (the rest of a response window), which record equality compares by reference; its
    // ToString prints scalars and names the list type, so compare the printed records.
    static bool SameTrace(IEnumerable<ActionTraceEntry> a, IEnumerable<ActionTraceEntry> b)
    {
        static string Key(ActionTraceEntry entry) =>
            $"{entry.Entry.Sequence}:{entry.Entry.Command}:{entry.Entry.Origin}:{entry.Stage}:{entry.Result}";
        return a.Select(Key).SequenceEqual(b.Select(Key));
    }

    static bool CheckQueuedCombatPresentation()
    {
        var elapsed = TimeSpan.FromMilliseconds(17);
        foreach (int side in new[] { 0, 1 })
        foreach (var (targeted, playerInput) in new[] { (false, false), (true, false), (false, true), (true, true) })
        {
            ActionTraceEntry[]? reference = null;
            foreach (DuelLookAndFeel style in new DuelLookAndFeel[] { new(), new InstantLookAndFeel() })
            {
                Card attackerCard = new(24, 24, "Attack fixture", "", (3u << 20) | (4u << 25) | (140u << 9));
                Card defenderCard = new(1351, 1351, "Defense fixture", "", (3u << 20) | (4u << 25) | (100u << 9));
                Card?[] attackers = [null, null, attackerCard, null, null];
                Card?[] defenders = targeted ? [null, null, null, defenderCard, null] : new Card?[5];
                if (targeted)
                {
                    attackers[0] = attackerCard;
                    defenders[1] = defenderCard;
                }
                // Start on turn 2, then advance legally to turn 3 for the near-side case.
                int enemy = 1 - side;
                duel = Duel.FromPartialObservation(1, [], side == 0 ? attackers : defenders,
                    side == 1 ? attackers : defenders, 8000);
                cpuOpponent = new(1);
                cpuBlocked = false;
                presentation.SetStyle(style);
                ResetDuelPresentation();
                labSession = new DuelConsoleSession(duel, new AppActionPresentationGate());
                var queue = labSession.Queue;
                queuedDuel = queue;
                AdvanceDuelPhases(elapsed);
                if (side == 0)
                {
                    if (!labSession.Execute("turn end").Enqueued) return CombatFailed(1, side, targeted, playerInput, style);
                    for (int frame = 0; frame < 120 && queue.IsBusy; frame++)
                    {
                        AdvanceDuelPhases(elapsed);
                        AdvanceQueuedDuel();
                    }
                    AdvanceDuelPhases(elapsed);
                    if (queue.IsBusy || duel.ActivePlayer != side || duel.Turn != 3) return CombatFailed(2, side, targeted, playerInput, style);
                }
                if (!labSession.Execute("battle begin").Enqueued) return CombatFailed(3, side, targeted, playerInput, style);
                AdvanceQueuedDuel();
                AdvanceDuelPhases(elapsed);
                if (queue.IsBusy) return CombatFailed(4, side, targeted, playerInput, style);
                if (playerInput)
                {
                    attacker = 2;
                    CommitHumanAttack(targeted ? 3 : -1);
                    if (!queue.IsBusy || attackCue is not null || duel.Life[enemy] != 8000) return CombatFailed(5, side, targeted, playerInput, style);
                }
                else if (!labSession.Execute(targeted ? "attack 2 3" : "attack 2 direct").Enqueued)
                    return CombatFailed(6, side, targeted, playerInput, style);
                AdvanceQueuedDuel();
                if (duel.Life[enemy] != 8000 || targeted && duel.Monsters[enemy, 3] is null)
                    return CombatFailed(7, side, targeted, playerInput, style);
                if (style.PlayAnimations)
                {
                    if (attackCue is not { } cue || cue.AlreadyAimed != (playerInput && targeted && side == 0) ||
                        cue.Target != (targeted ? NativeDuelLayout.MonsterCenter(3, enemy == 0) : NativeAttackFrame.DirectTarget(side == 0)) ||
                        queue.Active?.Command is not (DeclareDirectAttackCommand or DeclareTargetedAttackCommand))
                        return CombatFailed(8, side, targeted, playerInput, style);
                    // Without advancing the clock, repeated gate checks must
                    // neither restart the cue nor allow destruction/damage.
                    for (int i = 0; i < 4; i++) AdvanceQueuedDuel();
                    if (!ReferenceEquals(cue, attackCue) || attackUpdates != 0 ||
                        duel.Life[enemy] != 8000 || targeted && duel.Monsters[enemy, 3] is null)
                        return CombatFailed(9, side, targeted, playerInput, style);
                }
                else if (attackCue is not null) return CombatFailed(10, side, targeted, playerInput, style);

                for (int frame = 0; frame < 600 && queue.IsBusy; frame++)
                {
                    if (CanPlayCardEffects) AdvanceCardEffects(elapsed);
                    AdvanceDuelPhases(elapsed);
                    AdvanceCpuDuel(elapsed);
                    AdvanceQueuedDuel();
                    AdvanceLifePresentation(elapsed);
                }
                if (queue.IsBusy || cpuBlocked || attackCue is not null || duel.Life[side] != 8000 ||
                    duel.Life[enemy] != (targeted ? 7600 : 6600) ||
                    targeted && (duel.Monsters[enemy, 3] is not null || duel.Graveyard(enemy).Count != 1 ||
                        duel.Monsters[side, 0] != attackerCard || duel.Monsters[enemy, 1] != defenderCard))
                    return CombatFailed(11, side, targeted, playerInput, style);
                var trace = queue.Trace.ToArray();
                if (playerInput && !trace.Any(entry => entry.Stage == ActionTraceStage.Completed &&
                    entry.Entry.Command is (DeclareDirectAttackCommand or DeclareTargetedAttackCommand) &&
                    entry.Entry.Origin == ActionOrigin.Player &&
                    entry.Result?.Outcome == CommandOutcome.Applied)) return CombatFailed(12, side, targeted, playerInput, style);
                if (reference is not null && !SameTrace(trace, reference))
                    return CombatFailed(13, side, targeted, playerInput, style);
                reference = trace;
            }
        }
        return true;
    }

    static bool CheckQueuedCpuAttack(bool targeted)
    {
        Card card = new(24, 24, "CPU attack fixture", "", (3u << 20) | (4u << 25) | (140u << 9));
        Card defender = new(1351, 1351, "CPU defense fixture", "", (3u << 20) | (4u << 25) | (100u << 9));
        Card other = new(24, 24, "Other monster fixture", "", (3u << 20) | (4u << 25) | (200u << 9));
        Card?[] enemies = targeted ? [null, other, null, defender, null] : new Card?[5];
        Duel Setup() => Duel.FromPartialObservation(1, [], enemies,
            [null, null, card, null, null], 8000,
            checkpoint: new(2, DuelPhase.Battle, DrawTaken: true));

        bool Failed(string stage)
        {
            Console.Error.WriteLine($"Queued CPU attack (targeted={targeted}) failed at {stage}.");
            return false;
        }

        var headless = Setup();
        var headlessQueue = headless.Actions;
        if (new CpuDuelController(1).Step(headless).Action != CpuAction.Attack)
            return Failed("headless admission");
        for (int tick = 0; tick < 10 && headlessQueue.IsBusy; tick++) headlessQueue.Tick();
        if (headlessQueue.IsBusy || headless.Life[0] != (targeted ? 7600 : 6600) ||
            targeted && (headless.Graveyard(0).Count != 1 || headless.Monsters[0, 1] != other))
            return Failed("headless result");

        var elapsed = TimeSpan.FromMilliseconds(17);
        foreach (DuelLookAndFeel style in new DuelLookAndFeel[] { new(), new InstantLookAndFeel() })
        {
            duel = Setup();
            cpuOpponent = new(1);
            cpuBlocked = false;
            cpuDelay = TimeSpan.Zero;
            presentation.SetStyle(style);
            ResetDuelPresentation();
            displayedTurn = duel.Turn;
            displayedPhase = LogicalPhase();
            var queue = duel.ConfigureActionQueue(new AppActionPresentationGate());
            queuedDuel = queue;

            AdvanceCpuDuel(elapsed);
            if (!queue.IsBusy || attackCue is not null || duel.Life[0] != 8000) return Failed("App admission or early damage");
            AdvanceQueuedDuel();
            if (duel.Life[0] != 8000) return Failed("App admission or early damage");
            if (style.PlayAnimations)
            {
                if (attackCue is not { AlreadyAimed: false, NearSide: false } cue ||
                    queue.Active?.Command is not (DeclareDirectAttackCommand or DeclareTargetedAttackCommand)) return Failed("cue start");
                for (int tick = 0; tick < 4; tick++) AdvanceQueuedDuel();
                if (!ReferenceEquals(cue, attackCue) || attackUpdates != 0 || duel.Life[0] != 8000)
                    return Failed("cue observed twice or damage before gate");
            }
            else if (attackCue is not null) return Failed("Instant cue");

            bool sawFloatingDamage = false;
            for (int frame = 0; frame < 600 && queue.IsBusy; frame++)
            {
                if (CanPlayCardEffects) AdvanceCardEffects(elapsed);
                AdvanceDuelPhases(elapsed);
                AdvanceCpuDuel(elapsed);
                AdvanceQueuedDuel();
                AdvanceLifePresentation(elapsed);
                if (lifeDisplays[0].PendingDelta != 0)
                {
                    sawFloatingDamage = true;
                    if (lifeDisplays[0].AnchorSlot != (targeted ? 3 : -1))
                        return Failed("floating damage anchor");
                }
            }
            if (sawFloatingDamage != style.PlayAnimations) return Failed("floating damage visibility");
            if (queue.IsBusy || cpuBlocked || attackCue is not null || !duel.Life.SequenceEqual(headless.Life) ||
                cpuOpponent.ActionsThisTurn != 1 || !SameTrace(queue.Trace, headlessQueue.Trace) ||
                !duel.Graveyard(0).SequenceEqual(headless.Graveyard(0)))
                return Failed($"App result and trace parity in {style.GetType().Name} (busy {queue.IsBusy}, blocked {cpuBlocked}, " +
                    $"cue {attackCue is not null}, LP {duel.Life[0]}/{duel.Life[1]} vs {headless.Life[0]}/{headless.Life[1]}, " +
                    $"actions {cpuOpponent.ActionsThisTurn}, trace {SameTrace(queue.Trace, headlessQueue.Trace)})");
        }
        return true;
    }

    static void LabLog(string text)
    {
        if(string.IsNullOrWhiteSpace(text)) return;
        Console.WriteLine(text);
        labLog.AddRange(text.Split('\n'));
        if(labLog.Count>100) labLog.RemoveRange(0,labLog.Count-100);
    }

    static void AdvanceConsoleLab()
    {
        if(ConsoleSession is not { } session) return;
        var trace=session.Queue.Trace;
        for(int i=labTraceCursor;i<trace.Count;i++)
        {
            var entry=trace[i];
            if(entry.Stage==ActionTraceStage.Executed)
                LabLog($"{entry.Entry.Sequence}: {entry.Entry.Command.GetType().Name} {entry.Result?.Outcome} {entry.Result?.Detail}");
            if(labSession is not null && (entry.Stage is ActionTraceStage.Started or ActionTraceStage.Completed))
                Console.WriteLine($"[lab timing] ms={labWallClock.ElapsedMilliseconds} seq={entry.Entry.Sequence} stage={entry.Stage} command={entry.Entry.Command.GetType().Name}");
        }
        long now=labWallClock.ElapsedMilliseconds;
        if(labTraceCursor!=trace.Count || visualReviewPaused || session.HasPendingChoice)
            labLastProgressMs=labLastStallMs=now;
        labTraceCursor=trace.Count;
        bool scriptRunning=labScript is not null && labStatus is not (DuelScriptStatus.Completed or DuelScriptStatus.Failed);
        if(labSession is not null && (scriptRunning || session.Queue.IsBusy) && !visualReviewPaused && !session.HasPendingChoice &&
            now-labLastProgressMs>=5000 && now-labLastStallMs>=5000)
        {
            labLastStallMs=now;
            Console.WriteLine($"[lab wait] ms={now} idleMs={now-labLastProgressMs} active={session.Queue.Active?.Sequence} pending={session.Queue.PendingCount} motion={MotionBusy} phase={PhaseBusy} flight={flight is not null} attack={attackCue is not null} activation={ActivationBusy} cardEffects={CardEffectsBusy} life={LifePresentationBusy} blocked={cpuBlocked} fault={session.Queue.Fault is not null}");
        }
        if(labScript is not { } script || labStatus is DuelScriptStatus.Completed or DuelScriptStatus.Failed ||
            visualReviewPaused || MotionBusy || PhaseBusy) return;
        var step=script.Advance();
        labStatus=step.Status;
        if(step.Status==DuelScriptStatus.WaitingForDecision)
        {
            if(labLastWaiting!=step.Message) LabLog(step.Message);
            labLastWaiting=step.Message;
            return;
        }
        labLastWaiting="";
        if(step.Line is int n)
        {
            labLastProgressMs=labLastStallMs=now;
            LabLog($"[script line {n}]");
        }
        LabLog(step.Message);
        if(step.Status is DuelScriptStatus.Completed or DuelScriptStatus.Failed)
            message=step.Status==DuelScriptStatus.Completed ? "Laboratory script completed. F10 console." : "Script stopped. F10 for log.";
    }

    // Retractable developer overlay. UI time is independent of native
    // animation speed and of the Core scheduler.
    static void DrawConsoleLab()
    {
        if(ConsoleSession is not { } session)return;
        float target=labConsoleOpen?ConsolePanelHeight:0;
        float distance=Math.Clamp(Raylib.GetFrameTime(),0f,0.1f)*1800f;
        consoleHeight=consoleHeight<target?Math.Min(target,consoleHeight+distance):
            Math.Max(target,consoleHeight-distance);
        int height=(int)consoleHeight;
        if(height==0)return;
        int top=height-ConsolePanelHeight;
        Raylib.DrawRectangle(0,top,800,ConsolePanelHeight,new Color(7,15,28,238));
        Raylib.DrawRectangle(0,top+ConsolePanelHeight-2,800,2,Gold);
        Label(labSession is null?"DUEL CONSOLE | LIVE":"DUEL CONSOLE | LAB",12,top+8,16,Gold);
        Label("apostrophe / F10 / Esc",578,top+8,12);
        bool manual=labScript is null || labStatus is DuelScriptStatus.Completed or DuelScriptStatus.Failed or DuelScriptStatus.WaitingForDecision;
        if(labConsoleOpen)
        {
            if(Raylib.IsKeyPressed(KeyboardKey.PageUp))consoleScroll=Math.Min(Math.Max(0,labLog.Count-13),consoleScroll+8);
            if(Raylib.IsKeyPressed(KeyboardKey.PageDown))consoleScroll=Math.Max(0,consoleScroll-8);
            if(manual&&Raylib.IsKeyPressed(KeyboardKey.Up)&&consoleHistoryIndex>0)
                labInput=consoleHistory[--consoleHistoryIndex];
            if(manual&&Raylib.IsKeyPressed(KeyboardKey.Down)&&consoleHistoryIndex<consoleHistory.Count)
            {
                consoleHistoryIndex++;
                labInput=consoleHistoryIndex==consoleHistory.Count?"":consoleHistory[consoleHistoryIndex];
            }
            int ch;while((ch=Raylib.GetCharPressed())>0)
                if(manual && ch>=32 && ch<127 && labInput.Length<256) labInput+=(char)ch;
            if(manual && Raylib.IsKeyPressed(KeyboardKey.Backspace) && labInput.Length>0) labInput=labInput[..^1];
            if(manual && Raylib.IsKeyPressed(KeyboardKey.Enter) && labInput.Length>0)
            {
                var line=labInput.Trim();labInput="";
                if(line.Length>0)
                {
                    consoleHistory.Add(line);
                    if(consoleHistory.Count>100)consoleHistory.RemoveAt(0);
                    consoleHistoryIndex=consoleHistory.Count;consoleScroll=0;
                    LabLog("> "+line);
                    string op=line.Split((char[]?)null,2,StringSplitOptions.RemoveEmptyEntries)[0].ToLowerInvariant();
                    bool readOrDecision=op is "state" or "diff" or "trace" or "help" or "choices" or "decision";
                    if(labStatus==DuelScriptStatus.WaitingForDecision && !session.AllowsPendingChoiceInput(line))
                        LabLog("Answer the pending decision before resuming the script.");
                    else if(!readOrDecision && (MotionBusy || PhaseBusy || visualReviewPaused))
                        LabLog("Presentation busy or paused; retry when ready.");
                    else
                    {
                        var result=session.Execute(line);
                        LabLog(result.Message);
                        if(result.Enqueued)ClearDuelSelection();
                    }
                }
            }
        }
        int y=top+34;
        foreach(string line in labLog.Take(Math.Max(0,labLog.Count-consoleScroll)).TakeLast(13))
        {
            string display=line;
            while(display.Length>0 && MeasureLabel(display,14)>776)display=display[..^1];
            Label(display,12,y,14);y+=18;
        }
        string prompt=manual?"> "+labInput:"Script running; F6 pauses presentation.";
        while(prompt.Length>0 && MeasureLabel(prompt,16)>776)prompt=prompt[1..];
        Label(prompt,12,top+278,16,Gold);
        Label($"Queue: {session.Queue.PendingCount} | active: {session.Queue.Active?.Sequence.ToString() ?? "-"} | Up/Down history | PgUp/PgDn log",12,top+306,12);
    }
}
