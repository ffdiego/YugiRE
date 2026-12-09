using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;
using System.Text;

static partial class Game
{
    /// <summary>One Joey reaction in play: the selector's request, its bust (null for reaction 0, the voice-only
    /// object 00403090, and for a manifest whose group codes are not ported), the V31 counter and the voice length.</summary>
    sealed record LiveReaction(NativeReactionSelector.Request Request, NativeReactionBank? Bank,
        NativeReactionPlayback Playback, int VoiceUpdates, int VoiceFrames)
    {
        public int Updates;
    }

    static bool playerActivationReaction;
    static readonly Dictionary<int, NativeReactionBank?> liveReactionBanks = [];
    static LiveReaction? liveReaction;
    static NativeReactionPlayback? liveActivationReaction => liveReaction?.Playback;
    static readonly PresentationTickClock liveReactionClock = new();
    static bool liveActivationVoiceStarted;
    static uint liveReactionScene;
    static JoeyVoiceLengths? joeyVoiceLengths;
    // 0055C140 is the presentation RNG; the rules RNG must not see these draws.
    static readonly Random reactionRandom = new(0x55C140);

    static NativeReaction07 ReadActivationReaction(Archive archive) =>
        NativeReaction07.Parse(Encoding.Latin1.GetString(archive.Read(NativeReaction07.Manifest)),
            archive.Entries.Select(entry => entry.Name));

    static void ConfigureLiveActivationReaction(Archive archive)
    {
        liveReactionBanks.Clear();
        var names = archive.Entries.Select(entry => entry.Name).ToArray();
        foreach (int reaction in (int[])[1, 2, 4, 5, 7, 10])
        {
            try
            {
                var bank = NativeReactionBank.Parse(reaction,
                    Encoding.Latin1.GetString(archive.Read(NativeReactionBank.Manifest(reaction))), names);
                liveReactionBanks[reaction] = bank;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or
                OverflowException or NotSupportedException)
            {
                liveReactionBanks[reaction] = null;
                Console.Error.WriteLine($"[reaction{reaction:00}] Bust not drawn: " + ex.Message);
            }
        }
    }

    static void ConfigureJoeyVoiceLengths(string? explicitPath, string? dataPath)
    {
        joeyVoiceLengths?.Dispose();
        joeyVoiceLengths = JoeyVoiceLengths.Open(explicitPath, dataPath);
    }

    /// <summary>0x91 and CF: the Joey side (the far side, (~00A54E5C)&amp;1) reacts through 00402BE0 before the card
    /// moves or flips; the other side reacts through 004030F0 after it, before the activation glow.</summary>
    static void BeginLiveActivationReaction(DuelActionPresentation action, bool sourceFaceDown)
    {
        if (!presentation.Style.PlayAnimations || action.Card.ClassCode is not (21 or 22)) return;
        bool faceDownSet = action.Source.Zone == DuelZone.SpellTrap && sourceFaceDown;
        if (action.Source.Zone != DuelZone.Hand && !faceDownSet) return;

        if (action.Source.Side == ViewPlayer)
        {
            activationReactionPending = true;
            return;
        }
        int subtype = (int)((action.Card.Properties >> 17) & 7);
        // 00A577FA: bit 0 is the turn player (flipped by 004048C0 with the turn counter 00A577F8), bits 1..3 the
        // phase (00404920; 3 = Battle Phase). Six picks when Joey answers in the other player's Battle Phase.
        bool sixWay = action.Source.Side != duel.ActivePlayer && duel.Phase == DuelPhase.Battle;
        if (NativeReactionSelector.JoeySide(action.Card.Id, action.Card.ClassCode, subtype, sixWay,
                () => (uint)reactionRandom.Next()) is { } request)
            StartLiveReaction(request);
    }

    // 005EB558: the turn (00A577F8) of the last Set reaction; the PE starts it at -8.
    static int lastSetReactionTurn = -8;

    /// <summary>CF case 0 of a Set: 00403C50 -> 00403700. On the Joey side, reaction05 with voice 0x41 when the turn
    /// is at least 8 after the last one (or before it); the card leaves the hand once the reaction ends.</summary>
    static void BeginLiveSetReaction(DuelActionPresentation action)
    {
        if (!presentation.Style.PlayAnimations || action.Source.Side == ViewPlayer) return;
        int turn = duel.Turn - 1;
        if (turn >= lastSetReactionTurn && turn < lastSetReactionTurn + 8) return;
        lastSetReactionTurn = turn;
        StartLiveReaction(new(5, 0x10000041));
    }

    static void BeginPlayerActivationReaction()
    {
        if (activationCard is not { } card ||
            NativeReactionSelector.OtherSide(card.ClassCode, () => (uint)reactionRandom.Next()) is not { } request)
            return;
        playerActivationReaction = true;
        StartLiveReaction(request);
    }

