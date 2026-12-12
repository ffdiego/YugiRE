using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;
using System.Numerics;

static partial class Game
{
    static CpuDuelController? cpuOpponent;
    static bool cpuBlocked;
    static TimeSpan cpuDelay;
    static string duelStartError = "";
    // Replay Mode views the duel from side 1 (00A54E5C&1): the replay timing run sets it so Joey is side 0 there too.
    static int? fixedViewPlayer;
    // Hotseat: one human plays both sides and the view follows the active player. Otherwise the view stays on one side
    // (the local seat online, the side facing the CPU offline) and the human plays at most that side (O04).
    static bool HotSeat => cpuOpponent is null && online is null;
    static int ViewPlayer => fixedViewPlayer ?? (HotSeat ? duel.ActivePlayer : HumanSide ?? 0);
    // The side the human clicks for: none when an online seat is played by a local CPU (--online-cpu).
    static int? HumanSide => HotSeat ? duel.ActivePlayer
        : online is { } match ? (match.LocalCpu ? null : match.Side)
        : 1 - cpuOpponent!.Player;
    static IReadOnlyList<Card> ViewHand => HotSeat ? duel.Hand : duel.HandFor(ViewPlayer);
    static bool HumanChoice => !duel.GameOver && OnlineInputOpen &&
        (HotSeat || CpuDuelController.PendingOwner(duel) is int owner && owner == HumanSide);
    static bool CanPlayTurn => !duel.GameOver && OnlineInputOpen && (HotSeat || duel.ActivePlayer == HumanSide);
    static bool CanPlayMainOrBattle => CanPlayTurn && (HotSeat || !duel.CanDraw);

    sealed record CardFlight(Card Card, bool Hidden, bool Defense, int Player, int Zone, bool Spell,
        Rectangle Origin, Rectangle Destination, bool Field = false);
    static CardFlight? flight;
    // Tribute monsters must disappear before the incoming card's travel.
    // Core already committed the summon; this only delays its visual flight.
    static CardFlight? deferredTributeFlight;
    static readonly PresentationTickClock travelClock = new();
    static int travelUpdate;
    // A hidden defender remains visually face-down until sword contact,
    // although Core has already resolved battle and may have destroyed it.
    sealed record HiddenAttackTarget(Card Card, int Player, int Zone, bool Defense);
    sealed record AttackCue(CardPoint Origin, CardPoint Target, bool NearSide,
        bool AlreadyAimed, HiddenAttackTarget? HiddenTarget);
    static AttackCue? attackCue;
    static readonly PresentationTickClock attackClock = new();
    static int attackUpdates;

    static void StartCpuDuel()
    {
        try
        {
            // Each side gets its own random Deck of implemented cards (RandomDeck); the headless run keeps the starter deck.
            var (deck, fusion) = RandomDeck.Create(playableCards, Random.Shared);
            var (cpuDeck, cpuFusion) = RandomDeck.Create(playableCards, Random.Shared);
            duel = Duel.FromDecks(deck, cpuDeck, Random.Shared.Next(), fusion, cpuFusion);
        }
        catch (InvalidDataException ex)
        {
            duelStartError = ex.Message;
            return;
        }
        duelStartError = "";
        cpuOpponent = new(1);
        cpuBlocked = false;
        cpuDelay = TimeSpan.Zero;
        StartDuelPresentation();
        QueueDuelOpening();
        QueueOpeningDeal();
        QueueInitialExodiaOpening();
        BeginLiveOpeningBust();
        // The main loop opens rock-paper-scissors once the opening hands the screen to the duel.
        pendingJanken = duel.ExodiaWinner is null;
        message = "Your turn.";
    }

