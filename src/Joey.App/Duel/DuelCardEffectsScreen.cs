using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    abstract record CardEffect;
    sealed record Destruction(DuelMonsterDestruction Monster) : CardEffect;
    sealed record EquipmentTravelVisual(string Artwork, CardPoint Source, CardPoint Target,
        int RotationIndex) : CardEffect
    {
        public bool TerminalDrawn { get; set; }
    }
    sealed record DisabledChainVisual(DuelSuppressedTrap Trap,NativeDisabledChainTarget Target,int Perspective) : CardEffect;
    sealed record CoinResultVisual(NativeCoinTimeline Timeline, int Highlight, NativeDiceTexture[] Textures) : CardEffect;
    sealed record DiceResultVisual(NativeDiceTimeline Timeline, NativeDiceTexture[] Textures) : CardEffect
    {
        public NativeDiceDraw? Frame { get; set; }
    }
    sealed record BreakDestruction(Card Card, NativeBreakFieldTarget Target,
        int Perspective, string CardPath, string ShinePath, NativeBreakTimeline Timeline) : CardEffect;
    // Hold: a picked mark released by 00487B00, continuing from its counter and angle.
    sealed record TributePlacement(DuelMonsterTribute Tribute, CardPoint[] ParticleOrigins,
        int StartUpdate = 0, TributeHold? Hold = null) : CardEffect;
    // Capture the departure before Joey.Core's committed hand is reflowed.
    // The moving card is drawn independently while its neighbours shift.
    sealed record HandTransfer(DuelHandTransfer Transfer, CardBounds? Departure = null) : CardEffect;
    sealed record ControlTravel(MonsterControlTransfer Transfer, CardTravelPose From, CardTravelPose To) : CardEffect;
    sealed record GraveyardTravel(Card Card, CardTravelPose From, CardTravelPose To, int GraveyardSide) : CardEffect;
    sealed record SetPlacement(int Player, int Zone, bool Spell, CardPoint[] ParticleOrigins, bool Field = false) : CardEffect;
    sealed record NormalSummonPlacement(Card Card, int Player, int Zone) : CardEffect;
    sealed record SpecialSummonPlacement(DuelSpecialSummon Summon, bool RevealDetailOnStart) : CardEffect;
    sealed record GeneralFusionPlacement(DuelSpecialSummon Summon, NativeFusionPlayback Playback,
        string[] Miniatures, CardBounds[] Sizes) : CardEffect;
    sealed record DuelOpening : CardEffect;
    sealed record ShuffleDeck(int Player) : CardEffect;
    sealed record HandRoulette(int Player, int Count) : CardEffect;
    // Use the same FIFO as card animations. A cinematic with unknown Draw
    // has no duration, cannot enter the queue and cannot lock input.
    sealed record CinematicScene(NativeCinematicCue Cue, DuelExodiaCompletion? Completion) : CardEffect;

    static readonly PresentationSequence<CardEffect> legacyCardEffects = new();
    static readonly CommandPresentationSteps<CardEffect> commandCardEffects = new();
    // During a scheduler command, event handlers can emit only its own visual substeps.
    // No event waits in a second logical FIFO across commands.
    static PresentationSequence<CardEffect> cardEffects => queuedDuel?.Active is { } command
        ? commandCardEffects.For(command.Sequence) : legacyCardEffects;
    static readonly PresentationTickClock cardEffectClock = new();
    static bool CardEffectsBusy => cardEffects.Current is not null;
    static bool ExodiaOpeningQueued =>
        cardEffects.Pending.Any(step => step.Kind is CinematicScene
        { Cue.Kind: NativeCinematicKind.ExodiaOpening });
    // Diagnostic only: resource 81 or 744 would enter the native
    // bust-up pipeline, but the perspective gate and sprite timing
    // are not mapped yet. Never treat this as an active animation.
    static NativeCinematicCue? lastSignatureCandidate;
    // The native Vija Draw has not been ported. Retain the route for F12
    // only; no synthetic pause or invented five-letter overlay.
    static NativeCinematicCue? lastDestinyBoardCandidate;
    static bool CanPlayCardEffects => flight is null && attackCue is null && !ActivationBusy;
    // Card/attack animations take precedence over LP presentation. Do not
    // confuse this gate with MotionBusy, which also blocks actions while LP
    // numbers are still catching up with the already-committed Core state.
    static bool CardMotionBusy => flight is not null || attackCue is not null ||
                                  ActivationBusy || CardEffectsBusy;
    static bool LifePresentationBusy => presentation.Style.PlayAnimations &&
        Enumerable.Range(0, lifeDisplays.Length).Any(player =>
            lifeDisplays[player].CommandBusy ||
            lifeDisplays[player].Displayed != NativeLifePointPresentation.ClampToNativeDisplay(duel.Life[player]));
    static bool MotionBusy => CardMotionBusy || LifePresentationBusy || FieldPoseBusy;

    static void ResetCardEffects()
    {
        legacyCardEffects.Clear();
        commandCardEffects.Reset();
        cardEffectClock.Reset();
        breakTails.Clear();
        breakTailClock.Reset();
        ResetChainIndicators();
        liveAffect=new();
        liveExclusions.Clear();
        exclusionClock.Reset();
        ResetFieldPoses();
        duel.MonsterPositionChanged += BeginFieldPoseTransition;
        lastSignatureCandidate = null;
        lastDestinyBoardCandidate = null;
        duel.DestinyBoardCompleted += completed =>
            lastDestinyBoardCandidate =
                NativeCinematicRouting.DestinyBoardVictory(completed.Player);
        duel.MonsterNormalSummoned += normal =>
        {
            lastSignatureCandidate = NativeCinematicRouting.SignatureCandidate(
                normal.Player, normal.Card.Id, normal.FaceDown);
            // Presentation events also cover forced/automatic normal Summons.
            // A hidden CPU Set must never disclose its actual card identity.
            ShowPlayedCardDetail(normal.Card,
                hiddenFromPlayer: normal.Player != ViewPlayer && normal.FaceDown);
        };
        duel.EquipmentActivated += QueueEquipmentTravel;
        duel.MonsterControlTransferred += transfer =>
        {
            CardTravelPose Pose(int side, int slot)
            {
                bool near = side == ViewPlayer;
                var bounds = DuelCardLayout.BoardPortrait(DuelCardLayout.Center(DuelCardZone.Monster, near, slot));
                return new(bounds, (near ? 0 : 256) + (transfer.Defense ? 128 : 0), transfer.FaceDown);
            }
            QueueCardEffect(new ControlTravel(transfer, Pose(transfer.FromSide, transfer.FromSlot),
                Pose(transfer.ToSide, transfer.ToSlot)), NativePlacementTravel.DescriptorCommitUpdates);
        };
        duel.CardBanished += QueueLiveExclusion;
        duel.LabCoinResultReported += QueueLiveCoin;
        duel.CoinTossed += QueueLiveCoin;
        duel.LabDiceResultReported += result => QueueLiveDice(result.Side, result.Region, result.Index);
        duel.DiceRolled += result => QueueLiveDice(result.Side, result.Region, result.Face);
        duel.MonsterDestroyed += monster =>
        {
            if (!presentation.Style.PlayAnimations) return;
            if (TryCreateLiveBreak(monster) is { } effect)
                QueueCardEffect(effect,NativeLiveBreak.BlockingUpdates);
            else
                QueueCardEffect(new Destruction(monster), NativeExplosionTimeline.Updates);
        };
        duel.SpellTrapDestroyed += removal =>
        {
            if (!presentation.Style.PlayAnimations) return;
            if (TryCreateLiveBreak(removal) is { } effect)
                QueueCardEffect(effect,NativeLiveBreak.BlockingUpdates);
        };
        duel.MonsterTributed += tribute => QueueTributeEffect(tribute);
        duel.HandTransferred += transfer =>
        {
            // Joey.Core already applied this transfer when the event fires.
            // For removal, the old card is still in the layout until the
            // next presentation sync, so preserve its actual departure.
            CardBounds? departure = transfer.FromDeck ? null :
                handLayouts[transfer.Player].Bounds(
                    transfer.Index, duel.HandFor(transfer.Player).Count + 1);
            QueueCardEffect(new HandTransfer(transfer, departure), CardTravel.Updates);
        };
        duel.MonsterSpecialSummoned += summon =>
        {
            bool generalFusionQueued = TryQueueGeneralFusion(summon);
            if (!generalFusionQueued)
                ShowPlayedCardDetail(summon.Card, hiddenFromPlayer:
                    summon.Player != ViewPlayer && summon.FaceDownDefense);
            QueueCardEffect(new SpecialSummonPlacement(summon, generalFusionQueued), NativeSpecialSummonFrame.Updates);
            if(!summon.FaceDownDefense)QueueJinzoSuppression(summon.Card,summon.Player,summon.Zone);
        };
        duel.HandRouletteShown += player =>
        {
            if (presentation.Style.PlayAnimations)
                QueueCardEffect(new HandRoulette(player, VisibleHand(player).Count), NativeHandRoulette.Updates);
        };
        duel.DeckShuffled += player =>
            QueueCardEffect(new ShuffleDeck(player), NativeShuffleFrame.Updates);
        duel.ExodiaCompleted += completion => QueueExodiaOpening(completion);
    }

    static void QueueCardEffect(CardEffect effect, int updates)
    {
        if (!presentation.Style.PlayAnimations) return;
        if (!CardEffectsBusy) cardEffectClock.Reset();
        cardEffects.Enqueue(effect, updates);
    }

    static void QueueTributeEffect(DuelMonsterTribute tribute)
    {
        bool held = TryTakeTributeHold(tribute, out var hold);
        if (!presentation.Style.PlayAnimations) return;
        if (held)
        {
            QueueCardEffect(new TributePlacement(tribute, hold.Origins, hold.Updates, hold),
                NativeTributeFrame.ReleasedUpdates - hold.Updates);
            return;
        }
        Span<int> radii = stackalloc int[NativeSetFrame.ParticleCount];
        for (int i = 0; i < radii.Length; i++)
            radii[i] = Random.Shared.Next(NativeSetFrame.MinimumRadius,
                NativeSetFrame.MaximumRadius + 1);
        var center = DuelCardLayout.Center(DuelCardZone.Monster,
            tribute.Player == ViewPlayer, tribute.Zone);
        QueueCardEffect(new TributePlacement(tribute,
            NativeTributeFrame.ParticleOrigins(center, radii, effectCosine)),
            NativeTributeFrame.ReleasedUpdates);
    }

    static bool HasQueuedTributesFor(int player) =>
        cardEffects.Pending.Any(step => step.Kind is TributePlacement { Tribute.Player: var owner }
            && owner == player);

    static void QueueSetEffect(int player, int zone, bool spell, bool field = false)
    {
        if (!presentation.Style.PlayAnimations) return;
        // The card is already committed to the Core; Set runs after flight.
        // Constructor 0044EFD0 takes eight 5-bit MT draws. Reproduce its
        // distribution, but not its shared native RNG stream/seed.
        Span<int> radii = stackalloc int[NativeSetFrame.ParticleCount];
        for (int i = 0; i < radii.Length; i++)
            radii[i] = Random.Shared.Next(NativeSetFrame.MinimumRadius,
                                           NativeSetFrame.MaximumRadius + 1);
        var center = DuelCardLayout.Center(field ? DuelCardZone.Field : spell ? DuelCardZone.Spell : DuelCardZone.Monster,
                                          player == ViewPlayer, zone);
        var origins = NativeSetFrame.ParticleOrigins(center, radii, effectCosine);
        QueueCardEffect(new SetPlacement(player, zone, spell, origins, field), NativeSetFrame.Updates);
    }

    static void QueueNormalSummonEffect(Card card, int player, int zone)
    {
        // Native 0044F9F0: 33 updates. Core has already applied the summon.
        // The same queue keeps the visual presentation after the hand flight.
        QueueCardEffect(new NormalSummonPlacement(card, player, zone), NativeNormalSummonFrame.Updates);
        QueueJinzoSuppression(card,player,zone);
    }

    static void QueueExodiaOpening(DuelExodiaCompletion completion)
    {
        if (completion.Pieces.Count != NativeExodiaOpeningFrame.CardCount)
            throw new ArgumentException("Expected five Exodia pieces.", nameof(completion));
        // Core commits the win immediately; the existing FIFO handles
        // the visual wait, after any already-queued fifth-card transfer.
        var cue = NativeCinematicRouting.ExodiaOpening(completion.Player);
        QueueCinematic(cue, completion);
    }

    static bool QueueCinematic(NativeCinematicCue cue, DuelExodiaCompletion? completion)
    {
        int? updates = NativeCinematicRouting.ImplementedUpdates(cue);
        if (updates is not int count || !presentation.Style.PlayAnimations)
            return false; // Crucial: unknown bust-up scenes do NOT stall.
        if (cue.Kind == NativeCinematicKind.ExodiaOpening && completion is null)
            throw new ArgumentException("Exodia scene requires the five cards.", nameof(completion));
        QueueCardEffect(new CinematicScene(cue, completion), count);
        return true;
    }

    static void QueueInitialExodiaOpening()
    {
        // FromDecks can recognize a complete starting hand before the UI
        // subscribes to Core events. Keep this order after Duel Start/deal.
        if (duel.ExodiaWinner is not int winner) return;
        var pieces = ExodiaRules.CompleteHand(duel.HandFor(winner));
        if (pieces is not null)
            QueueExodiaOpening(new DuelExodiaCompletion(winner, pieces));
    }

    static void QueueDuelOpening()
    {
        QueueCardEffect(new DuelOpening(), DuelOpeningSteps.Count);
    }

    static void QueueOpeningDeal()
    {
        var near = duel.HandFor(0);
        var far = duel.HandFor(1);
        for (int index = 0; index < Math.Max(near.Count, far.Count); index++)
        {
            if (index < near.Count) QueueCardEffect(new HandTransfer(new(0, index, near[index], true)), CardTravel.Updates);
            if (index < far.Count) QueueCardEffect(new HandTransfer(new(1, index, far[index], true)), CardTravel.Updates);
        }
    }

    static void AdvanceCardEffects(TimeSpan elapsed)
    {
        if (cardEffects.Current is not { } current) return;
        // The new scene does not update while the scene manager's transition runs (00411336).
        if (JankenWipeActive) return;
        int updates = cardEffectClock.Advance(elapsed, presentation.Style);
        // The logical hand count changes at transfer START, not when the
        // animation ends. SynchronizeHand performs the reflow; removing
        // the old index here would delete a different remaining card.
        // After a stall, leave the next card on its first sample.
        if(updates>0 && cardEffects.ElapsedUpdates==0)
        {
            DuelSoundCue? cue=current.Kind switch
            {
                Destruction=>DuelSoundCue.Destruction,
                BreakDestruction=>DuelSoundCue.Break,
                HandTransfer=>DuelSoundCue.CardMove,
                GraveyardTravel or ControlTravel=>DuelSoundCue.CardMove,
                SpecialSummonPlacement=>DuelSoundCue.SpecialSummon,
                DuelOpening=>DuelSoundCue.Start,
                _=>null
            };
            if(cue is { } sound)PlayDuelSound(sound);
        }
        int remaining = current.Updates - cardEffects.ElapsedUpdates;
        int consumed = Math.Min(updates, remaining);
        if (current.Kind is ShuffleDeck)
            for (int sound = NativeShuffleFrame.SoundCount(cardEffects.ElapsedUpdates, consumed); sound > 0; sound--)
                PlayDuelSound(DuelSoundCue.CardMove);
        if (current.Kind is TributePlacement tributeStep &&
            NativeTributeFrame.CrossesSoundUpdate(tributeStep.StartUpdate + cardEffects.ElapsedUpdates,consumed))
            PlayDuelSound(DuelSoundCue.Tribute);
        // One virtual native Update/Draw per rendered step for these banks.
        // Drop excess catch-up rather than skip their Draw-dependent motion.
        if (current.Kind is CoinResultVisual or DiceResultVisual or EquipmentTravelVisual or GraveyardTravel or ControlTravel)
            consumed = Math.Min(consumed, 1);
        // The native terminal counter is cleared in Draw, not Update.
        // Keep the sample at 192 visible until it has actually been drawn.
        if (current.Kind is EquipmentTravelVisual equip &&
            cardEffects.ElapsedUpdates == NativeEquipmentTravel.Updates && !equip.TerminalDrawn)
            consumed = 0;
        if (consumed != 0 && current.Kind is CoinResultVisual coin)
            coin.Timeline.AdvanceNativeUpdate();
        if (consumed != 0 && current.Kind is DiceResultVisual dice)
            dice.Timeline.AdvanceNativeUpdate();
        if (current.Kind is GeneralFusionPlacement fusion)
            fusion.Playback.AdvanceTo(
                Math.Min(NativeFusionPlayback.LastSample, cardEffects.ElapsedUpdates + consumed),
                effectCosine, key => fusion.Sizes[key],
                cue => PlayDuelSound(cue == 0x10000020u ? DuelSoundCue.FusionStart : DuelSoundCue.FusionResult));
        if (consumed > 0 && cardEffects.ElapsedUpdates == 0 &&
            current.Kind is SpecialSummonPlacement { RevealDetailOnStart: true } special)
            ShowPlayedCardDetail(special.Summon.Card);
        if (current.Kind is BreakDestruction broken)
        {
            for (int i=0;i<consumed;i++) broken.Timeline.AdvanceNativeUpdate();
            if (consumed == remaining)
            {
                // Release the command scope at t=64. No logical action is
                // stored here: only the already committed visual snapshot.
                if (breakTails.Count == 0) breakTailClock.Reset();
                breakTails.Add(broken);
            }
        }
        cardEffects.Advance(consumed);
        // Pay tribute(s) visually before revealing the new summon flight.
        // The flight has already been committed logically by Joey.Core.
        if (current.Kind is TributePlacement && !HasQueuedTributesFor(((TributePlacement)current.Kind).Tribute.Player))
            ResumeTributeSummonFlight();
    }

    static IReadOnlyList<Card> VisibleHand(int player)
    {
        if (!CardEffectsBusy) return duel.HandFor(player);

        // Undo only transfers that have not started rendering. The active
        // transfer already changes the visible hand *layout*: existing cards
        // reflow while the moving card is separately animated. The arriving
        // card is masked by IncomingTransferInFlight until it has landed.
        List<Card> visible = [.. duel.HandFor(player)];
        CardEffect? active = CanPlayCardEffects ? cardEffects.Current?.Kind : null;
        foreach (var step in cardEffects.Pending.Reverse())
        {
            if (step.Kind is not HandTransfer { Transfer: var move } || move.Player != player) continue;
            if (ReferenceEquals(step.Kind, active)) continue;
            if (move.FromDeck)
                visible.RemoveAt(move.Index);
            else
                visible.Insert(move.Index, move.Card);
        }
        return visible;
    }

    static int VisibleGraveCount(int player) => Math.Max(0, duel.Graveyard(player).Count -
        // A token never reaches the Graveyard, so its explosion or tribute holds nothing back.
        cardEffects.Pending.Count(step => step.Kind is Destruction { Monster: var monster } && !Duel.IsToken(monster.Card) &&
                (duel.OriginalOwner(monster.Card) ?? monster.Player) == player ||
            step.Kind is BreakDestruction broken && (duel.OriginalOwner(broken.Card) ?? broken.Target.Side) == player ||
            step.Kind is TributePlacement { Tribute: var tribute } && !Duel.IsToken(tribute.Card) &&
                (duel.OriginalOwner(tribute.Card) ?? tribute.Player) == player ||
            step.Kind is GraveyardTravel { GraveyardSide: var destination } && destination == player ||
            step.Kind is HandTransfer { Transfer: { Player: var side, FromDeck: false } } && side == player));

    static int VisibleDeckCount(int player) => duel.DeckCount(player) +
        cardEffects.Pending.Count(step => step.Kind is HandTransfer { Transfer: { Player: var side, FromDeck: true } } &&
            side == player);

    static Rectangle ToRectangle(CardBounds bounds) => new(bounds.X, bounds.Y, bounds.Width, bounds.Height);

    // A travel to or from a pile ends or starts on its shifted top card (0045C140).
    static CardBounds PileTravelBounds(CardBounds pile, int visibleCount) =>
        DuelCardLayout.BoardPortrait(NativePileStack.TopCenter(DuelCardLayout.FrameCenter(pile), visibleCount));

    // The Graveyard card whose effect is glowing is shown on top of its pile.
    static readonly Card?[] graveyardGlowTop = new Card?[2];

    static void DrawSidePiles()
    {
        for (int player = 0; player < 2; player++)
        {
            bool near = player == ViewPlayer;
            int graves = VisibleGraveCount(player);
            if (!ActivationBusy || graveyardGlowTop[player] is { } glowing && !duel.Graveyard(player).Contains(glowing))
                graveyardGlowTop[player] = null;
            DrawPile(NativeDuelLayout.GraveBounds(near), graves, "GRAVE", near,
                graveyardGlowTop[player] ?? (graves > 0 ? duel.Graveyard(player)[graves - 1] : null));
            int deck = VisibleDeckCount(player);
            if (cardEffects.Current?.Kind is ShuffleDeck shuffle && shuffle.Player == player)
                deck = NativePileStack.ShuffleCount(deck, cardEffects.ElapsedUpdates);
            DrawPile(NativeDuelLayout.DeckBounds(near), deck, "DECK", near, null);
            // V46: the Fusion Deck is the third pile object (region 0C), face down, without a count.
            DrawPile(NativeDuelLayout.FusionDeckBounds(near), duel.FusionDeck(player).Count, "FUSION", near, null,
                printCount: false);
            DrawBanishedPile(player, near);
        }
    }

    // V40: per side, the count last seen and the updates since a card arrived (0043D4B0).
    static readonly int[] banishedSeen = new int[2];
    static readonly int[] banishedBlinkUpdates = [int.MaxValue / 2, int.MaxValue / 2];
    static readonly PresentationTickClock[] banishedClocks = [new(), new()];

    static Rectangle BanishedPileBounds(bool near)
    {
        var texture = graphics.Texture(NativeBanishedPile.Sprite(near, false));
        var topLeft = NativeBanishedPile.TopLeft(near);
        return new(topLeft.X, topLeft.Y, texture.Width, texture.Height);
    }

    static void DrawBanishedPile(int player, bool near)
    {
        int count = duel.Banished(player).Count;
        if (count > banishedSeen[player])
        {
            banishedBlinkUpdates[player] = 0;
            banishedClocks[player].Reset();
        }
        banishedSeen[player] = count;
        if (banishedBlinkUpdates[player] < int.MaxValue / 2)
            banishedBlinkUpdates[player] += banishedClocks[player].Advance(
                TimeSpan.FromSeconds(Raylib.GetFrameTime()), presentation.Style);
        if (count <= 0) return;
        bool hovered = Hit(BanishedPileBounds(near));
        bool second = NativeBanishedPile.SecondFrame(NativeBanishedPile.BlinkCounter(banishedBlinkUpdates[player]), hovered);
        var topLeft = NativeBanishedPile.TopLeft(near);
        Raylib.DrawTexture(graphics.Texture(NativeBanishedPile.Sprite(near, second)), topLeft.X, topLeft.Y, Color.White);
        var font = graphics.CornerKeyedBitmapTexture(NativePileCount.FontResource);
        foreach (var pass in NativeBanishedPile.CountPasses(near, count, font.Width, font.Height))
            Raylib.DrawTextureRec(font, ToRectangle(pass.Source),
                new System.Numerics.Vector2(pass.Destination.X, pass.Destination.Y), Color.White);
    }

    static void DrawPile(CardBounds bounds, int count, string label, bool near, Card? faceUpTop, bool printCount = true)
    {
        if (duelDebug)
        {
            Raylib.DrawRectangleLinesEx(ToRectangle(bounds), 1, Color.Gray);
            Label(label, bounds.X + 2, bounds.Y - 12, 10, Color.Gray);
        }
        // 0043C980: an empty pile draws nothing; otherwise shadow, side band, the
        // shifted top card, then the count from the unshifted centre.
        if (count <= 0) return;
        var center = new CardPoint(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        var stack = NativePileStack.Compose(center, count);
        if (!stack.Shadow.IsEmpty)
            DrawPileBlit(graphics.CornerKeyedBitmapTexture(NativePileStack.Shadow), stack.Shadow,
                new Color(255, 255, 255, NativePileStack.ShadowAlpha));
        if (!stack.Side.IsEmpty)
            DrawPileBlit(graphics.CornerKeyedBitmapTexture(NativePileStack.Side), stack.Side, Color.White);
        // The far side's piles are turned 180 degrees like its other cards.
        var top = DuelCardLayout.BoardPortrait(stack.TopCenter);
        if (faceUpTop is null) DrawCardBack(top.X, top.Y, top.Width, top.Height, degrees: near ? 0 : 180);
        else DrawArtwork(faceUpTop, top.X, top.Y, top.Width, top.Height, degrees: near ? 0 : 180);
        // The top card is a field card object: its Draw (00418EF0) shows the selection frame on hover.
        if (Hit(ToRectangle(bounds)) && !IsJoeySpeaking())
            DrawFieldSelectionFrame(new CardRenderGeometry(top, near ? 0 : 180, false, null), near);
        // 0043CFCB: only regions 0D and 0E (Deck and Graveyard) print the count.
        if (!printCount) return;
        var font = graphics.CornerKeyedBitmapTexture(NativePileCount.FontResource);
        foreach (var pass in NativePileCount.Passes(center, count, font.Width, font.Height))
            Raylib.DrawTextureRec(font, ToRectangle(pass.Source),
                new System.Numerics.Vector2(pass.Destination.X, pass.Destination.Y), Color.White);
    }

    static void DrawPileBlit(Texture2D texture, NativePileBlit blit, Color tint) =>
        Raylib.DrawTextureRec(texture, ToRectangle(blit.Source),
            new System.Numerics.Vector2(blit.Destination.X, blit.Destination.Y), tint);

    static bool IncomingTransferInFlight(int player, int index, Card card) =>
        CanPlayCardEffects &&
        cardEffects.Current?.Kind is HandTransfer { Transfer: { FromDeck: true } move } &&
        move.Player == player && move.Index == index &&
        ReferenceEquals(move.Card, card);

    static bool ControlTransferInFlight(int side, int slot, Card card) =>
        cardEffects.Pending.Any(step => step.Kind is ControlTravel { Transfer: var transfer } &&
            transfer.ToSide == side && transfer.ToSlot == slot && ReferenceEquals(card, transfer.Card));

    static void DrawCardEffects()
    {
        bool playing = CanPlayCardEffects;
        // Deferred removals stay beneath the active effect, even in adjacent zones.
        foreach (var step in cardEffects.Pending.Skip(playing ? 1 : 0))
            if (step.Kind is Destruction { Monster: var queued }) DrawDestructionCard(queued);
            else if (step.Kind is BreakDestruction queuedBreak) DrawPendingBreakCard(queuedBreak);
            else if (step.Kind is TributePlacement { Tribute: var tribute } waiting)
            {
                DrawDuelCard(tribute.Card, DuelCardLayout.OnBoard(DuelCardZone.Monster,
                    tribute.Player == ViewPlayer, tribute.Zone, tribute.Defense, tribute.FaceDown));
                // A picked mark keeps holding (and turning) until its tribute command runs.
                if (waiting.Hold is { } hold)
                    DrawTributeFrame(tribute.Player, tribute.Zone,
                        NativeTributeFrame.FromUpdate(hold.Updates, released: false, effectCosine, tribute.Defense),
                        hold.Angle, waiting.ParticleOrigins);
            }

        // Detached tails continue during later commands and never enter
        // CardEffectsBusy / MotionBusy or keep a command scope alive.
        foreach (var tail in breakTails) DrawLiveBreak(tail);
        DrawChainIndicators();

        if (!playing) return;
        switch (cardEffects.Current?.Kind)
        {
            case DisabledChainVisual disabled:
                DrawLiveDisabledChain(disabled,cardEffects.ElapsedUpdates);
                break;
            case EquipmentTravelVisual equip:
                DrawEquipmentTravel(equip,cardEffects.ElapsedUpdates);
                break;
            case CoinResultVisual coin:
                DrawLiveCoin(coin);
                break;
            case DiceResultVisual die:
                DrawLiveDice(die);
                break;
            case BreakDestruction broken:
                DrawLiveBreak(broken);
                break;
            case Destruction { Monster: var monster }:
                DrawDestruction(monster, cardEffects.ElapsedUpdates);
                break;
            case TributePlacement tribute:
                DrawTributePlacement(tribute, cardEffects.ElapsedUpdates);
                break;
            case HandTransfer transfer:
                DrawHandTransfer(transfer);
                break;
            case ControlTravel control:
                DrawPlacementTravelCard(control.Transfer.Card, NativePlacementTravel.Sample(control.From, control.To,
                    NativePlacementTravel.MotionSampleUpdate(cardEffects.ElapsedUpdates), effectCosine));
                break;
            case GraveyardTravel travel:
                var pose = NativePlacementTravel.Sample(travel.From, travel.To,
                    NativePlacementTravel.MotionSampleUpdate(cardEffects.ElapsedUpdates), effectCosine);
                DrawPlacementTravelCard(travel.Card, pose);
                break;
            case SetPlacement placement:
                DrawSetPlacement(placement, cardEffects.ElapsedUpdates);
                break;
            case NormalSummonPlacement summon:
                DrawNormalSummon(summon, cardEffects.ElapsedUpdates);
                break;
            case GeneralFusionPlacement fusion:
                DrawLiveGeneralFusion(fusion);
                break;
            case SpecialSummonPlacement special:
                DrawSpecialSummon(special.Summon, cardEffects.ElapsedUpdates);
                break;
            case DuelOpening:
                // Drawn last, over the whole duel frame (DrawDuelOpening): the dim composes the screen.
                break;
            case ShuffleDeck shuffled:
                DrawDeckShuffle(shuffled.Player, cardEffects.ElapsedUpdates);
                break;
            case HandRoulette roulette:
                DrawHandRoulette(roulette, cardEffects.ElapsedUpdates);
                break;
            case CinematicScene { Cue.Kind: NativeCinematicKind.ExodiaOpening,
                                  Completion: { } exodia }:
                DrawExodiaOpening(exodia, cardEffects.ElapsedUpdates);
                break;
        }
    }

    static void DrawHandRoulette(HandRoulette roulette, int elapsedUpdates)
    {
        int index = NativeHandRoulette.Focus(roulette.Count, elapsedUpdates);
        if (index < 0 || index >= VisibleHand(roulette.Player).Count) return;
        bool near = roulette.Player == ViewPlayer;
        DrawHandSelectionFrame(near ? HandBounds(index) : CpuHandBounds(index, roulette.Count), near);
    }

    static void DrawExodiaOpening(DuelExodiaCompletion completion, int elapsedUpdates)
    {
        var frame = NativeExodiaOpeningFrame.FromUpdate(elapsedUpdates, effectCosine);
        foreach (var pose in frame.Cards)
        {
            if (pose.Opacity == 0) continue;
            string? full = graphics.Artwork.For(completion.Pieces[pose.Sequence]);
            if (full is null || !full.StartsWith(@"card\", StringComparison.OrdinalIgnoreCase))
                continue;
            var texture = graphics.Texture(@"mini\" + full[5..]);
            Raylib.DrawTexture(texture,
                pose.Center.X - texture.Width / 2,
                pose.Center.Y - texture.Height / 2,
                new Color(255, 255, 255, pose.Opacity));
        }

        // This is ONLY t=0..312 of 00454010. Its remaining stages (assembled
        // Exodia figure, background, glow/ball and audio) are not mapped.
        // The generic native win banner is the deliberate client fallback.
    }

    static void DrawDeckShuffle(int player, int elapsedUpdates)
    {
        // 00453560 with shuffle.txt: key 0 is the frame (deck_shuf_waku), keys 1..5 the turning Deck (deck_shuf1..5).
        // The frame flies between the Deck top (0045C140, Deck index 0) and the centre, growing from half size;
        // standing still, it is drawn at Y 300 with the turning Deck at Y 326 inside it.
        var frame = NativeShuffleFrame.FromUpdate(elapsedUpdates);
        if (frame.Moving)
        {
            int shown = NativePileStack.ShuffleCount(VisibleDeckCount(player), elapsedUpdates);
            var deckTop = NativePileStack.TopCenter(DuelCardLayout.FrameCenter(
                NativeDuelLayout.DeckBounds(player == ViewPlayer)), shown);
            DrawEffectStamp(DatGraphics.ShuffleFrameEnglish, frame.Position(deckTop, NativeShuffleFrame.FrameCenter),
                0, frame.FrameScaleFixed8 << 8, 255);
            return;
        }
        DrawEffectStamp(DatGraphics.ShuffleFrameEnglish, NativeShuffleFrame.FrameCenter, 0, 0x10000, 255);
        DrawEffectStamp(DatGraphics.ShuffleSprites[frame.SpriteFrame], NativeShuffleFrame.DeckSpriteCenter, 0, 0x10000, 255);
    }

    // V51: Duel Start runs inside the duel scene's dim (NativeDuelDim): dim in, logo while dark, dim out.
    static readonly IReadOnlyList<DuelStartStep> DuelOpeningSteps = NativeDuelDim.Opening(NativeDuelStartFrame.Updates);

    /// <summary>Called at the end of DrawDuel: the dim covers everything the duel drew, then the logo.</summary>
    static void DrawDuelOpening()
    {
        if (!CanPlayCardEffects || cardEffects.Current is not { Kind: DuelOpening }) return;
        var step = DuelOpeningSteps[Math.Clamp(cardEffects.ElapsedUpdates, 0, DuelOpeningSteps.Count - 1)];
        // The dark copy is the screen at intensity 0x80 (004F64E0): black at half alpha over the same frame.
        if (step.Draw == DuelDimDraw.Dark)
            Raylib.DrawRectangle(0, 0, 800, 600, new Color(0, 0, 0, NativeDuelDim.DarkIntensity));
        else if (step.Draw == DuelDimDraw.Band)
            for (int y = 0; y < NativeDuelDim.Height; y++)
                if (NativeDuelDim.RowIntensity(y, step.Level) is > 0 and var intensity)
                    Raylib.DrawRectangle(0, y, 800, 1, new Color(0, 0, 0, NativeDuelDim.DarkIntensity * intensity >> 8));
        if (step.LogoUpdate < 0) return;
        var frame = NativeDuelStartFrame.FromUpdate(step.LogoUpdate, effectCosine);
        if (frame.Opacity == 0) return;
        DrawEffectStamp(DatGraphics.DuelStartEnglish, new CardPoint(400, 300),
            0, frame.ScaleFixed8 << 8, frame.Opacity);
    }

    static void DrawTributePlacement(TributePlacement placement, int elapsedUpdates)
    {
        var tribute = placement.Tribute;
        // Command 0x68 (004074F0) releases the mark (case 1), waits for every effect to end (case 2) and only then
        // takes the card off the field (case 3): the card stays under the whole effect. Joey.Core has already moved
        // it, so draw the snapshot.
        DrawDuelCard(tribute.Card, DuelCardLayout.OnBoard(DuelCardZone.Monster,
            tribute.Player == ViewPlayer, tribute.Zone, tribute.Defense, tribute.FaceDown));
        if (placement.Hold is { } hold) hold.Playing = true;
        int update = placement.StartUpdate + elapsedUpdates;
        DrawTributeFrame(tribute.Player, tribute.Zone,
            NativeTributeFrame.FromUpdate(update, released: true, effectCosine, tribute.Defense),
            (placement.Hold?.Angle ?? 0) +
                NativeTributeFrame.AngleBetween(placement.StartUpdate, update, true, effectCosine),
            placement.ParticleOrigins);
    }

    /// <summary>
    /// 004870B0 in its order: the card_pika_h glow passes (released, counter past 128), the aura drawn at the
    /// negated accumulated angle, then the eight stars at the glow intensity. The card under it is the field's.
    /// The 00422C00 compositor is the existing raylib adapter (alpha blend), not a pixel-parity claim.
    /// </summary>
    static void DrawTributeFrame(int player, int zone, NativeTributeFrame frame, int auraAngle,
        CardPoint[] particleOrigins)
    {
        var center = DuelCardLayout.Center(DuelCardZone.Monster, player == ViewPlayer, zone);
        foreach (var glow in frame.Glows)
            if (glow.Opacity > 0 && glow.ScaleFixed16 > 0)
                DrawEffectStamp(NativePlacementAssets.TributeGlow, center, glow.RotationIndex, glow.ScaleFixed16,
                    glow.Opacity);
        if (frame.AuraOpacity > 0 && frame.AuraScaleFixed16 > 0)
            DrawEffectStamp(NativePlacementAssets.Aura(false), center, -auraAngle, frame.AuraScaleFixed16,
                frame.AuraOpacity);

        // Stars 2/3 alternate every 8 counter units, 16 units apart (00487370).
        foreach (var particle in frame.Particles)
        {
            var origin = particleOrigins[particle.Sequence];
            // Same eff_star*_y.bmp as Set: black background keyed by the corner colour.
            var sprite = graphics.CornerKeyedBitmapTexture(NativePlacementAssets.TributeStar(particle.Variant));
            Raylib.DrawTexture(sprite,
                origin.X - sprite.Width / 2,
                origin.Y - particle.RisePixels - sprite.Height / 2,
                new Color(255, 255, 255, frame.GlowOpacity));
        }
    }

    static void DrawSetPlacement(SetPlacement placement, int elapsedUpdates)
    {
        bool near = placement.Player == ViewPlayer;
        var zone = placement.Field ? DuelCardZone.Field : placement.Spell ? DuelCardZone.Spell : DuelCardZone.Monster;
        var center = DuelCardLayout.Center(zone, near, placement.Zone);
        var frame = NativeSetFrame.FromUpdate(elapsedUpdates, effectCosine);
        // Constructor 0044EFD0 uses 00402690: flag is monster-type 1..20,
        // NOT the player's side. Draw 0044F390 selects indices 2/3 for
        // monsters, 4/5 for spell/trap, alternating every 8 counter units.
        // Original manifest order: monster yellow, spell/trap blue.
        if (frame.MainOpacity <= 0) return;
        DrawEffectStamp(NativePlacementAssets.Aura(placement.Spell),
            center, 0, frame.ScaleFixed16, frame.MainOpacity);
        foreach (var particle in frame.Particles)
        {
            var origin = placement.ParticleOrigins[particle.Sequence];
            // eff_star*.bmp have a black background: the surface loader keys the corner colour, not green.
            var sprite = graphics.CornerKeyedBitmapTexture(NativePlacementAssets.Star(placement.Spell,particle.Variant));
            Raylib.DrawTexture(sprite, origin.X - sprite.Width / 2,
                origin.Y - particle.RisePixels - sprite.Height / 2,
                new Color(255, 255, 255, frame.MainOpacity));
        }
        // Exact shared MT sequence and native scratch +AC blend await comparison.
    }

    static void DrawNormalSummon(NormalSummonPlacement summon, int elapsedUpdates)
    {
        // The constructor 0044F630 loads data/mini/list_card.txt; the DAT
        // contains a miniature bank; summon.txt is a separate effect bank.
        // 0044FA10 selects mini in the first branch and key 0 of summon.txt
        // in the second branch, NOT a vertically scrolling monster face.
        string? mini = graphics.Artwork.MiniFor(summon.Card);
        if (mini is null) return;
        var sprite = graphics.Texture(mini);
        var center = DuelCardLayout.Center(DuelCardZone.Monster, summon.Player == ViewPlayer, summon.Zone);
        var frame = NativeNormalSummonFrame.FromUpdate(elapsedUpdates, effectCosine);
        if (frame.Opacity == 0) return;
        var tint = new Color(255, 255, 255, frame.Opacity);
        if (frame.Stage == NativeNormalSummonStage.ExpandMiniature)
        {
            float scale = frame.ScaleFixed16 / 65536f;
            float width = sprite.Width * scale, height = sprite.Height * scale;
            Raylib.DrawTexturePro(sprite, new Rectangle(0, 0, sprite.Width, sprite.Height),
                new Rectangle(center.X, center.Y, width, height),
                new System.Numerics.Vector2(width / 2, height / 2), summon.Player == ViewPlayer ? 0 : 180, tint);
            return;
        }

        // Candidate crop adapter: 0044FA10 wraps a mini-sized window
        // inside summon.txt key 0 (100x94), not the card itself.
        // Exact horizontal offset and native +18 blend require assembly.
        var rainbow=graphics.Texture(NativePlacementAssets.Rainbow);
        foreach(var strip in NativeSummonRainbow.Strips(frame.ScrollPixels,
            rainbow.Width,rainbow.Height,DuelCardLayout.MiniWidth,DuelCardLayout.MiniHeight,center))
            Raylib.DrawTexturePro(rainbow,ToRectangle(strip.Source),ToRectangle(strip.Destination),
                System.Numerics.Vector2.Zero,0,tint);
    }

    static void DrawSpecialSummon(DuelSpecialSummon summon, int elapsedUpdates)
    {
        var frame = NativeSpecialSummonFrame.FromUpdate(elapsedUpdates, effectCosine);
        var center = DuelCardLayout.Center(DuelCardZone.Monster, summon.Player == ViewPlayer, summon.Zone);
        if (frame.SpiralFrame is int sprite && frame.SpiralOpacity > 0)
        {
            // Native 00450100 selects the a/d set by position flag 0x4000.
            string name = summon.InDefense
                ? DatGraphics.SpecialSummonDefenseSprites[sprite]
                : DatGraphics.SpecialSummonAttackSprites[sprite];
            DrawEffectStamp(name, center, 0, 0x10000, frame.SpiralOpacity);
        }

        if (!frame.DrawCardOverlay) return;
        // Native 0054E890 transforms the card at obj+0x108. The resource
        // and size/mask are not fully reconstructed; this is the client's
        // provisional card overlay using original mini/back DAT textures.
        string? full = graphics.Artwork.For(summon.Card);
        string nameOfCard = summon.FaceDownDefense
            ? DatGraphics.DuelBack
            : full is not null && full.StartsWith(@"card\", StringComparison.OrdinalIgnoreCase)
                ? @"mini\" + full[5..] : DatGraphics.DuelBack;
        var texture = graphics.Texture(nameOfCard);
        var geometry = DuelCardLayout.OnBoard(DuelCardZone.Monster,
            summon.Player == ViewPlayer, summon.Zone, summon.InDefense, summon.FaceDownDefense);
        float scale = frame.OverlayScaleFixed8 / 256f;
        float width = geometry.Bounds.Width * scale, height = geometry.Bounds.Height * scale;
        Raylib.DrawTexturePro(texture,
            new Rectangle(0, 0, texture.Width, texture.Height),
            new Rectangle(center.X, center.Y, width, height),
            new System.Numerics.Vector2(width / 2, height / 2),
            geometry.Degrees, Color.White);
    }

    static void DrawHandTransfer(HandTransfer effect)
    {
        var move = effect.Transfer;
        bool near = move.Player == ViewPlayer;
        int count = VisibleHand(move.Player).Count;
        // The arriving card's target moves with the fan as its neighbours
        // reflow. Departing cards retain the pre-removal origin snapshot.
        var handSlot = move.FromDeck
            ? handLayouts[move.Player].Bounds(move.Index, count)
            : effect.Departure ?? HandPresentation.Bounds(move.Index, count + 1, near);
        var pile = move.FromDeck
            ? PileTravelBounds(NativeDuelLayout.DeckBounds(near), VisibleDeckCount(move.Player))
            : PileTravelBounds(NativeDuelLayout.GraveBounds(near), VisibleGraveCount(move.Player));
        var bounds = CardTravel.Sample(move.FromDeck ? pile : handSlot, move.FromDeck ? handSlot : pile,
            cardEffects.ElapsedUpdates);
        if (move.FromDeck && near)
        {
            // 00418B60 interpolates the face and orientation over eight
            // native update steps. Cosine scaling previews 00418EF0;
            // the source table and blending are not verified yet.
            var reveal = NativeHandDrawReveal.FromUpdate(cardEffects.ElapsedUpdates, nearSide: true);
            float width = Math.Max(1f, (float)(bounds.Width * reveal.HorizontalScale));
            float left = bounds.X + (bounds.Width - width) / 2f;
            DrawFieldCard(move.Card,
                new Rectangle(left, bounds.Y, width, bounds.Height),
                faceDown: reveal.FaceDown);
        }
        else
            DrawFieldCard(move.Card, ToRectangle(bounds),
                faceDown: !near, upsideDown: !near);
    }

    static void DrawDestruction(DuelMonsterDestruction monster, int elapsedUpdates)
    {
        bool near = monster.Player == ViewPlayer;
        var center = DuelCardLayout.Center(DuelCardZone.Monster, near, monster.Zone);
        int counter = elapsedUpdates * NativeExplosionTimeline.UpdateIncrement;
        if (counter < 0x80)
            DrawDestructionCard(monster);

        var frame = NativeExplosionFrame.FromCounter(counter, effectCosine);
        DrawExplosionSprite(frame.Flare, center);
        DrawExplosionSprite(frame.Fragments, center);
        DrawExplosionSprite(frame.Initial, center);
    }

    static void DrawDestructionCard(DuelMonsterDestruction monster) =>
        DrawDuelCard(monster.Card, DuelCardLayout.OnBoard(DuelCardZone.Monster, monster.Player == ViewPlayer,
            monster.Zone, monster.Defense, monster.FaceDown));

    static void DrawExplosionSprite(NativeEffectSpritePass? sample, CardPoint center)
    {
        if (sample is not { Opacity: > 0 } pass) return;
        DrawEffectStamp(DatGraphics.ExplosionSprites[pass.ResourceIndex], center,
            pass.RotationIndex, pass.ScaleFixed16, pass.Opacity);
    }
}