    static void StartLiveReaction(NativeReactionSelector.Request request)
    {
        NativeReactionBank? bank = null;
        if (request.Reaction != 0 && liveReactionBanks.TryGetValue(request.Reaction, out var known) && known is not null)
        {
            try
            {
                _ = graphics.Texture(known.BaseResource);
                foreach (string resource in known.Resources.Where(r => !r.Equals(known.BaseResource, StringComparison.OrdinalIgnoreCase)))
                    _ = ReactionLayerTexture(resource);
                bank = known;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
            {
                liveReactionBanks[request.Reaction] = null;
                Console.Error.WriteLine($"[reaction{request.Reaction:00}] Bust not drawn: " + ex.Message);
            }
        }
        double? ms = joeyVoiceLengths?.Milliseconds(request.Sound);
        int frames = ms is { } length ? (int)Math.Ceiling(length * 30 / 1000) : 0;
        liveReaction = new(request, bank, new(request.Sound), NativeReactionBank.VoiceUpdates(ms), frames);
        liveReactionClock.Reset();
    }

    static bool AdvanceLiveActivationReaction(TimeSpan elapsed)
    {
        if (liveReaction is not { } live) return false;
        var playback = live.Playback;
        // The terminal sample was available for the previous frame's Draw.
        if (!playback.Active)
        {
            StopLiveActivationReaction();
            return false;
        }
        if (liveActivationVoiceStarted) duelAudio?.SetOpeningVoicePaused(visualReviewPaused);
        if (liveReactionClock.Advance(elapsed, presentation.Style) == 0) return true;

        // 005C0490: the voice requested on the first Update has played for its WAV length. The length comes from the
        // header, so the hold is the same with or without an audio device.
        bool complete = live.Updates >= live.VoiceFrames &&
            (!liveActivationVoiceStarted || duelAudio?.OpeningVoiceComplete != false);
        if (live.Request.Reaction == 0)
        {
            // 00403090: no counter minimum, only the voice.
            if (live.Updates == 0) RequestReactionVoice(live.Request.Sound);
            else if (complete) { StopLiveActivationReaction(); return false; }
            live.Updates++;
            return true;
        }
        if (playback.Step(complete).RequestedSound is { } request) RequestReactionVoice(request);
        if (playback.Counter > 8) live.Updates++;
        // The activation stays busy until the reaction's terminal Draw.
        return true;
    }

    static void RequestReactionVoice(uint request)
    {
        if (!presentation.Style.PlayJoeyVoice) return;
        liveActivationVoiceStarted = duelAudio?.PlayActivationReactionVoice(request) == true;
        if (liveActivationVoiceStarted) duelAudio?.SetOpeningVoicePaused(visualReviewPaused);
    }

    static void DrawLiveActivationReaction()
    {
        if (liveReaction is not { Bank: { } bank, Playback: { Counter: > 0 } playback } live) return;
        DrawReactionBust(bank, playback.Counter, liveReactionScene, live.VoiceUpdates);
    }

    /// <summary>00416BC0: the base bitmap clipped to the manifest quad (005203C0 maps the same points on source and
    /// screen), then the sampled layers.</summary>
    static void DrawReactionBust(NativeReactionBank bank, int counter, uint scene, int voiceUpdates)
    {
        var basis = graphics.Texture(bank.BaseResource);
        Rlgl.CheckRenderBatchLimit(4);
        Rlgl.SetTexture(basis.Id);
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(255, 255, 255, 255);
        void Vertex(CardPoint corner)
        {
            Rlgl.TexCoord2f((corner.X - bank.Origin.X) / (float)basis.Width, (corner.Y - bank.Origin.Y) / (float)basis.Height);
            Rlgl.Vertex2f(corner.X, corner.Y);
        }
        // Raylib winding: top-left, bottom-left, bottom-right, top-right.
        Vertex(bank.Corners[0]);
        Vertex(bank.Corners[2]);
        Vertex(bank.Corners[3]);
        Vertex(bank.Corners[1]);
        Rlgl.End();
        Rlgl.SetTexture(0);
        foreach (var layer in bank.Sample(counter, scene, voiceUpdates))
            Raylib.DrawTexture(ReactionLayerTexture(layer.Resource), layer.Position.X, layer.Position.Y, Color.White);
    }

    /// <summary>Eyes, mouth, hand and sweat over the base: the surface color key, sampled at (0,0) of the decoded
    /// BMP (004AACDD -> +64h(0,0), 004AC170), as in the opening and result busts. reaction05_te.bmp has 55% of its
    /// pixels on the green key RGB(0,255,12); reaction10_taki and reaction12_kuti1 also have green corners.</summary>
    static Texture2D ReactionLayerTexture(string resource) =>
        resource.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)
            ? graphics.CornerKeyedBitmapTexture(resource) : graphics.Texture(resource);

    static void StopLiveActivationReaction()
    {
        if (liveActivationVoiceStarted) duelAudio?.StopOpeningVoice();
        liveActivationVoiceStarted = false;
        liveReaction = null;
        playerActivationReaction = false;
        liveReactionClock.Reset();
    }

    static void ValidateActivationReactionTextures(NativeReaction07 bank)
    {
        _ = graphics.Texture(bank.BaseResource);
        foreach (string resource in bank.Resources.Skip(1)) _ = ReactionLayerTexture(resource);
        var basis = graphics.Texture(bank.BaseResource);
        if (basis.Width != NativeReaction07.Width || basis.Height != NativeReaction07.Height)
            throw new InvalidDataException("Unexpected reaction07 base bitmap dimensions.");
    }

    static void DrawActivationReactionLayers(NativeReaction07 bank, uint scene)
    {
        Raylib.DrawTexture(graphics.Texture(bank.BaseResource), bank.Origin.X, bank.Origin.Y, Color.White);
        foreach (var layer in bank.Sample(scene))
            Raylib.DrawTexture(ReactionLayerTexture(layer.Resource), layer.Position.X, layer.Position.Y, Color.White);
    }
}