    static int RunCpuDuelHeadless()
    {
        int seed = int.TryParse(Environment.GetEnvironmentVariable("YUGIRE_DUEL_SEED"), out int chosen) ? chosen : 1979;
        Duel match;
        if (Environment.GetEnvironmentVariable("YUGIRE_RANDOM_DECK") == "1")
        {
            var random = new Random(seed);
            var (deck0, fusion0) = RandomDeck.Create(playableCards, random);
            var (deck1, fusion1) = RandomDeck.Create(playableCards, random);
            match = Duel.FromDecks(deck0, deck1, seed, fusion0, fusion1);
        }
        else
        {
            var deck = StarterDeck.Create(playableCards);
            var fusion = StarterDeck.CreateFusionDeck(playableCards);
            match = Duel.FromDecks(deck, deck, seed, fusion, fusion);
        }
        // Regression knob: side 1 plays first, set after the build as the App's rock-paper-scissors does.
        if (Environment.GetEnvironmentVariable("YUGIRE_FIRST_PLAYER") == "1") match.ChooseFirstPlayer(1);
        var queue = match.Actions;
        CpuDuelController[] sides = [new(0), new(1)];
        for (int i = 0; i < 5000 && !match.GameOver; i++)
        {
            int owner = CpuDuelController.PendingOwner(match) ?? match.ActivePlayer;
            var step = sides[owner].Step(match);
            Console.WriteLine($"Turn {match.Turn} | P{owner + 1} | {step.Message}");
            if (step.Status != CpuStepStatus.Acted) return 1;
            for (int tick = 0; queue is { IsBusy: true } && tick < 1000; tick++)
            {
                if (queue.PendingDecision is { } decision)
                {
                    var (answer, choice) = CpuDuelController.DecideActivation(match, decision);
                    match.Submit(new DecisionIntent(decision.Id, answer, choice), out _, ActionOrigin.Cpu);
                }
                queue.Tick();
            }
            if (queue is { IsBusy: true })
            {
                Console.Error.WriteLine("Action queue did not finish the CPU step.");
                return 1;
            }
        }
        string result = match.IsDraw ? "Draw" : match.Winner is int winner ? $"P{winner + 1} wins" : "Action limit reached";
        Console.WriteLine($"{result} | Turn {match.Turn} | LP {match.Life[0]}/{match.Life[1]} | Deck {match.DeckCount(0)}/{match.DeckCount(1)} | Seed {seed}");
        return match.GameOver ? 0 : 1;
    }

    /// <param name="onlineQueue">Online, the mirror's queue, already configured by the match client with this App's
    /// gate and without laboratory edits.</param>
    static void StartDuelPresentation(ActionQueue? onlineQueue = null)
    {
        PreloadDuelGraphics();
        ResetDuelPresentation();
        queuedDuel = onlineQueue ?? duel.ConfigureActionQueue(new AppActionPresentationGate(), allowLabEdits: true);
    }

    /// <summary>Queues the duel's UI, sounds and the artwork of every card in it. Nothing loads here: the main
    /// loop pumps the queue a little per frame during Joey's opening speech, and finishes it before the duel
    /// itself shows. Skipped in headless runs (no window, no GPU).</summary>
    static void PreloadDuelGraphics()
    {
        if (!Raylib.IsWindowReady() || graphics.Artwork is null) return;
        var cards = new List<Card>();
        for (int player = 0; player < 2; player++)
        {
            cards.AddRange(duel.DeckSnapshot(player));
            cards.AddRange(duel.HandFor(player));
            cards.AddRange(duel.FusionDeck(player));
            cards.AddRange(duel.Graveyard(player));
            cards.AddRange(duel.Banished(player));
        }
        // Voices and the start sound first: they are needed before the cards are.
        if (duelAudio is { } audio && !duelSoundsQueued)
        {
            duelSoundsQueued = true;
            foreach (string path in DuelAudioPlayer.DuelPreloadPaths())
                graphics.Resources.Enqueue(DatResourceManager.Group.Fixed, () => audio.Preload(path), "duel preload");
        }
        graphics.BeginDuel(cards);
    }

    static bool duelSoundsQueued;

    /// <summary>Per-frame pump of the preload queue. A short budget while Joey speaks (the animation is
    /// frame-paced and must not hitch); anywhere else nothing hides a wait, so it finishes at once.</summary>
    static void PumpResources()
    {
        var resources = graphics.Resources;
        if (resources.Pending == 0) return;
        if (screen is "opening-bust" or "janken" or "janken-wipe") resources.Pump(TimeSpan.FromMilliseconds(2));
        else resources.Complete();
    }

