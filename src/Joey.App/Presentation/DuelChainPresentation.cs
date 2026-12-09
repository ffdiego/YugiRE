using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;
using System.Numerics;
using System.Text;

static partial class Game
{
    // V23: live chain-link indicators (0041F870) over each link's Spell/Trap zone.
    // StartsAt: the native queue runs one 0A per link and each releases after
    // 5 updates, so link i appears 5*i updates after the first (probe 82).
    sealed record ChainIndicator(NativeChainTimeline Timeline, CardPoint Center, int StartsAt)
    {
        public bool Started(int elapsed) => elapsed >= StartsAt;
    }

    static readonly List<ChainIndicator> chainIndicators = [];
    static readonly PresentationTickClock chainClock = new();
    static string[] liveChainResources = [];
    // 00408A40 lets opcode 0A go after it was called more than 4 times.
    const int ChainShowUpdates = 5;
    static int chainShowElapsed = -1;
    static int chainShowTotal;

    static void ConfigureLiveChain(Archive archive)
    {
        liveChainResources = [];
        try
        {
            liveChainResources = NativeChainDraw.Resources(
                Encoding.Latin1.GetString(archive.Read(NativeChainDraw.Manifest)), archive.Entries.Select(e => e.Name), 'e');
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException)
        { Console.Error.WriteLine("[chain] " + ex.Message); }
    }

    static bool ChainIndicatorsEnabled => presentation.Style.PlayAnimations && liveChainResources.Length == 26;

    /// <summary>Opcode 0A for every link of a closed chain, numbered from 1.</summary>
    static void BeginChainLinks(ShowChainLinksCommand show)
    {
        chainIndicators.Clear();
        chainShowElapsed = -1;
        if (!ChainIndicatorsEnabled) return;
        for (int i = 0; i < show.Links.Count; i++)
        {
            var link = show.Links[i];
            // A monster's effect (region 0) or a Spell/Trap (region 5) of 00408730.
            bool monster = link.Zone == DuelZone.Monster;
            int slot = Enumerable.Range(0, 5).FirstOrDefault(z =>
                duel.TryCaptureCardTarget(link.Side, monster ? DuelZone.Monster : DuelZone.SpellTrap, z, out var at) &&
                at == link, -1);
            if (slot < 0) continue;
            var target = NativeDisabledChainTarget.FromField(show.Links[i].Side, (monster ? 0 : 5) + slot, false);
            chainIndicators.Add(new(new(i + 1), target.Center(ViewPlayer), ChainShowUpdates * i));
        }
        chainShowTotal = ChainShowUpdates * show.Links.Count;
        chainShowElapsed = 0;
    }

    /// <summary>Opcode 0B: release the link about to resolve.</summary>
    static void ReleaseChainLink(ReleaseChainLinkCommand release)
    {
        foreach (var indicator in chainIndicators)
            if (indicator.Timeline.Number == release.Number) indicator.Timeline.Release();
    }

    /// <summary>Whether the queue may finish this chain command (0A after 5 updates; 0B once nothing blocks, 0041F570).</summary>
    static bool ChainCommandSettled(DuelCommand command) => command switch
    {
        ShowChainLinksCommand => !ChainIndicatorsEnabled || chainShowElapsed < 0 || chainShowElapsed >= chainShowTotal,
        ReleaseChainLinkCommand => !ChainIndicatorsEnabled || !chainIndicators.Any(i => i.Timeline.BlocksRelease),
        _ => true,
    };

    static void AdvanceChainIndicators(TimeSpan elapsed)
    {
        if (chainIndicators.Count == 0) { chainClock.Reset(); return; }
        if (!ChainIndicatorsEnabled) { chainIndicators.Clear(); return; }
        int updates = chainClock.Advance(elapsed, presentation.Style);
        for (int u = 0; u < updates; u++)
        {
            foreach (var indicator in chainIndicators)
                if (chainShowElapsed < 0 || indicator.Started(chainShowElapsed)) indicator.Timeline.AdvanceNativeUpdate();
            if (chainShowElapsed >= 0 && chainShowElapsed < chainShowTotal) chainShowElapsed++;
            else chainShowElapsed = -1;
        }
        chainIndicators.RemoveAll(indicator => !indicator.Timeline.Active &&
            (chainShowElapsed < 0 || indicator.Started(chainShowElapsed)));
    }

    static void ResetChainIndicators()
    {
        chainIndicators.Clear();
        chainClock.Reset();
        chainShowElapsed = -1;
    }

    // Every chain.txt bitmap has a pure red (255,0,0) background, the colour of
    // pixel (0,0); it is keyed by that corner colour. Digit intensity keeps the
    // review's linear alpha. Neither is pixel-verified against the original yet.
    static void DrawChainIndicators()
    {
        foreach (var indicator in chainIndicators.OrderBy(i => i.Timeline.Layer))
        {
            if (chainShowElapsed >= 0 && !indicator.Started(chainShowElapsed)) continue;
            var chain = indicator.Timeline;
            if (chain.SpriteSelector is not int selector) continue;
            var sprite = graphics.CornerKeyedBitmapTexture(liveChainResources[selector]);
            var bounds = NativeChainDraw.Sprite(indicator.Center, sprite.Width, sprite.Height);
            Raylib.DrawTexture(sprite, bounds.X, bounds.Y, Color.White);
            var atlas = graphics.CornerKeyedBitmapTexture(liveChainResources[0]);
            foreach (var pass in NativeChainDraw.Digits(chain, indicator.Center, atlas.Width, atlas.Height))
                Raylib.DrawTexturePro(atlas, ToRectangle(pass.Source), ToRectangle(pass.Destination),
                    Vector2.Zero, 0, new Color(255, 255, 255, Math.Clamp(pass.Intensity, 0, 255)));
        }
    }
}