    static void ResetDuelPresentation()
    {
        ResetLiveOpeningBust();
        ResetLiveResultBust();
        ResetLiveJanken();
        screen = "duel";
        labSession = null;
        liveConsoleSession = null;
        labScript = null;
        labConsoleOpen = false;
        consoleHeight = 0;
        consoleCapturedThisFrame = false;
        queuedDuel = null;
        queuedPreviewSource = null;
        queuedSpellDeparture = null;
        ClearDuelSelection();
        StopSpellActivation();
        StopLiveActivationReaction();
        liveReactionScene = 0;
        lastSetReactionTurn = -8;
        ResetCardEffects();
        foreach (var layout in handLayouts) layout.Clear();
        ResetDuelPhases();
        ResetDuelDetail();
        ResetLiveHelp();
        ResetDuelResultNotice();
        flight = null;
        deferredTributeFlight = null;
        visualReviewPaused = false;
        visualReviewStep = false;
        travelClock.Reset();
        hoverClock.Reset();
        foreach (var timeline in fieldAttributeTimelines)
            timeline?.Reset();
        attackCue = null;
        presentation.Clear();
        previousDuelMessage = "";
    }

    static Rectangle ZoneBounds(int player, int zone, bool spell) =>
        CardZoneBounds(spell ? DuelCardZone.Spell : DuelCardZone.Monster, player, zone);

    static Rectangle FieldZoneBounds(int player) => CardZoneBounds(DuelCardZone.Field, player);

    static Rectangle CardZoneBounds(DuelCardZone zone, int player, int slot = 0)
    {
        var center = DuelCardLayout.Center(zone, player == ViewPlayer, slot);
        return new(center.X - NativeDuelLayout.MonsterCardWidth / 2,
            center.Y - NativeDuelLayout.MonsterCardHeight / 2,
            NativeDuelLayout.MonsterCardWidth, NativeDuelLayout.MonsterCardHeight);
    }

    static void BeginFlight(Card card, int player, int zone, Rectangle origin, bool spell, bool hidden, bool field = false)
    {
        if (!presentation.Style.PlayAnimations) return;
        var planned = new CardFlight(card, hidden, !spell && hidden, player, zone, spell, origin,
            ToRectangle(DuelCardLayout.OnBoard(field ? DuelCardZone.Field : spell ? DuelCardZone.Spell : DuelCardZone.Monster,
                player == ViewPlayer, zone, false, hidden).Bounds), field);
        if (!spell && HasQueuedTributesFor(player))
        {
            deferredTributeFlight = planned;
            return;
        }
        travelUpdate = 0;
        travelClock.Reset();
        flight = planned;
    }

    static void ResumeTributeSummonFlight()
    {
        if (deferredTributeFlight is not { } planned) return;
        deferredTributeFlight = null;
        travelUpdate = 0;
        travelClock.Reset();
        flight = planned;
    }

    static bool InFlight(int player, int zone, bool spell, bool field = false) =>
        flight is { } f && (f.Player, f.Zone, f.Spell, f.Field) == (player, zone, spell, field)
        || deferredTributeFlight is { } pending &&
           (pending.Player, pending.Zone, pending.Spell, pending.Field) == (player, zone, spell, field);

    static void DrawFlight()
    {
        if (flight is not { } f) return;
        static CardBounds Bounds(Rectangle rect) => new((int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height);
        var pose=NativePlacementTravel.Sample(Bounds(f.Origin),Bounds(f.Destination),
            f.Player==ViewPlayer,f.Defense,f.Hidden,NativePlacementTravel.MotionSampleUpdate(travelUpdate),effectCosine);
        DrawPlacementTravelCard(f.Card,pose);
    }

    static void DrawPlacementTravelCard(Card card, NativePlacementTravelSample pose)
    {
        var cell=pose.Portrait;
        int width=(int)((long)cell.Width*pose.FaceWidthFixed16>>16);
        if(width<=0)return;
        bool mini=NativeCardRaster.IsNativeMiniDestination(cell.Width,cell.Height);
        Texture2D texture;
        if(pose.FaceDown)
        {
            if(mini&&duelTheme.UsesNativeCardBack)texture=graphics.Texture(DatGraphics.MiniCardBack);
            else if(duelTheme.CardBack is Texture2D back)texture=back;
            else return;
        }
        // --enhanced: the HD face with the same squeezed, rotated rectangle as the DAT image below.
        else if(cardFaces?.TryDraw(card,new Rectangle(cell.X+cell.Width/2,cell.Y+cell.Height/2,width,cell.Height),
            new Vector2(width/2f,cell.Height/2f),pose.AngleIndex*(360f/512),Color.White)==true)return;
        else
        {
            string? name=mini?graphics.Artwork.MiniFor(card):graphics.Artwork.For(card);
            texture=graphics.Texture(DuelArtworkPolicy.Require(card,name,mini));
        }
        // The pose carries native accumulators; the GPU rectangle is the
        // explicit client approximation of 00422A20.
        Raylib.DrawTexturePro(texture,new Rectangle(0,0,texture.Width,texture.Height),
            new Rectangle(cell.X+cell.Width/2,cell.Y+cell.Height/2,width,cell.Height),
            new Vector2(width/2f,cell.Height/2f),pose.AngleIndex*(360f/512),Color.White);
    }

    static HiddenAttackTarget? CaptureHiddenAttackTarget(int defender, int zone)
    {
        if (zone is < 0 or >= NativeDuelLayout.MonsterSlots ||
            !duel.MonsterFaceDown[defender, zone] ||
            duel.Monsters[defender, zone] is not Card card) return null;
        return new(card, defender, zone, duel.DefensePosition[defender, zone]);
    }

    static void BeginAttackCue(int player, int source, int target,
        HiddenAttackTarget? hiddenTarget = null, bool? alreadyAimed = null)
    {
        if (!presentation.Style.PlayAnimations) return;
        bool near = player == ViewPlayer;
        var from = NativeAttackFrame.SwordAnchor(source, near);
        var to = target >= 0 ? NativeDuelLayout.MonsterCenter(target, !near) : NativeAttackFrame.DirectTarget(near);
        attackClock.Reset();
        attackUpdates = 0;
        PlayDuelSound(DuelSoundCue.Attack);
        attackCue = new(from, to, near, alreadyAimed ?? (target >= 0 && (HotSeat || player == HumanSide)), hiddenTarget);
    }

    static bool IsHiddenAttackTargetBeforeImpact(int player, int zone) =>
        attackCue?.HiddenTarget is { } target &&
        attackUpdates < NativeAttackFrame.ImpactStartUpdate &&
        target.Player == player && target.Zone == zone;

    static void DrawHiddenAttackTargetBeforeImpact()
    {
        // The sword reaches the defender at t=0x100 (update 16). The
        // underlying Core monster may already be face-up or destroyed, so
        // cover it with the captured back until contact. CardEffects draws
        // before this overlay; do not leak a queued destruction reveal.
        if (attackCue?.HiddenTarget is not { } target ||
            attackUpdates >= NativeAttackFrame.ImpactStartUpdate) return;
        var geometry = DuelCardLayout.OnBoard(DuelCardZone.Monster,
            target.Player == ViewPlayer, target.Zone, target.Defense, faceDown: true);
        DrawDuelCard(target.Card, geometry);
    }

    static void DrawAttackCue()
    {
        if (attackCue is not { } cue) return;
        var frame = NativeAttackFrame.Sample(attackUpdates, cue.Origin, cue.Target, cue.NearSide, effectCosine,
            cue.AlreadyAimed);
        if (frame.ImpactScaleFixed16 > 0)
            DrawDeclaredAttackStamp(DatGraphics.AttackImpact, frame.Position, 0, frame.ImpactScaleFixed16, frame.Opacity);
        DrawDeclaredAttackStamp(frame.PartialSword ? DatGraphics.AttackSwordPartial : DatGraphics.AttackSword,
            frame.Position, frame.RotationIndex, 0x10000, frame.Opacity);
    }

    // Use the native integer geometry validated by recipe 54 for the declared
    // attack. Texture mapping, rasterization, and blending remain GPU preview
    // paths. No clamping of individual corners at the canvas boundary.
    static void DrawDeclaredAttackStamp(string name, CardPoint center, int rotation, int scale, int opacity)
    {
        var sprite = graphics.Texture(name);
        var projection = NativeRotatedQuad.Project(center,
            new CardBounds(0, 0, sprite.Width, sprite.Height), sprite.Width, sprite.Height,
            rotation, scale, scale, effectCosine);
        if (projection is not { } projected ||
            NativeAttackGpuQuad.FromProjection(projected) is not { } quad) return;
        Rlgl.CheckRenderBatchLimit(4);
        Rlgl.SetTexture(sprite.Id);
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(255, 255, 255, (byte)opacity);
        void Vertex(Vector2 position, float u, float v)
        {
            Rlgl.TexCoord2f(u, v);
            Rlgl.Vertex2f(position.X, position.Y);
        }
        // Raylib texture winding, with the corresponding source corners.
        Vertex(quad.TopLeft, 0, 0);
        Vertex(quad.BottomLeft, 0, 1);
        Vertex(quad.BottomRight, 1, 1);
        Vertex(quad.TopRight, 1, 0);
        Rlgl.End();
        Rlgl.SetTexture(0);
    }

    static void DrawEffectStamp(string name, CardPoint center, int rotation, int scale, int opacity)
    {
        var sprite = graphics.Texture(name);
        var transform = new NativeEffectSpritePass(0, rotation, scale, opacity);
        int width = transform.ScaledPixels(sprite.Width), height = transform.ScaledPixels(sprite.Height);
        if (width == 0 || height == 0) return;
        Raylib.DrawTexturePro(sprite, new Rectangle(0, 0, sprite.Width, sprite.Height),
            new Rectangle(center.X, center.Y, width, height), new Vector2(width / 2, height / 2),
            rotation * (360f / 512), new Color(255, 255, 255, opacity));
    }

    static void DrawAttackAim()
    {
        var origin = NativeAttackFrame.SwordAnchor(attacker, true);
        Vector2 target = mouse;
        int opponent = 1 - ViewPlayer;
        for (int zone = 0; zone < 5; zone++)
        {
            if (duel.Monsters[opponent, zone] is null || !Hit(ZoneBounds(opponent, zone, false))) continue;
            var center = NativeDuelLayout.MonsterCenter(zone, false);
            target = new(center.X, center.Y);
            break;
        }
        // With monsters on the other side, a direct attack is only offered by the 0xDF prompt.
        if (duel.CanAttackDirectly(attacker) && !Enumerable.Range(0, 5).Any(z => duel.Monsters[opponent, z] is not null))
        {
            var direct = NativeAttackFrame.DirectTarget(nearSide: true);
            var sword = graphics.Texture(DatGraphics.AttackSword);
            var hitbox = new Rectangle(direct.X - sword.Width / 2, direct.Y - sword.Height / 2,
                sword.Width, sword.Height);
            bool hovered = Hit(hitbox);
            DrawEffectStamp(DatGraphics.AttackSword, direct, 0, 0x10000, hovered ? 255 : 0xa0);
            if (hovered)
            {
                target = new(direct.X, direct.Y);
                if (Raylib.IsMouseButtonPressed(MouseButton.Left))
                {
                    CommitHumanAttack(-1);
                    return;
                }
            }
        }
        int rotation = NativeAttackFrame.AimRotation(target.X - origin.X, target.Y - origin.Y);
        DrawEffectStamp(DatGraphics.AttackSword, origin, rotation, 0x10000, 255);
    }

    /// <summary>
    /// Native 005A1580 state 0: an attacker that may attack directly past monsters
    /// (0056BFD0) asks the human with dlg 0xDF (yes/no, 005BF9A0). Yes attacks the Life
    /// Points; No goes on to the target selection (state 2, 00413B20). The CPU is never asked.
    /// </summary>
    static void AskDirectAttack(int zone)
    {
        if (!LoadDialogResources()) return; // No native dialog: the target selection stays.
        int turn = duel.Turn;
        ShowYesNoDialog(("direct-attack", turn, zone),
            "This monster can attack to your opponent's LP directly. Would you like to do so?", // 0xDF
            () => attacker == zone && duel.Turn == turn && duel.Phase == DuelPhase.Battle && duel.CanAttack(zone),
            yes =>
            {
                if (yes) CommitHumanAttack(-1);
                else message = "Choose an enemy target.";
            });
    }

    static void CommitHumanAttack(int target)
    {
        duel.Submit(new AttackIntent(attacker, target), out message);
    }

    static void AdvanceCpuDuel(TimeSpan elapsed)
    {
        if (attackCue is not null)
        {
            attackUpdates += Math.Min(NativeAttackFrame.Updates, attackClock.Advance(elapsed, presentation.Style));
            if (attackUpdates >= NativeAttackFrame.Updates) attackCue = null;
        }
        // A Joey reaction in CF case 0 (Set) plays before the card leaves the hand.
        if (flight is { } placement && liveReaction is null && travelClock.Advance(elapsed, presentation.Style) > 0)
        {
            // Native CE/CF: raw event 7, Internal 0F (card_move.wav),
            // immediately before the first travel Update, not on arrival.
            if (travelUpdate == 0) PlayDuelSound(DuelSoundCue.CardMove);
            // Preserve the terminal pose through the observed descriptor
            // commit / summon transition. At most one sample per Draw.
            travelUpdate++;
            if (travelUpdate >= NativePlacementTravel.ObservedEffectStartOffset(placement.Hidden))
                flight = null;
        }
        // F7 steps presentation, never authorizes a new CPU decision.
        // Without this gate a paused idle duel could still mutate Joey.Core.
        if (visualReviewPaused) return;
        if (labSession is not null || ConsoleCapturesInput || cpuOpponent is not { } cpu || cpuBlocked || duel.GameOver || MotionBusy || PhaseBusy || queuedDuel?.IsBusy == true || !OnlineInputOpen) return;
        cpuDelay -= elapsed;
        if (cpuDelay > TimeSpan.Zero) return;
        int? owner = CpuDuelController.PendingOwner(duel);
        if ((owner ?? duel.ActivePlayer) != cpu.Player) return;
        int handCount = duel.HandFor(cpu.Player).Count;
        // Legacy CPU combat resolves immediately. Capture hidden
        // targets before it can flip/destroy them; only the matching attack
        // uses its snapshot, all other CPU actions discard these references.
        var hiddenBeforeStep = new HiddenAttackTarget?[2, NativeDuelLayout.MonsterSlots];
        for (int player = 0; player < 2; player++)
        for (int zone = 0; zone < NativeDuelLayout.MonsterSlots; zone++)
            hiddenBeforeStep[player, zone] = CaptureHiddenAttackTarget(player, zone);
        var step = cpu.Step(duel);
        if (step.Status == CpuStepStatus.Blocked)
        {
            message = step.Message;
            cpuBlocked = true;
            return;
        }
        if (step.Status != CpuStepStatus.Acted) return;
        cpuDelay = presentation.Style.Duration(step.Action == CpuAction.Attack ? DuelPresentationCue.Battle : DuelPresentationCue.CardMove);
        message = "CPU: " + (step.Action == CpuAction.BeginBattle ? "Battle phase." : step.Message);
        ClearDuelSelection();
        if (step.Action == CpuAction.Attack && queuedDuel?.IsBusy != true &&
            step.SourceZone is int attackerZone && step.TargetZone is int targetZone)
            BeginAttackCue(step.Player, attackerZone, targetZone,
                targetZone is >= 0 and < NativeDuelLayout.MonsterSlots
                    ? hiddenBeforeStep[1 - step.Player, targetZone] : null);
        // Queued activations are presented once by AppActionPresentationGate.
        // The CPU step only admitted the command; its hand has not moved yet.
        if (step.Action is CpuAction.Spell or CpuAction.Equip or CpuAction.Set or CpuAction.Summon or CpuAction.Position &&
            queuedDuel?.IsBusy == true) return;
        if (step.Card is not Card card) return;
        if (step.Action is CpuAction.Set or CpuAction.Summon or
            CpuAction.Spell or CpuAction.Equip or CpuAction.Response)
            ShowPlayedCardDetail(card, hiddenFromPlayer:
                step.Player != ViewPlayer && step.Action == CpuAction.Set);
        if (step.Action is CpuAction.Set or CpuAction.Summon)
        {
            if (step.TargetZone is not int zone || zone < 0) return;
            int index = step.HandIndex.GetValueOrDefault();
            var origin = CpuHandBounds(index, handCount);
            handLayouts[step.Player].RemoveAt(index);
            BeginFlight(card, step.Player, zone, origin, !card.IsMonster, step.Action == CpuAction.Set);
            if (step.Action == CpuAction.Set)
                QueueSetEffect(step.Player, zone, spell: !card.IsMonster);
            else
                QueueNormalSummonEffect(card, step.Player, zone);
        }
        else if ((step.SourceZone is not null || step.FieldOwner is not null) &&
                 step.Action is CpuAction.Equip or CpuAction.Spell or CpuAction.Response)
        {
            Rectangle? origin = step.HandIndex is int index ? CpuHandBounds(index, handCount) : null;
            var spent = step.AdditionalSpentHandIndices ?? [];
            if (step.HandIndex is int spellIndex) spent = [.. spent, spellIndex];
            foreach (int slot in spent.OrderDescending()) handLayouts[step.Player].RemoveAt(slot);
            int sourcePlayer = step.FieldOwner ?? step.Player;
            var destination = step.FieldOwner is not null ? FieldZoneBounds(sourcePlayer) :
                ZoneBounds(sourcePlayer, step.SourceZone!.Value, true);
            BeginCardActivation(card, destination, origin, nearSide: sourcePlayer == ViewPlayer);
        }
        else if (step.Action == CpuAction.Position && step.SourceZone is int zone && duel.MonsterWasFlipped[step.Player, zone])
        {
            var center = NativeDuelLayout.MonsterCenter(zone, step.Player == ViewPlayer);
            BeginSpellActivation(center.X, center.Y, category: 1);
            ShowActivatedDetail(card);
        }
    }

    static Rectangle CpuHandBounds(int index, int count) =>
        ToRectangle(handLayouts[1 - ViewPlayer].Bounds(index, count, CpuHandDropAt(index)));

    static void DrawCpuHand()
    {
        int opponent = 1 - ViewPlayer;
        var visible = VisibleHand(opponent);
        SynchronizeHand(opponent, visible);
        int count = visible.Count;
        for (int i = 0; i < count; i++)
        {
            if (i == hoverCpuHand || IncomingTransferInFlight(opponent, i, visible[i]))
                continue;
            var rect = CpuHandBounds(i, count);
            DrawCpuHandCard(visible[i], rect);
        }
        if (duelDebug) Label($"CPU hand {count}", 266, 76, 13, Gold);
    }

    // The selected Joey card drops below its neighbours and moves to the topmost
    // draw layer, above the side piles too. The back remains hidden even on hover.
    static void DrawCpuHandHover()
    {
        int opponent = 1 - ViewPlayer;
        var visible = VisibleHand(opponent);
        int count = visible.Count;
        if (hoverCpuHand < 0 || hoverCpuHand >= count || IncomingTransferInFlight(opponent, hoverCpuHand, visible[hoverCpuHand]))
            return;
        var rect = CpuHandBounds(hoverCpuHand, count);
        DrawCpuHandCard(visible[hoverCpuHand], rect);
        DrawHandSelectionFrame(rect, nearSide: false);
    }

    // Face-up only while an opponent-hand pick is open (005A9B50); always rotated like the rest of that hand.
    static void DrawCpuHandCard(Card card, Rectangle rect)
    {
        if (OpponentHandRevealed)
            DrawArtwork(card, (int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height, degrees: 180);
        else DrawCardBack((int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height, degrees: 180);
    }
}
